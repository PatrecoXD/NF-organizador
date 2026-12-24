using NF.Infrastructure;
using NF.Core;
using ClosedXML.Excel;
using System.Text;
using System.Globalization;

var root=Path.Combine(Path.GetTempPath(),"nf-test-"+Guid.NewGuid().ToString("N"));
var checks=0;
void Check(bool condition,string label)
{
    if(!condition)throw new Exception("FALHA: "+label);
    checks++; Console.WriteLine("OK: "+label);
}
string Key(string yearMonth,int number)
{
    var payload="29"+yearMonth+"00000000000000"+"55"+"001"+number.ToString("D9",CultureInfo.InvariantCulture)+"1"+"12345678";
    int sum=0,weight=2;
    for(int i=payload.Length-1;i>=0;i--){sum+=(payload[i]-'0')*weight;weight=weight==9?2:weight+1;}
    var digit=11-sum%11;return payload+(digit>=10?0:digit).ToString(CultureInfo.InvariantCulture);
}
string Xml(string key,string date,int number,string total="150.90")=>$$"""
<NFe xmlns="http://www.portalfiscal.inf.br/nfe"><infNFe Id="NFe{{key}}" versao="4.00">
<ide><cUF>29</cUF><mod>55</mod><serie>1</serie><nNF>{{number}}</nNF><dhEmi>{{date}}T23:30:00-03:00</dhEmi></ide>
<emit><CNPJ>00000000000000</CNPJ><xNome>Empresa Sintética</xNome></emit>
<det><prod><xProd>Item sintético</xProd></prod></det><total><ICMSTot><vNF>{{total}}</vNF></ICMSTot></total>
</infNFe></NFe>
""";
void Pdf(string path,string key,string[]? extra=null)
{
    using var memory=new MemoryStream();
    void Write(string s)=>memory.Write(Encoding.ASCII.GetBytes(s));
    Write("%PDF-1.4\n");
    var offsets=new List<long>{0};
    void Obj(int n,string s){offsets.Add(memory.Position);Write($"{n} 0 obj\n{s}\nendobj\n");}
    Obj(1,"<< /Type /Catalog /Pages 2 0 R >>");
    Obj(2,"<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
    Obj(3,"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>");
    Obj(4,"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
    var content="BT /F1 12 Tf 30 750 Td (DANFE CHAVE DE ACESSO) Tj 0 -20 Td ("+key+") Tj"+string.Concat((extra??Array.Empty<string>()).Select(line=>" 0 -20 Td ("+line+") Tj"))+" ET\n";
    Obj(5,$"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}endstream");
    var start=memory.Position;Write("xref\n0 6\n0000000000 65535 f \n");
    foreach(var offset in offsets.Skip(1))Write(offset.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
    Write($"trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");
    File.WriteAllBytes(path,memory.ToArray());
}
try
{
    var work=new Workspace(root);
    string In(string name)=>Path.Combine(root,"BRUTO",name);
    var k1=Key("2612",1234);var k2=Key("2501",1235);var k3=Key("2602",1236);
    Check(InvoiceIdentity.IsValidAccessKey(k1),"chave sintética");
    var xml1=Xml(k1,"2026-12-31",1234);
    File.WriteAllText(In("entrada.xml"),xml1);File.WriteAllText(In("retroativa.xml"),Xml(k2,"2025-01-01",1235));
    File.WriteAllText(In("copia.xml"),xml1);File.WriteAllText(In("corrompida.xml"),"<NFe");
    Pdf(In("danfe.pdf"),k1);Pdf(In("aguarda.pdf"),k3);
    Check(PdfKeyReader.Read(In("danfe.pdf"))==k1,"extração PDF sintético");
    var r=work.Process();
    Check(r.Imported==2&&r.Linked==1&&r.Duplicates==1&&r.Pending==2,"lote misto");
    Check(work.Summary().Notes==2&&work.Summary().Total==301.80m,"total sem duplicidade");
    Check(Directory.GetFiles(Path.Combine(root,"BRUTO")).Length==0,"entrada organizada");
    var e=work.Documents().Single(x=>x.Invoice.AccessKey==k1);
    Check(File.ReadAllText(Path.Combine(root,e.XmlPath))==xml1,"conteúdo XML intacto");
    Check(e.PdfPath is not null&&File.Exists(Path.Combine(root,e.PdfPath)),"PDF vinculado");
    var bookPath=Path.Combine(root,"NF","2026","Notas_Fiscais_2026.xlsx");
    var older=Path.Combine(root,"NF","2025","Notas_Fiscais_2025.xlsx");
    Check(File.Exists(older),"Excel retroativo");
    using(var book=new XLWorkbook(bookPath))
    {
        Check(book.Worksheets.Count==12,"12 abas");
        var dec=book.Worksheet("Dezembro");
        Check(dec.Cell(2,19).GetString()==k1&&dec.Cell(2,18).GetDouble()==150.90,"chave e total no Excel");
        Check(dec.Cell(2,20).HasHyperlink&&dec.Cell(2,21).HasHyperlink,"links XML/PDF");
        dec.Cell(2,10).Value="Categoria manual";dec.Cell(2,24).Value="Observação manual";book.Save();
    }
    var bytesBefore=File.ReadAllBytes(older);
    var repeated=work.Process();
    Check(repeated.Imported==0&&repeated.Linked==0&&work.Summary().Notes==2,"reprocessamento idempotente");
    Check(File.ReadAllBytes(older).SequenceEqual(bytesBefore),"ano não afetado intacto");
    File.WriteAllText(In("nova.xml"),Xml(k3,"2026-02-01",1236));
    var next=work.Process();
    Check(next.Imported==1&&next.Linked==1&&work.Summary().Notes==3,"PDF pendente recuperado após XML");
    using(var book=new XLWorkbook(bookPath))
    {
        Check(book.Worksheet("Dezembro").Cell(2,10).GetString()=="Categoria manual","categoria preservada");
        Check(book.Worksheet("Dezembro").Cell(2,24).GetString()=="Observação manual","observação preservada");
        Check(book.Worksheet("Fevereiro").Cell(2,19).GetString()==k3,"nova aba atualizada");
    }
    Check(Directory.GetFiles(Path.Combine(root,"SISTEMA","backups"),"*.xlsx").Length>=1,"backup criado");
    var k4=Key("2603",1237);
    if(OperatingSystem.IsWindows())
    {
        File.WriteAllText(In("bloqueio.xml"),Xml(k4,"2026-03-01",1237));
        using(var locked=new FileStream(bookPath,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        {var blocked=work.Process();Check(blocked.Imported==1&&blocked.Messages.Any(m=>m.StartsWith("Excel pendente")),"Excel bloqueado preserva catálogo");}
        var recovered=work.Process();
        using var book=new XLWorkbook(bookPath);
        Check(book.Worksheet("Março").Cell(2,19).GetString()==k4,"Excel recuperado");
    }
    var initialCount=OperatingSystem.IsWindows()?4:3;
    Check(new Workspace(root).Summary().Notes==initialCount,"catálogo persistente");
    var k5=Key("2604",1238);
    string[] fields=["EMITENTE: Empresa Sintetica","CNPJ DO EMITENTE: 00.000.000/0000-00","DATA DE EMISSAO: 01/04/2026","VALOR TOTAL DA NOTA: 1.250,50"];
    Pdf(In("somente.pdf"),k5,fields);
    using(var input=File.OpenRead(In("somente.pdf")))
    {
        var data=PdfKeyReader.ReadData(input);
        Check(PdfKeyReader.TryCreateInvoice(data)?.Total==1250.50m,"PDF independente rotulado");
        Check(PdfKeyReader.TryCreateInvoice(data with{Text=data.Text+"\nVALOR TOTAL DA NOTA: 9,99"}) is null,"PDF ambíguo rejeitado");
    }
    var partial=work.Process();
    Check(partial.Imported==1&&work.Summary().Notes==initialCount+1,"PDF parcial catalogado");
    var partialEntry=work.Documents().Single(x=>x.Invoice.AccessKey==k5);
    Check(partialEntry.XmlPath.Length==0&&partialEntry.PdfPath is not null,"PDF sem XML explícito");
    using(var book=new XLWorkbook(bookPath))
    {
        var apr=book.Worksheet("Abril");
        Check(apr.Cell(2,23).GetString()=="PDF parcial (sem XML)"&&apr.Cell(2,18).GetDouble()==1250.50,"Excel parcial identificado");
    }
    File.WriteAllText(In("complemento.xml"),Xml(k5,"2026-04-01",1238,"1251.50"));
    var enriched=work.Process();
    Check(enriched.XmlComplements==1&&enriched.Imported==0&&work.Summary().Notes==initialCount+1,"XML posterior sem duplicidade");
    var enrichedEntry=work.Documents().Single(x=>x.Invoice.AccessKey==k5);
    Check(enrichedEntry.XmlPath.Length>0&&enrichedEntry.PdfPath is not null&&enrichedEntry.Invoice.Total==1251.50m,"XML prioritário");
    using(var book=new XLWorkbook(bookPath))
    {
        var apr=book.Worksheet("Abril");
        Check(apr.Cell(2,20).HasHyperlink&&apr.Cell(2,21).HasHyperlink&&apr.Cell(2,18).GetDouble()==1251.50,"Excel atualizado com XML");
    }
    File.Delete(older);work.Process();
    Check(File.Exists(older),"Excel ausente recriado");
    var staged=Path.Combine(root,"SISTEMA","confirmacao","recovery.xml");
    File.Copy(Path.Combine(root,e.XmlPath),staged);
    var recoveredStage=work.Process();
    Check(!File.Exists(staged)&&recoveredStage.Duplicates==0&&work.Summary().Notes==initialCount+1,"confirmação recuperada");
    File.WriteAllText(In("conflito.xml"),Xml(k1,"2026-12-31",1234,"999.99"));
    var conflict=work.Process();
    Check(conflict.Imported==0&&conflict.Messages.Any(m=>m.Contains("XML diferente"))&&work.Documents().Single(x=>x.Invoice.AccessKey==k1).Invoice.Total==150.90m,"conflito não sobrescreve");
    var db=Path.Combine(root,"SISTEMA","catalog.db");
    File.Move(db,db+".backup");
    try { try {work.Summary();Check(false,"banco ausente detectado");}catch(IOException){Check(true,"banco ausente detectado");} }
    finally { File.Move(db+".backup",db); }

    using(var book=new XLWorkbook(bookPath))
    {
        var dec=book.Worksheet("Dezembro");
        Check(dec.Cell(3,18).FormulaA1=="SUBTOTAL(109,R2:R2)","subtotal mensal filtrável");
    }
    var unchanged=File.ReadAllBytes(bookPath);
    for(var n=0;n<10;n++)
    {
        File.WriteAllText(In("repeticao-"+n+".xml"),xml1);
        var replay=work.Process();
        Check(replay.Imported==0&&replay.Duplicates==1&&work.Summary().Notes==initialCount+1
            &&File.ReadAllBytes(bookPath).SequenceEqual(unchanged),"repetição incremental "+(n+1));
    }
    var alphaKey="29261212ABC34501DE35550010000012341123456788";
    Pdf(In("alfa.pdf"),alphaKey,["EMITENTE: Empresa Alfa","CNPJ DO EMITENTE: 12.ABC.345/01DE-35","DATA DE EMISSAO: 31/12/2026","VALOR TOTAL DA NOTA: 10,00"]);
    using(var input=File.OpenRead(In("alfa.pdf")))
    {
        var parsed=PdfKeyReader.TryCreateInvoice(PdfKeyReader.ReadData(input));
        Check(parsed?.IssuerTaxId=="12ABC34501DE35"&&parsed.Total==10m,"PDF com CNPJ alfanumérico");
    }
    var volumeRoot=Path.Combine(root,"volume");
    var volume=new Workspace(volumeRoot);
    for(var n=1;n<=100;n++)
    {
        var number=2000+n;
        var v=Xml(Key("2605",number),"2026-05-01",number);
        if(n==1)v=v.Replace("Empresa Sintética","=1+1");
        File.WriteAllText(Path.Combine(volumeRoot,"BRUTO",n+".xml"),v);
    }
    var volumeResult=volume.Process();
    Check(volumeResult.Imported==100&&volumeResult.Pending==0&&volume.Summary().Total==15090m,"lote de 100 XMLs");
    using(var book=new XLWorkbook(Path.Combine(volumeRoot,"NF","2026","Notas_Fiscais_2026.xlsx")))
    {
        var may=book.Worksheet("Maio");
        Check(may.Cell(2,5).GetString()=="=1+1"&&!may.Cell(2,5).HasFormula,"texto externo não vira fórmula");
        Check(may.Cell(102,18).FormulaA1=="SUBTOTAL(109,R2:R101)","subtotal de lote");
    }
    Console.WriteLine($"{checks} verificações de integração aprovadas.");
    return 0;
}
catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
finally {if(Directory.Exists(root))Directory.Delete(root,true);}
