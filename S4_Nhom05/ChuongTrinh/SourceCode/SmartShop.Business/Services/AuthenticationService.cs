using System.Net.Mail;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;
using SmartShop.Business.Security;

// Mục đích: Nghiệp vụ đăng nhập và đăng ký tài khoản khách hàng.
namespace SmartShop.Business.Services;

public sealed class AuthenticationService(IAccountRepository accounts)
{
    // Giải thích: Tìm tài khoản và xác minh mật khẩu.
    public Account? SignIn(string email, string password)
    {
        var account = accounts.FindByEmail(NormalizeEmail(email));
        return account is not null && PasswordSecurity.Verify(password, account.PasswordSalt, account.PasswordHash)
            ? account
            : null;
    }

    // Giải thích: Kiểm tra dữ liệu và tạo tài khoản khách hàng.
    public bool RegisterCustomer(string fullName, string email, string phone, string password, out string error)
    {
        fullName = fullName.Trim();
        email = NormalizeEmail(email);
        phone = phone.Trim();

        if (fullName.Length is < 2 or > 120)
        {
            error = "Họ tên cần có từ 2 đến 120 ký tự.";
            return false;
        }
        if (!IsEmail(email))
        {
            error = "Email chưa đúng định dạng.";
            return false;
        }
        var phoneDigits = new string(phone.Where(char.IsDigit).ToArray());
        if (phoneDigits.Length is < 9 or > 15)
        {
            error = "Số điện thoại cần có từ 9 đến 15 chữ số.";
            return false;
        }
        if (password.Length < 8)
        {
            error = "Mật khẩu cần có ít nhất 8 ký tự.";
            return false;
        }
        if (accounts.FindByEmail(email) is not null)
        {
            error = "Email này đã được đăng ký.";
            return false;
        }

        var (salt, hash) = PasswordSecurity.CreateHash(password);
        var account = new Account(0, fullName, email, AccountRoles.Customer, salt, hash, phone);
        if (!accounts.TryAdd(account))
        {
            error = "Email này đã được đăng ký.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    // Giải thích: Chuẩn hóa email để so sánh nhất quán.
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    // Giải thích: Kiểm tra cú pháp địa chỉ email.
    private static bool IsEmail(string email)
    {
        try { return new MailAddress(email).Address == email; }
        catch (FormatException) { return false; }
    }
}
