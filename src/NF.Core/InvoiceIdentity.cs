namespace NF.Core;

/// <summary>Validação estrutural local da chave NF-e. Não consulta autorização fiscal.</summary>
public static class InvoiceIdentity
{
    public static bool IsValidAccessKey(string? key)
    {
        if (key is null || key.Length != 44 || key.Any(c => c < '0' || c > '9'))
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
            sum += (key[i] - '0') * weight;
            weight = weight == 9 ? 2 : weight + 1;
        }
        var digit = 11 - sum % 11;
        if (digit >= 10) digit = 0;
        return digit == key[43] - '0';
    }
}
