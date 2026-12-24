using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using NF.Core;

namespace NF.Infrastructure;

public static class PdfKeyReader
{
    public static string Read(string path)
    {
        using var pdf = PdfDocument.Open(path);
        if(pdf.NumberOfPages > 100) throw new InvalidDataException("PDF com mais de 100 páginas; revisão necessária.");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach(var page in pdf.GetPages())
        {
            var text=ContentOrderTextExtractor.GetText(page);
            foreach(Match match in Regex.Matches(text, @"(?<![0-9])(?:[0-9]{44}|[0-9]{4}(?:[ \t\r\n]+[0-9]{4}){10})(?![0-9])",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2)))
            {
                var key=new string(match.Value.Where(c=>c is >= '0' and <= '9').ToArray());
                if(InvoiceIdentity.IsValidAccessKey(key)) keys.Add(key);
            }
        }
        if(keys.Count!=1) throw new InvalidDataException("PDF sem chave única legível. Requer conferência (OCR não incluído).");
        return keys.Single();
    }
}
