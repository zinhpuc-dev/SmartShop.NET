using SmartShop.Business.Models;

namespace SmartShop.Business.Contracts;

public interface ICustomerCommerceRepository
{
    void EnsureSchema();
    CustomerProfile? GetProfile(int userAccountId);
    IReadOnlyList<ShoppingCartLine> GetCart(int userAccountId);
    string? AddToCart(int userAccountId, string productCode, int quantity);
    string? UpdateCartQuantity(int userAccountId, string productCode, int quantity);
    bool RemoveFromCart(int userAccountId, string productCode);
    CheckoutResult PlaceOrder(int userAccountId, CheckoutRequest request);
    IReadOnlyList<CustomerOrder> GetOrders(int userAccountId);
    bool CancelPendingOrder(int userAccountId, string orderCode);
}
