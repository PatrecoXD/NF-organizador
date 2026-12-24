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
Console.WriteLine($"{checks - failures}/{checks} verificações aprovadas.");
return failures == 0 ? 0 : 1;
