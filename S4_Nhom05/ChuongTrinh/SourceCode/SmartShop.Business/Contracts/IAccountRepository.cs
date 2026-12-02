using SmartShop.Business.Models;

namespace SmartShop.Business.Contracts;

public interface IAccountRepository
{
    Account? FindByEmail(string email);
    bool TryAdd(Account account);
    bool IsAccountActive(int accountId);
}
