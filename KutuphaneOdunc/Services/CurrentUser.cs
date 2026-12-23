using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace KutuphaneOdunc.Services;

public class CurrentUser : ICurrentUser
{
    // Ad soyad oturuma bu adla eklenecek (#80).
    public const string FullNameClaim = "full_name";

    private readonly AuthenticationStateProvider _authentication;

    public CurrentUser(AuthenticationStateProvider authentication)
    {
        _authentication = authentication;
    }

    public Task<string?> GetUserIdAsync() => FindAsync(ClaimTypes.NameIdentifier);

    public async Task<bool> IsInRoleAsync(string role) => (await GetUserAsync()).IsInRole(role);

    public Task<string?> GetFullNameAsync() => FindAsync(FullNameClaim);

    public Task<string?> GetEmailAsync() => FindAsync(ClaimTypes.Email);

    private async Task<string?> FindAsync(string claimType) => (await GetUserAsync()).FindFirst(claimType)?.Value;

    private async Task<ClaimsPrincipal> GetUserAsync() => (await _authentication.GetAuthenticationStateAsync()).User;
}
