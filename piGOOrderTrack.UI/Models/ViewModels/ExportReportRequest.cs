namespace piGOOrderTrack.UI.Models.ViewModels
{
    public class ExportReportRequest
    {
        public StatsSummaryDto Summary { get; set; } = null!;
        public List<ProductSalesRowDto> Rows { get; set; } = new();
    }
}
