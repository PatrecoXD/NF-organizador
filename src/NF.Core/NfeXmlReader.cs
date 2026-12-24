using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace NF.Core;

/// <summary>Leitor local de NF-e/NFC-e 4.00; não valida assinatura ou schema oficial.</summary>
public static class NfeXmlReader
{
    private static readonly XNamespace Ns = "http://www.portalfiscal.inf.br/nfe";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static FiscalInvoice Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        try
        {
            using var reader = XmlReader.Create(source, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 16 * 1024 * 1024,
                CloseInput = false
            });
            var root = XDocument.Load(reader).Root ?? throw Invalid("XML sem raiz.");
            var nfe = root.Name == Ns + "nfeProc" ? RequiredElement(root, "NFe") : root;
            if (nfe.Name != Ns + "NFe") throw Invalid("Modelo de XML não suportado.");
            var info = RequiredElement(nfe, "infNFe");
            if ((string?)info.Attribute("versao") != "4.00")
                throw Invalid("Versão de NF-e não suportada.");
            var id = (string?)info.Attribute("Id");
            if (id is null || !id.StartsWith("NFe", StringComparison.Ordinal) ||
                !InvoiceIdentity.IsValidAccessKey(id[3..]))
                throw Invalid("Chave de acesso inválida.");
            var key = id[3..];
            var ide = RequiredElement(info, "ide");
            var emit = RequiredElement(info, "emit");
            var dest = OptionalElement(info, "dest");
            var total = RequiredElement(RequiredElement(info, "total"), "ICMSTot");
            var date = ParseDate(RequiredText(ide, "dhEmi"));
            var model = RequiredText(ide, "mod");
            var series = RequiredText(ide, "serie");
            var number = RequiredText(ide, "nNF");
            var issuerId = TaxId(emit) ?? throw Invalid("Emitente sem CPF/CNPJ.");
            if (model != key.Substring(20, 2) ||
                !MatchesDigits(series, key.Substring(22, 3)) ||
                !MatchesDigits(number, key.Substring(25, 9)) ||
                issuerId.PadLeft(14, '0') != key.Substring(6, 14) ||
                date.ToString("yyMM", Invariant) != key.Substring(2, 4) ||
                RequiredText(ide, "cUF") != key[..2])
                throw Invalid("Dados de identificação divergem da chave.");

            string? status = null;
            if (root.Name == Ns + "nfeProc")
            {
                var protocol = RequiredElement(RequiredElement(root, "protNFe"), "infProt");
                if (RequiredText(protocol, "chNFe") != key)
                    throw Invalid("Protocolo pertence a outra nota.");
                status = RequiredText(protocol, "cStat");
                if (status is not ("100" or "150"))
                    throw Invalid("Protocolo não indica autorização; requer conferência.");
            }

            var descriptions = info.Elements(Ns + "det")
                .Select(item => RequiredText(RequiredElement(item, "prod"), "xProd")).ToArray();
            if (descriptions.Length == 0) throw Invalid("Nota sem itens.");
            return new FiscalInvoice(key, date, model, series, number,
                RequiredText(emit, "xNome"), issuerId, OptionalText(dest, "xNome"), TaxId(dest),
                Array.AsReadOnly(descriptions), Money(total, "vNF") ?? throw Invalid("Valor total ausente."),
                Money(total, "vProd"), Money(total, "vDesc"), Money(total, "vICMS"),
                Money(total, "vIPI"), Money(total, "vPIS"), Money(total, "vCOFINS"),
                Money(total, "vTotTrib"), status);
        }
        catch (XmlException ex) { throw new InvalidDataException("XML inválido ou não permitido.", ex); }
    }

    private static DateOnly ParseDate(string value)
    {
        string[] formats = ["yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"];
        if (!DateTimeOffset.TryParseExact(value, formats, Invariant, DateTimeStyles.None, out var parsed))
            throw Invalid("Data de emissão inválida.");
        // Mantém a data civil do emissor, sem converter para UTC.
        return DateOnly.FromDateTime(parsed.DateTime);
    }

    private static bool MatchesDigits(string input, string fixedDigits) =>
        input.Length > 0 && input.Length <= fixedDigits.Length &&
        input.All(c => c is >= '0' and <= '9') && input.PadLeft(fixedDigits.Length, '0') == fixedDigits;

    private static string? TaxId(XElement? element)
    {
        var cnpj = OptionalText(element, "CNPJ");
        var cpf = OptionalText(element, "CPF");
        if (cnpj is not null && cpf is not null) throw Invalid("CPF e CNPJ simultâneos.");
        var value = cnpj ?? cpf;
        if (value is not null && !(cnpj is null ? InvoiceIdentity.IsCpfFormat(value) : InvoiceIdentity.IsCnpjFormat(value)))
            throw Invalid("CPF/CNPJ com formato inválido.");
        return value;
    }

    private static decimal? Money(XElement parent, string name)
    {
        var raw = OptionalText(parent, name);
        if (raw is null) return null;
        if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, Invariant, out var amount) ||
            amount < 0 || amount > 9_999_999_999_999.99m || decimal.Round(amount, 2) != amount)
            throw Invalid("Valor monetário inválido: " + name);
        return amount;
    }

    private static XElement? OptionalElement(XElement? parent, string name)
    {
        var elements = parent?.Elements(Ns + name).Take(2).ToArray();
        if (elements is { Length: > 1 }) throw Invalid("Campo repetido: " + name);
        return elements?.FirstOrDefault();
    }
    private static XElement RequiredElement(XElement parent, string name) =>
        OptionalElement(parent, name) ?? throw Invalid("Campo ausente: " + name);
    private static string? OptionalText(XElement? parent, string name)
    {
        var element = OptionalElement(parent, name);
        if (element is null) return null;
        if (element.HasElements || string.IsNullOrWhiteSpace(element.Value))
            throw Invalid("Campo inválido: " + name);
        return element.Value.Trim();
    }
    private static string RequiredText(XElement parent, string name) =>
        OptionalText(parent, name) ?? throw Invalid("Campo ausente: " + name);
    private static InvalidDataException Invalid(string message) => new(message);
}
