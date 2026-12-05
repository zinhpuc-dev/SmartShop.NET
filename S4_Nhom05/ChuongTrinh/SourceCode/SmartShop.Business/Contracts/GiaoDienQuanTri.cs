using SmartShop.Business.Models;

// Mục đích: Hợp đồng truy cập nghiệp vụ và dữ liệu Admin.
namespace SmartShop.Business.Contracts;

public interface IAdminRepository
{
    IReadOnlyList<string[]> GetCustomers();
    IReadOnlyList<string[]> GetOrders();
    CustomerOrder? GetOrderDetails(string orderCode);
    IReadOnlyList<string[]> GetReceipts();
    IReadOnlyList<string[]> GetAdjustments();
    IReadOnlyList<string[]> GetSuppliers();
    IReadOnlyList<string[]> GetInventory();
    IReadOnlyList<string[]> GetCategories();
    IReadOnlyList<string[]> GetAuditHistory();
    void EnsureWorkflowSchema();
    void LogAdminAction(string actor, string entityType, string entityCode, string action, string fromState, string toState, string? details);
    bool SetCustomerLocked(string customerCode, bool locked);
    string? CreateProduct(string name, string category, decimal listPrice, decimal salePrice, string? description);
    bool UpdateProduct(string productCode, string name, string category, decimal listPrice, decimal salePrice, string? description);
    bool SetProductActive(string productCode, bool active);
    string? RecordReceipt(Guid requestKey, string supplierCode, string productCode, int quantity, decimal unitCost, DateTime receivedAt);
    bool ReviewReceipt(string receiptCode, bool approve);
    bool AdjustStock(Guid requestKey, string productCode, int countedQuantity, string reason, byte[] expectedVersion);
    void ApproveOrder(string orderCode, string? bankReference);
    void StartShipping(string orderCode);
    void CompleteOrder(string orderCode, bool confirmCodPayment);
    void FailOrder(string orderCode);
    void CancelPendingOrder(string orderCode, string? refundReference);
    void RejectCancellationRequest(string orderCode);
    void RejectPendingOrder(string orderCode);
    void RestockFailedOrder(string orderCode);
    int CountCustomers();
    int CountPendingOrders();
    (decimal Revenue, int CompletedOrders, int PendingReceipts, int LockedCustomers) GetOverviewStats();
    AdminReportTotals GetRevenue(DateOnly from, DateOnly to);
    AdminReportTotals GetPurchaseCosts(DateOnly from, DateOnly to);
}
