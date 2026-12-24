namespace NF.Core;

/// <summary>Dados extraídos do documento, sem confirmação de situação fiscal online.</summary>
public sealed record FiscalInvoice(
    string AccessKey, DateOnly IssueDate, string Model, string Series, string Number,
    string IssuerName, string IssuerTaxId, string? RecipientName, string? RecipientTaxId,
    IReadOnlyList<string> Descriptions, decimal Total, decimal? ProductsTotal,
    decimal? Discount, decimal? Icms, decimal? Ipi, decimal? Pis, decimal? Cofins,
    decimal? EstimatedTax, string? DocumentStatus)
{
    public InvoicePeriod Period => new(IssueDate);
}
