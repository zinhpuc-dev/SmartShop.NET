using SmartShop.Business.Models;

// Mục đích: Hợp đồng truy cập hồ sơ, địa chỉ, giỏ hàng, voucher và đơn khách hàng.
namespace SmartShop.Business.Contracts;

public interface ICustomerCommerceRepository
{
    void EnsureSchema();
    CustomerProfile? GetProfile(int userAccountId);
    bool UpdateProfile(int userAccountId, string fullName, string phone, byte[] expectedVersion);
    IReadOnlyList<CustomerAddress> GetAddresses(int userAccountId);
    bool SaveAddress(int userAccountId, CustomerAddress address);
    bool DeleteAddress(int userAccountId, int addressId);
    IReadOnlyList<ShoppingCartLine> GetCart(int userAccountId);
    string? AddToCart(int userAccountId, string productCode, int quantity);
    string? UpdateCartQuantity(int userAccountId, string productCode, int quantity);
    VoucherQuote PreviewVoucher(int userAccountId, string code);
    bool RemoveFromCart(int userAccountId, string productCode);
    CheckoutResult PlaceOrder(int userAccountId, CheckoutRequest request);
    IReadOnlyList<CustomerOrder> GetOrders(int userAccountId);
    CustomerCancellationOutcome RequestOrderCancellation(int userAccountId, string orderCode);
}
