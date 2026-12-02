using System.Collections.Concurrent;
using SmartShop.Business.Contracts;
using SmartShop.Business.Models;
using SmartShop.Business.Security;
using SmartShop.Business.Services;

namespace SmartShop.Data;

public sealed class InMemoryAccountRepository : IAccountRepository
{
    private readonly ConcurrentDictionary<string, Account> _accounts = new(StringComparer.OrdinalIgnoreCase);
    private int _nextId;

    public InMemoryAccountRepository(bool seedDemoAdmin)
    {
        if (seedDemoAdmin)
            AddDemoAccount("Quản trị viên", "admin@smartshop.local", "Admin123!", AccountRoles.Admin);
    }

    public Account? FindByEmail(string email) => _accounts.GetValueOrDefault(email);
    public bool IsAccountActive(int accountId) => _accounts.Values.Any(account => account.Id == accountId);

    public bool TryAdd(Account account)
    {
        var stored = account with { Id = Interlocked.Increment(ref _nextId) };
        return _accounts.TryAdd(AuthenticationService.NormalizeEmail(account.Email), stored);
    }

    private void AddDemoAccount(string name, string email, string password, string role)
    {
        var (salt, hash) = PasswordSecurity.CreateHash(password);
        var id = Interlocked.Increment(ref _nextId);
        _accounts[AuthenticationService.NormalizeEmail(email)] = new Account(id, name, email, role, salt, hash);
    }
}
