using System.Globalization;

namespace NF.Core;

/// <summary>Período fiscal determinado pela data de emissão, não pela data de importação.</summary>
public readonly record struct InvoicePeriod
{
    private static readonly string[] Months =
    [
        "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
        "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro"
    ];

    public DateOnly IssueDate { get; }
    public InvoicePeriod(DateOnly issueDate) => IssueDate = issueDate;
    public string YearFolder => IssueDate.Year.ToString("D4", CultureInfo.InvariantCulture);
    public string SheetName => Months[IssueDate.Month - 1];
    public string MonthFolder => IssueDate.Month.ToString("D2", CultureInfo.InvariantCulture) + " - " + SheetName;
    public string WorkbookName => $"Notas_Fiscais_{YearFolder}.xlsx";

    // Paths are relative to the chosen workspace, not the executable's current directory.
    public string RelativeFolder => Path.Combine("NF", YearFolder, MonthFolder);
}
