using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using piGOOrderTrack.UI.Models.ViewModels;
using piGOOrderTrack.UI.Services;

namespace piGOOrderTrack.UI.Controllers;

public class DashboardController : Controller
{
    private readonly IStatisticsService _statisticsService;

    public DashboardController(IStatisticsService statisticsService)
    {
        _statisticsService = statisticsService;
    }

    public IActionResult Index() => View();

    /// <summary>Card summary. from/to are LOCAL date-times ("yyyy-MM-ddTHH:mm"); default = current business day (06:00 → 03:00).</summary>
    [HttpGet]
    public async Task<IActionResult> Summary(DateTime? from, DateTime? to)
    {
        var (fromUtc, toUtc) = ResolveWindow(from, to);
        var summary = await _statisticsService.GetSummaryAsync(fromUtc, toUtc);
        return Json(summary);
    }

    /// <summary>Product sales report. Same window semantics as Summary; optional category filter.</summary>
    [HttpGet]
    public async Task<IActionResult> ProductSales(DateTime? from, DateTime? to, int? categoryId)
    {
        var (fromUtc, toUtc) = ResolveWindow(from, to);
        var rows = await _statisticsService.GetProductSalesAsync(fromUtc, toUtc, categoryId);
        return Json(rows);
    }

    [HttpGet]
    public async Task<IActionResult> CancelledItems(DateTime? from, DateTime? to)
    {
        var (fromUtc, toUtc) = ResolveWindow(from, to);
        return Json(await _statisticsService.GetCancelledItemsAsync(fromUtc, toUtc));
    }

    [HttpGet]
    public async Task<IActionResult> DeletedPayments(DateTime? from, DateTime? to)
    {
        var (fromUtc, toUtc) = ResolveWindow(from, to);
        return Json(await _statisticsService.GetDeletedPaymentsAsync(fromUtc, toUtc));
    }

    [HttpGet]
    public async Task<IActionResult> Categories()
    {
        return Json(await _statisticsService.GetCategoryOptionsAsync());
    }

    private static (DateTime FromUtc, DateTime ToUtc) ResolveWindow(DateTime? from, DateTime? to)
    {
        if (from is null && to is null)
        {
            return BusinessDay.CurrentWindow();
        }

        var current = BusinessDay.CurrentWindow();
        var fromUtc = from is null ? current.FromUtc : BusinessDay.ToUtc(from.Value);
        var toUtc = to is null ? current.ToUtc : BusinessDay.ToUtc(to.Value);
        return (fromUtc, toUtc);
    }

    [HttpPost]
    public IActionResult ExportReport([FromBody] ExportReportRequest request)
    {
        using var workbook = new XLWorkbook();

        AddSummarySheet(workbook, request.Summary);
        AddProductSalesSheet(workbook, request.Rows);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;

        var fileName = $"rapor-{DateTime.Now:yyyyMMdd-HHmm}.xlsx";
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            fileName);
    }

    private static void AddSummarySheet(XLWorkbook workbook, StatsSummaryDto summary)
    {
        var sheet = workbook.Worksheets.Add("Özet");

        // Başlık / dönem bilgisi
        sheet.Cell(1, 1).Value = "İstatistik Özeti";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;

        sheet.Cell(2, 1).Value = "Dönem";
        sheet.Cell(2, 2).Value = $"{summary.From:dd.MM.yyyy HH:mm} — {summary.To:dd.MM.yyyy HH:mm}";

        // Kart değerleri (Ciro / Alınan / Alınmamış)
        var cardLabels = new (string Label, decimal Value)[]
        {
            ("Ciro", summary.Revenue),
            ("Alınan Ödeme", summary.Collected),
            ("Alınmamış Ödeme", summary.Uncollected),
        };

        int row = 4;
        foreach (var (label, value) in cardLabels)
        {
            sheet.Cell(row, 1).Value = label;
            sheet.Cell(row, 1).Style.Font.Bold = true;
            sheet.Cell(row, 2).Value = value;
            sheet.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00 ₺";
            row++;
        }

        // Ödeme yöntemine göre dağılım tablosu
        row += 1;
        sheet.Cell(row, 1).Value = "Ödeme Yöntemi";
        sheet.Cell(row, 2).Value = "Tutar";
        sheet.Range(row, 1, row, 2).Style.Font.Bold = true;
        sheet.Range(row, 1, row, 2).Style.Fill.BackgroundColor = XLColor.FromHtml("#f0f0f0");
        row++;

        foreach (var method in summary.PaymentMethodBreakdown)
        {
            sheet.Cell(row, 1).Value = method.PaymentMethodName;
            sheet.Cell(row, 2).Value = method.Amount;
            sheet.Cell(row, 2).Style.NumberFormat.Format = "#,##0.00 ₺";
            row++;
        }

        sheet.Columns().AdjustToContents();
    }

    private static void AddProductSalesSheet(XLWorkbook workbook, List<ProductSalesRowDto> rows)
    {
        var sheet = workbook.Worksheets.Add("Ürün Satışları");

        var headers = new[] { "Ürün", "Kategori", "Satılan Adet", "Ciro" };
        for (int col = 0; col < headers.Length; col++)
        {
            sheet.Cell(1, col + 1).Value = headers[col];
        }
        sheet.Range(1, 1, 1, headers.Length).Style.Font.Bold = true;
        sheet.Range(1, 1, 1, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#f0f0f0");

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var excelRow = i + 2;
            sheet.Cell(excelRow, 1).Value = r.ProductName;
            sheet.Cell(excelRow, 2).Value = r.CategoryName;
            sheet.Cell(excelRow, 3).Value = r.Quantity;
            sheet.Cell(excelRow, 4).Value = r.Revenue;
            sheet.Cell(excelRow, 4).Style.NumberFormat.Format = "#,##0.00 ₺";
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
    }

}
