using NF.Core;

var failures = 0;
var checks = 0;
void Check(bool condition, string label)
{
    checks++;
    if (condition) Console.WriteLine("OK: " + label);
    else { failures++; Console.Error.WriteLine("FALHA: " + label); }
}

// Dados sintéticos, não representam uma nota autorizada.
const string payload = "2926120000000000000055001000001234112345678";
const string key = payload + "4";
Check(key.Length == 44, "comprimento do fixture");
Check(InvoiceIdentity.IsValidAccessKey(key), "chave estrutural válida");
Check(!InvoiceIdentity.IsValidAccessKey(payload + "5"), "dígito incorreto");
Check(!InvoiceIdentity.IsValidAccessKey(null), "chave ausente");
Check(!InvoiceIdentity.IsValidAccessKey(""), "chave vazia");
Check(!InvoiceIdentity.IsValidAccessKey(key[..43]), "chave truncada");
Check(!InvoiceIdentity.IsValidAccessKey("X" + key[1..]), "caractere não numérico");
Check(!InvoiceIdentity.IsValidAccessKey(key[..20] + "99" + key[22..]), "modelo não suportado");
Check(!InvoiceIdentity.IsValidAccessKey(key[..4] + "13" + key[6..]), "mês inválido");

var dec = new InvoicePeriod(new DateOnly(2026, 12, 24));
Check(dec.YearFolder == "2026", "ano de emissão");
Check(dec.MonthFolder == "12 - Dezembro", "pasta dezembro");
Check(dec.SheetName == "Dezembro", "aba dezembro");
Check(dec.WorkbookName == "Notas_Fiscais_2026.xlsx", "Excel anual");
Check(dec.RelativeFolder == Path.Combine("NF", "2026", "12 - Dezembro"), "caminho relativo");
var jan = new InvoicePeriod(new DateOnly(2025, 1, 1));
Check(jan.YearFolder == "2025" && jan.MonthFolder == "01 - Janeiro", "documento retroativo");
var march = new InvoicePeriod(new DateOnly(2024, 3, 1));
Check(march.SheetName == "Março", "acentuação em português");

// Leitura de XML sintético; não contém dados fiscais reais.
const string xmlBody = """
<NFe xmlns="http://www.portalfiscal.inf.br/nfe">
  <infNFe Id="NFeKEY" versao="4.00">
    <ide><cUF>29</cUF><mod>55</mod><serie>1</serie><nNF>1234</nNF><dhEmi>2026-12-31T23:30:00-03:00</dhEmi></ide>
    <emit><CNPJ>00000000000000</CNPJ><xNome>Emitente Sintético</xNome></emit>
    <dest><CPF>00000000000</CPF><xNome>Destinatário Sintético</xNome></dest>
    <det nItem="1"><prod><xProd>Produto A</xProd></prod></det>
    <det nItem="2"><prod><xProd>Produto B</xProd></prod></det>
    <total><ICMSTot><vProd>155.90</vProd><vDesc>5.00</vDesc><vICMS>12.34</vICMS><vNF>150.90</vNF></ICMSTot></total>
  </infNFe>
</NFe>
""";
var xml = xmlBody.Replace("KEY", key);
FiscalInvoice ReadXml(string value)
{
    using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(value));
    return NfeXmlReader.Read(stream);
}
void Reject(string value, string label)
{
    try { ReadXml(value); Check(false, label); }
    catch (InvalidDataException) { Check(true, label); }
}
var invoice = ReadXml(xml);
Check(invoice.AccessKey == key, "XML: chave");
Check(invoice.IssueDate == new DateOnly(2026, 12, 31), "XML: data local sem deslocamento de mês");
Check(invoice.Period.MonthFolder == "12 - Dezembro", "XML: período");
Check(invoice.Number == "1234" && invoice.Series == "1" && invoice.Model == "55", "XML: identidade");
Check(invoice.IssuerName == "Emitente Sintético" && invoice.IssuerTaxId == "00000000000000", "XML: emitente");
Check(invoice.RecipientTaxId == "00000000000" && invoice.RecipientName == "Destinatário Sintético", "XML: destinatário");
Check(invoice.Descriptions.SequenceEqual(new[] {"Produto A", "Produto B"}), "XML: itens");
Check(invoice.Total == 150.90m && invoice.ProductsTotal == 155.90m && invoice.Discount == 5m, "XML: valores");
Check(invoice.Icms == 12.34m && invoice.Ipi is null, "XML: tributos e ausências");
Check(invoice.DocumentStatus is null, "XML: sem protocolo não implica autorização");
var proc = "<nfeProc xmlns=\"http://www.portalfiscal.inf.br/nfe\">" + xml +
    "<protNFe><infProt><chNFe>" + key + "</chNFe><cStat>100</cStat></infProt></protNFe></nfeProc>";
Check(ReadXml(proc).DocumentStatus == "100", "XML: protocolo compatível");
Reject(proc.Replace("<cStat>100", "<cStat>110"), "XML: protocolo não autorizado");
Reject(proc.Replace("<chNFe>" + key, "<chNFe>" + payload + "5"), "XML: protocolo divergente");
Reject(xml.Replace("<nNF>1234", "<nNF>9999"), "XML: número divergente");
Reject(xml.Replace("2026-12-31", "2026-11-30"), "XML: data divergente");
Reject(xml.Replace("<vNF>150.90</vNF>", ""), "XML: total ausente");
Reject(xml.Replace("150.90", "150,90"), "XML: separador monetário inválido");
Reject(xml.Replace("150.90", "-150.90"), "XML: total negativo");
Reject(xml.Replace("150.90", "150.901"), "XML: precisão inválida");
Reject(xml.Replace("<vNF>150.90</vNF>", "<vNF>150.90</vNF><vNF>1.00</vNF>"), "XML: campo repetido");
Reject(xml.Replace("versao=\"4.00\"", "versao=\"3.10\""), "XML: versão não suportada");
Reject("<notafiscal/>", "XML: modelo não suportado");
Reject("<NFe", "XML: truncado");
Reject("<!DOCTYPE NFe [<!ENTITY x SYSTEM \"file:///etc/passwd\">]>" + xml, "XML: DTD proibido");


Check(DocumentNaming.FileName(invoice, ".XML") == "2026-12-31_EMITENTE_SINTETICO_NF-1234_150,90.xml", "nome XML");
Check(DocumentNaming.FileName(invoice, ".pdf") == "2026-12-31_EMITENTE_SINTETICO_NF-1234_150,90.pdf", "nome PDF complementar");
Check(DocumentNaming.BaseName(invoice with { IssuerName = "../Ação: / CON?" }) == "2026-12-31_ACAO_CON_NF-1234_150,90", "nome seguro");
Check(DocumentNaming.BaseName(invoice with { IssuerName = "////" }).Contains("_EMITENTE_"), "nome de fallback");
Check(DocumentNaming.BaseName(invoice with { IssuerName = new string('A', 200) }).Length < 120, "nome limitado");
try { DocumentNaming.FileName(invoice, "../x"); Check(false, "extensão inválida"); }
catch (ArgumentException) { Check(true, "extensão inválida"); }
using var hashStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("abc"));
Check(DocumentFingerprint.Sha256(hashStream) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "SHA-256 conhecido");
using var otherStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("abd"));
Check(DocumentFingerprint.Sha256(otherStream) != "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "SHA-256 de conteúdo diferente");

const string alphaKey="29261212ABC34501DE35550010000012341123456788";
Check(InvoiceIdentity.IsValidAccessKey(alphaKey),"chave com CNPJ alfanumérico");
Check(!InvoiceIdentity.IsValidAccessKey(alphaKey[..43]+"9"),"DV alfanumérico incorreto");
var alphaXml=xml.Replace(key,alphaKey).Replace("00000000000000","12ABC34501DE35");
Check(ReadXml(alphaXml).IssuerTaxId=="12ABC34501DE35","XML com CNPJ alfanumérico");
Reject(xml.Replace("150.90","99999999999999.99"),"XML acima da precisão suportada");
Console.WriteLine($"{checks - failures}/{checks} verificações aprovadas.");
return failures == 0 ? 0 : 1;
