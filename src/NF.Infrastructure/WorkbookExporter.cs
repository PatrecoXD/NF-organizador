using ClosedXML.Excel;
using NF.Core;

namespace NF.Infrastructure;

internal static class WorkbookExporter
{
    private static readonly string[] Headers = ["Emissão","Número","Série","Modelo","Emitente","CPF/CNPJ emitente","Destinatário","CPF/CNPJ destinatário","Descrição","Categoria","Produtos","Desconto","ICMS","IPI","PIS","COFINS","Tributos estimados","Total NF","Chave de acesso","XML","PDF","Processado em","Status","Observações"];
    public static void Export(string root, int year, IReadOnlyList<Entry> entries)
    {
        var folder=Path.Combine(root,"NF",year.ToString("D4",System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(folder);
        var target=Path.Combine(folder,$"Notas_Fiscais_{year}.xlsx");
        var temp=Path.Combine(folder,$".nf-{Guid.NewGuid():N}.xlsx");
        var manual=new Dictionary<string,(string Category,string Notes)>(StringComparer.Ordinal);
        var existed=File.Exists(target);
        string? before=null;
        if(existed)
        {
            using(var file=File.OpenRead(target)) before=DocumentFingerprint.Sha256(file);
            using var previous=new XLWorkbook(target);
            for(var month=1;month<=12;month++)
            {
                var name=new InvoicePeriod(new DateOnly(year,month,1)).SheetName;
                if(!previous.Worksheets.TryGetWorksheet(name,out var sheet) || sheet.Cell(1,19).GetString()!=Headers[18])
                    throw new InvalidDataException("Planilha existente não reconhecida; não foi substituída.");
                var last=sheet.LastRowUsed()?.RowNumber()??1;
                for(var r=2;r<=last;r++)
                {
                    var key=sheet.Cell(r,19).GetString();
                    if(key.Length==0) continue;
                    if(!manual.TryAdd(key,(sheet.Cell(r,10).GetString(),sheet.Cell(r,24).GetString())))
                        throw new InvalidDataException("Planilha existente contém chave repetida.");
                }
            }
        }
        var catalogKeys=entries.Select(e=>e.Invoice.AccessKey).ToHashSet(StringComparer.Ordinal);
        if(manual.Keys.Any(key=>!catalogKeys.Contains(key)))
            throw new InvalidDataException("Planilha contém chaves ausentes do catálogo; nenhuma substituição realizada.");
        try
        {
            using(var book=new XLWorkbook())
            {
                for(var month=1;month<=12;month++)
                {
                    var sheet=book.Worksheets.Add(new InvoicePeriod(new DateOnly(year,month,1)).SheetName);
                    for(var c=0;c<Headers.Length;c++) sheet.Cell(1,c+1).Value=Headers[c];
                    var header=sheet.Range(1,1,1,Headers.Length);
                    header.Style.Fill.BackgroundColor=XLColor.FromHtml("#26354A");
                    header.Style.Font.FontColor=XLColor.White; header.Style.Font.Bold=true;
                    sheet.SheetView.FreezeRows(1);
                    var row=2;
                    foreach(var e in entries.Where(e=>e.Invoice.IssueDate.Month==month).OrderBy(e=>e.Invoice.IssueDate).ThenBy(e=>e.Invoice.AccessKey))
                    {
                        var i=e.Invoice; if(row>1048576) throw new InvalidDataException("Limite de linhas do Excel excedido.");
                        sheet.Cell(row,1).Value=i.IssueDate.ToDateTime(TimeOnly.MinValue);
                        sheet.Cell(row,1).Style.DateFormat.Format="dd/mm/yyyy";
                        sheet.Cell(row,2).Value=i.Number; sheet.Cell(row,3).Value=i.Series; sheet.Cell(row,4).Value=i.Model;
                        sheet.Cell(row,5).Value=i.IssuerName; sheet.Cell(row,6).Value=i.IssuerTaxId;
                        sheet.Cell(row,7).Value=i.RecipientName??""; sheet.Cell(row,8).Value=i.RecipientTaxId??"";
                        var description=string.Join("; ",i.Descriptions); sheet.Cell(row,9).Value=description.Length>32000?description[..32000]:description;
                        manual.TryGetValue(i.AccessKey,out var m); sheet.Cell(row,10).Value=m.Category??"";
                        decimal?[] values=[i.ProductsTotal,i.Discount,i.Icms,i.Ipi,i.Pis,i.Cofins,i.EstimatedTax,i.Total];
                        for(var c=0;c<values.Length;c++) if(values[c] is decimal value) sheet.Cell(row,11+c).Value=(double)value;
                        sheet.Cell(row,19).Value=i.AccessKey;
                        if(e.XmlPath.Length>0) Link(sheet.Cell(row,20),root,folder,e.XmlPath,"XML");
                        if(e.PdfPath is not null) Link(sheet.Cell(row,21),root,folder,e.PdfPath,"PDF");
                        sheet.Cell(row,22).Value=e.Imported; sheet.Cell(row,23).Value=e.XmlPath.Length==0?"PDF parcial (sem XML)":i.DocumentStatus is null?"Sem protocolo":"Protocolo "+i.DocumentStatus;
                        sheet.Cell(row,24).Value=m.Notes??""; row++;
                    }
                    sheet.Range(1,1,Math.Max(1,row-1),Headers.Length).SetAutoFilter();
                    if(row<=1048576)
                    {
                        sheet.Cell(row,17).Value="Total visível";
                        if(row==2)sheet.Cell(row,18).Value=0;
                        else sheet.Cell(row,18).FormulaA1=$"SUBTOTAL(109,R2:R{row-1})";
                        sheet.Range(row,17,row,18).Style.Font.Bold=true;
                    }
                    sheet.Columns(11,18).Style.NumberFormat.Format="#,##0.00";
                    sheet.Columns(1,24).Width=18; sheet.Column(5).Width=32; sheet.Column(7).Width=32;
                    sheet.Column(9).Width=52; sheet.Column(19).Width=48; sheet.Column(24).Width=38;
                }
                book.SaveAs(temp);
            }
            using(var check=new XLWorkbook(temp)) if(check.Worksheets.Count!=12) throw new InvalidDataException("XLSX incompleto.");
            if(existed)
            {
                using var file=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
                if(DocumentFingerprint.Sha256(file)!=before) throw new IOException("Planilha alterada durante a exportação.");
                var backups=Path.Combine(root,"SISTEMA","backups"); Directory.CreateDirectory(backups);
                File.Replace(temp,target,Path.Combine(backups,$"{year}-{Guid.NewGuid():N}.xlsx"));
            }
            else File.Move(temp,target);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    private static void Link(IXLCell cell,string root,string folder,string path,string label)
    {
        var relative=Path.GetRelativePath(folder,Path.Combine(root,path)).Replace('\\','/');
        cell.Value=label;
        cell.SetHyperlink(new XLHyperlink(new Uri(string.Join("/",relative.Split('/').Select(Uri.EscapeDataString)),UriKind.Relative)));
    }
}
