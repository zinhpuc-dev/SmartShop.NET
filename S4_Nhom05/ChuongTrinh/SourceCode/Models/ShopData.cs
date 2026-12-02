namespace SmartShop.Web.Models;

public static class ShopData
{
    public static string Vnd(decimal amount) => string.Format(System.Globalization.CultureInfo.GetCultureInfo("vi-VN"), "{0:N0}₫", amount);
}
