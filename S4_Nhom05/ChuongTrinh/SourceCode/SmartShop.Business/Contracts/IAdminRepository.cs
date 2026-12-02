using SmartShop.Business.Models;

namespace SmartShop.Business.Contracts;

public interface IAdminRepository
{
    IReadOnlyList<string[]> GetCustomers();
    IReadOnlyList<string[]> GetOrders();
    IReadOnlyList<string[]> GetReceipts();
    IReadOnlyList<string[]> GetAdjustments();
    int CountCustomers();
    int CountPendingOrders();
    AdminReportTotals GetRevenue(DateOnly from, DateOnly to);
    AdminReportTotals GetPurchaseCosts(DateOnly from, DateOnly to);
}
