using GarageBalance.Api.Application.Common;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GarageBalance.Api.Application.Reports;

internal static class ConsolidatedReportPdfDocumentBuilder
{
    private const string AccentColor = "#1D4ED8";
    private const string MonthHeaderColor = "#1E3A8A";
    private const string HeaderBackground = "#E8EEF8";
    private const string BorderColor = "#CBD5E1";
    private const string MutedTextColor = "#475569";

    static ConsolidatedReportPdfDocumentBuilder()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Build(ConsolidatedReportDto report, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(style => style.FontFamily("Lato").FontSize(8.5f));

                page.Header()
                    .PaddingBottom(10)
                    .Column(column =>
                    {
                        column.Spacing(3);
                        column.Item()
                            .Text("Консолидированный отчёт")
                            .Bold()
                            .FontSize(18)
                            .FontColor(AccentColor);
                        column.Item()
                            .Text($"Период: {report.PeriodFrom:MM.yyyy} - {report.PeriodTo:MM.yyyy}")
                            .FontColor(MutedTextColor);
                    });

                page.Content()
                    .Column(column =>
                    {
                        column.Spacing(12);
                        foreach (var month in report.MonthlyRows)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            column.Item()
                                .EnsureSpace(110)
                                .Table(table => AddMonthTable(table, month));
                        }
                    });

                page.Footer()
                    .PaddingTop(8)
                    .AlignRight()
                    .DefaultTextStyle(style => style.FontSize(8).FontColor(MutedTextColor))
                    .Text(text =>
                    {
                        text.Span("Страница ");
                        text.CurrentPageNumber();
                        text.Span(" из ");
                        text.TotalPages();
                    });
            });
        }).GeneratePdf();
        cancellationToken.ThrowIfCancellationRequested();
        return content;
    }

    private static void AddMonthTable(TableDescriptor table, MonthlyReportRowDto month)
    {
        table.ColumnsDefinition(columns =>
        {
            columns.ConstantColumn(100);
            columns.RelativeColumn();
            columns.ConstantColumn(100);
        });

        table.Header(header =>
        {
            header.Cell()
                .ColumnSpan(3)
                .Element(MonthHeaderCell)
                .Text($"Месяц: {month.AccountingMonth:MM.yyyy}")
                .Bold()
                .FontSize(10)
                .FontColor(Colors.White);

            AddHeaderCell(header, "Поступления, руб.");
            AddHeaderCell(header, "Услуга");
            AddHeaderCell(header, "Выплаты, руб.");
        });

        var flows = ConsolidatedServiceFlows.ForMonth(month);
        if (flows.Count == 0)
        {
            AddBodyCell(table, string.Empty, true);
            AddBodyCell(table, "Нет поступлений и выплат", false);
            AddBodyCell(table, string.Empty, true);
        }

        foreach (var flow in flows)
        {
            AddBodyCell(table, flow.Income.HasValue ? MoneyFormatting.Format(flow.Income.Value) : string.Empty, true);
            AddBodyCell(table, flow.ServiceName, false);
            AddBodyCell(table, flow.Expense.HasValue ? MoneyFormatting.Format(flow.Expense.Value) : string.Empty, true);
        }

        AddTotalCell(table, MoneyFormatting.Format(month.IncomeTotal), true);
        AddTotalCell(table, "ИТОГО");
        AddTotalCell(table, MoneyFormatting.Format(month.ExpenseTotal), true);

        table.Cell()
            .ColumnSpan(3)
            .Element(SummaryCell)
            .Row(row =>
            {
                AddSummaryValue(row, "Разница", month.IncomeTotal - month.ExpenseTotal);
                AddSummaryValue(row, "Остаток по счёту на начало", month.BankBalanceOpening);
                AddSummaryValue(row, "Остаток по счёту на конец", month.BankBalanceClosing);
            });
    }

    private static void AddHeaderCell(TableCellDescriptor header, string value)
    {
        header.Cell()
            .Element(HeaderCell)
            .Text(value)
            .Bold();
    }

    private static void AddBodyCell(TableDescriptor table, string value, bool alignRight)
    {
        var cell = table.Cell().Element(BodyCell);
        if (alignRight)
        {
            cell = cell.AlignRight();
        }

        cell.Text(value);
    }

    private static void AddTotalCell(TableDescriptor table, string value, bool alignRight = false)
    {
        var cell = table.Cell().Element(TotalCell);
        if (alignRight)
        {
            cell = cell.AlignRight();
        }

        cell.Text(value).Bold();
    }

    private static void AddSummaryValue(RowDescriptor row, string label, decimal value)
    {
        row.RelativeItem()
            .PaddingRight(12)
            .Text(text =>
            {
                text.Span($"{label}: ").FontColor(MutedTextColor);
                text.Span(MoneyFormatting.Format(value)).Bold();
            });
    }

    private static IContainer MonthHeaderCell(IContainer container)
    {
        return container
            .Background(MonthHeaderColor)
            .Border(0.75f)
            .BorderColor(BorderColor)
            .PaddingHorizontal(7)
            .PaddingVertical(6)
            .AlignMiddle()
            .AlignCenter();
    }

    private static IContainer HeaderCell(IContainer container)
    {
        return container
            .Background(HeaderBackground)
            .Border(0.75f)
            .BorderColor(BorderColor)
            .PaddingHorizontal(5)
            .PaddingVertical(5)
            .AlignMiddle()
            .AlignCenter();
    }

    private static IContainer BodyCell(IContainer container)
    {
        return container
            .ShowEntire()
            .MinHeight(22)
            .Border(0.5f)
            .BorderColor(BorderColor)
            .PaddingHorizontal(5)
            .PaddingVertical(4)
            .AlignMiddle();
    }

    private static IContainer TotalCell(IContainer container)
    {
        return container
            .ShowEntire()
            .Background("#EFF6FF")
            .Border(0.75f)
            .BorderColor(AccentColor)
            .PaddingHorizontal(5)
            .PaddingVertical(5)
            .AlignMiddle();
    }

    private static IContainer SummaryCell(IContainer container)
    {
        return container
            .ShowEntire()
            .Background("#F8FAFC")
            .Border(0.75f)
            .BorderColor(BorderColor)
            .PaddingHorizontal(7)
            .PaddingVertical(6)
            .AlignMiddle();
    }
}
