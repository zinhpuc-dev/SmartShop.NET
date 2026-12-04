using SmartShop.Business.Models;

// Mục đích: Hợp đồng truy cập dữ liệu tài khoản.
namespace SmartShop.Business.Contracts;

public interface IAccountRepository
{
    Account? FindByEmail(string email);
    bool TryAdd(Account account);
    bool IsAccountActive(int accountId);
}
