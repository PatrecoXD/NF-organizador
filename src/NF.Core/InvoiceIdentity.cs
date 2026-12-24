namespace NF.Core;

/// <summary>Validação estrutural local da chave NF-e. Não consulta autorização fiscal.</summary>
public static class InvoiceIdentity
{
    public static bool IsCnpjFormat(string value) => value.Length == 14 &&
        value[..12].All(c => IsDigit(c) || c is >= 'A' and <= 'Z') && value[12..].All(IsDigit);
    public static bool IsCpfFormat(string value) => value.Length == 11 && value.All(IsDigit);
    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    public static bool IsValidAccessKey(string? key)
    {
        if (key is null || key.Length != 44 ||
            !key[..6].All(IsDigit) || !IsCnpjFormat(key.Substring(6,14)) || !key[20..].All(IsDigit))
            return false;

        // Apenas NF-e (55) e NFC-e (65); demais modelos ficam fora deste validador.
        if (key.Substring(20, 2) is not ("55" or "65"))
            return false;

        if (!int.TryParse(key.Substring(4, 2), out var month) || month is < 1 or > 12)
            return false;

        var sum = 0;
        var weight = 2;
        for (var i = 42; i >= 0; i--)
        {
            // NT Conjunta 2025.001: ASCII menos 48 também para as letras do CNPJ.
            sum += (key[i] - '0') * weight;
            weight = weight == 9 ? 2 : weight + 1;
        }
        var digit = 11 - sum % 11;
        if (digit >= 10) digit = 0;
        return digit == key[43] - '0';
    }
}
