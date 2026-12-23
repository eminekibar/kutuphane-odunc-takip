using System.Security.Claims;
using KutuphaneOdunc.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace KutuphaneOdunc.Services;

// Giriş yapıldığında oturum çerezine yazılan bilgilere (claim) ad soyadı da ekler.
// Identity varsayılan olarak kullanıcı kimliğini, e-postayı ve rolleri ekliyor; ad soyad bizim alanımız.
// Böylece menü ve formlar ad soyadı her seferinde veritabanından okumadan gösterebiliyor.
public class AppClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(CurrentUser.FullNameClaim, user.FullName));
        return identity;
    }
}
