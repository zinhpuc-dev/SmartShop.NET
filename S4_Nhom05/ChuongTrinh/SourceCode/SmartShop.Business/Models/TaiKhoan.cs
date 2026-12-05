// Mục đích: Kiểu dữ liệu tài khoản và vai trò.
namespace SmartShop.Business.Models;

public static class AccountRoles
{
    public const string Customer = "Customer";
    public const string Admin = "Admin";
}

public sealed record Account(
    int Id,
    string FullName,
    string Email,
    string Role,
    string PasswordSalt,
    string PasswordHash,
    string Phone = "");
