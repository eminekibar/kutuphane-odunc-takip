using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;

namespace KutuphaneOdunc.Tests.Fakes;

// Testte oturumdaki kullanıcıyı elle seçmek için. Kullanıcı verilmezse giriş yapılmamış sayılır.
public class FakeCurrentUser : ICurrentUser
{
    private ApplicationUser? _user;
    private string? _role;

    public void GirisYap(ApplicationUser user, string role)
    {
        _user = user;
        _role = role;
    }

    public void CikisYap()
    {
        _user = null;
        _role = null;
    }

    public Task<string?> GetUserIdAsync() => Task.FromResult(_user?.Id);
    public Task<bool> IsInRoleAsync(string role) => Task.FromResult(_role == role);
    public Task<string?> GetFullNameAsync() => Task.FromResult(_user?.FullName);
    public Task<string?> GetEmailAsync() => Task.FromResult(_user?.Email);
}
