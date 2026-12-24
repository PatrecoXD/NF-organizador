using System.Globalization;
using System.Text;

namespace NF.Core;

/// <summary>Nome-base determinístico; não move arquivos nem resolve colisões de armazenamento.</summary>
public static class DocumentNaming
{
    public static string BaseName(FiscalInvoice invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        if (!InvoiceIdentity.IsValidAccessKey(invoice.AccessKey))
            throw new ArgumentException("Chave inválida.", nameof(invoice));
        if (invoice.Total < 0 || decimal.Round(invoice.Total, 2) != invoice.Total)
            throw new ArgumentException("Valor inválido.", nameof(invoice));

        var issuer = SafeIssuer(invoice.IssuerName);
        var date = invoice.IssueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var number = invoice.AccessKey.Substring(25, 9).TrimStart('0');
        if (number.Length == 0) number = "0";
        var value = invoice.Total.ToString("F2", CultureInfo.GetCultureInfo("pt-BR"));
        return $"{date}_{issuer}_NF-{number}_{value}";
    }

    public static string FileName(FiscalInvoice invoice, string extension)
    {
        ArgumentNullException.ThrowIfNull(extension);
        var ext = extension.ToLowerInvariant();
        if (ext is not (".xml" or ".pdf"))
            throw new ArgumentException("Extensão não suportada.", nameof(extension));
        return BaseName(invoice) + ext;
    }

    private static string SafeIssuer(string name)
    {
        var result = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD).ToUpperInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
                result.Append(c);
            else if (result.Length > 0 && result[^1] != '_')
                result.Append('_');
            if (result.Length >= 60) break;
        }
        var safe = result.ToString().Trim('_');
        return safe.Length == 0 ? "EMITENTE" : safe;
    }
}
