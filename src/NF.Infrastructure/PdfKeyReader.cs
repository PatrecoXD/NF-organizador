using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using NF.Core;

namespace NF.Infrastructure;

public sealed record PdfData(string AccessKey,string Text);

public static class PdfKeyReader
{
    private static readonly TimeSpan Timeout=TimeSpan.FromSeconds(2);
    public static string Read(string path)
    {
        using var source=File.OpenRead(path);
        return ReadData(source).AccessKey;
    }
    public static PdfData ReadData(Stream source)
    {
        using var buffer=new MemoryStream();
        var chunk=new byte[81920]; int read;
        while((read=source.Read(chunk,0,chunk.Length))>0)
        {
            if(buffer.Length+read>100L*1024*1024) throw new InvalidDataException("PDF acima de 100 MB.");
            buffer.Write(chunk,0,read);
        }
        using var pdf=PdfDocument.Open(buffer.ToArray());
        if(pdf.NumberOfPages>100) throw new InvalidDataException("PDF com mais de 100 páginas; revisão necessária.");
        var keys=new HashSet<string>(StringComparer.Ordinal);
        var pages=new List<string>();
        int size=0;
        foreach(var page in pdf.GetPages())
        {
            var text=ContentOrderTextExtractor.GetText(page);
            size+=text.Length;
            if(size>2_000_000) throw new InvalidDataException("Texto PDF acima do limite.");
            pages.Add(text);
            foreach(Match match in Regex.Matches(text,@"(?<![A-Z0-9])(?:[A-Z0-9]{44}|[A-Z0-9]{4}(?:[ \t\r\n]+[A-Z0-9]{4}){10})(?![A-Z0-9])",RegexOptions.CultureInvariant,Timeout))
            {
                var key=new string(match.Value.Where(c=>c is >= '0' and <= '9' or >= 'A' and <= 'Z').ToArray());
                if(InvoiceIdentity.IsValidAccessKey(key)) keys.Add(key);
            }
        }
        var all=string.Join("\n",pages);
        if(keys.Count!=1 || !Regex.IsMatch(all,@"\bDANFE\b|DOCUMENTO\s+AUXILIAR",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,Timeout)
            || !Regex.IsMatch(all,@"CHAVE\s+DE\s+ACESSO",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,Timeout))
            throw new InvalidDataException("PDF sem identificação DANFE e chave única legível. Requer conferência (OCR não incluído).");
        return new(keys.Single(),all);
    }

    // Somente campos explicitamente rotulados e inequívocos. Layouts comuns em colunas
    // podem exigir XML complementar; jamais inferimos emitente pelo destinatário ou total por outro valor.
    public static FiscalInvoice? TryCreateInvoice(PdfData data)
    {
        if(!InvoiceIdentity.IsValidAccessKey(data.AccessKey))return null;
        var key=data.AccessKey;
        var issuer=Field(data.Text,@"(?:RAZ[ÃA]O\s+SOCIAL\s+DO\s+EMITENTE|NOME\s+DO\s+EMITENTE|EMITENTE)",@"[^\r\n]{2,150}");
        var tax=Field(data.Text,@"CNPJ\s+DO\s+EMITENTE",@"[A-Z0-9./-]{14,18}");
        var cpf=Field(data.Text,@"CPF\s+DO\s+EMITENTE",@"[0-9.-]{11,14}");
        var emission=Field(data.Text,@"DATA\s+(?:DA|DE)\s+EMISS[ÃA]O",@"[0-9]{2}/[0-9]{2}/[0-9]{4}");
        var total=Field(data.Text,@"VALOR\s+TOTAL\s+DA\s+NOTA",@"(?:R\$\s*)?(?:[0-9]{1,3}(?:\.[0-9]{3})+|[0-9]+),[0-9]{2}");
        if(issuer is null||emission is null||total is null||(tax is null)==(cpf is null))return null;
        var id=new string((tax??cpf!).ToUpperInvariant().Where(c=>c is >= '0' and <= '9' or >= 'A' and <= 'Z').ToArray());
        if(!(tax is null?InvoiceIdentity.IsCpfFormat(id):InvoiceIdentity.IsCnpjFormat(id))||id.PadLeft(14,'0')!=key.Substring(6,14))return null;
        if(!DateOnly.TryParseExact(emission,"dd/MM/yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
            ||date.ToString("yyMM",CultureInfo.InvariantCulture)!=key.Substring(2,4))return null;
        var raw=total.Replace("R$","",StringComparison.OrdinalIgnoreCase).Trim().Replace(".","").Replace(',','.');
        if(!decimal.TryParse(raw,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)||amount<0||amount>9_999_999_999_999.99m)return null;
        var series=key.Substring(22,3).TrimStart('0'); var number=key.Substring(25,9).TrimStart('0');
        return new FiscalInvoice(key,date,key.Substring(20,2),series.Length==0?"0":series,number.Length==0?"0":number,
            issuer,id,null,null,Array.Empty<string>(),amount,null,null,null,null,null,null,null,null);
    }
    private static string? Field(string text,string label,string value)
    {
        var pattern=@"^[ \t]*(?:"+label+@")[ \t]*:[ \t]*(?<value>"+value+@")[ \t]*\r?$";
        var matches=Regex.Matches(text,pattern,RegexOptions.Multiline|RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,Timeout)
            .Select(m=>m.Groups["value"].Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return matches.Length==1?matches[0]:null;
    }
}
