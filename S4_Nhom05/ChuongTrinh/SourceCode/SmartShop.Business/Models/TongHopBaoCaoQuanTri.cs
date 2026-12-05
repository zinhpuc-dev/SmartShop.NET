// Mục đích: Kết quả tổng hợp số tiền và số bản ghi báo cáo.
namespace SmartShop.Business.Models;

public sealed record AdminReportTotals(decimal Amount, int RecordCount);
