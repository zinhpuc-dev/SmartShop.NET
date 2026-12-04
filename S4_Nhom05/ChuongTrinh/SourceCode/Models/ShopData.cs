// Mục đích: Hàm tiện ích dùng chung trong giao diện cửa hàng.
namespace SmartShop.Web.Models;

public static class ShopData
{
    // Giải thích: Định dạng tiền theo quy ước tiếng Việt.
    public static string Vnd(decimal amount) => string.Format(System.Globalization.CultureInfo.GetCultureInfo("vi-VN"), "{0:N0}₫", amount);
}
