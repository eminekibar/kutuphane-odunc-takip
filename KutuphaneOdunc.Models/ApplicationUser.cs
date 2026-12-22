using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace KutuphaneOdunc.Models;

// Uygulamanın kullanıcısı (üye ya da görevli). E-posta, şifre ve roller Identity'nin IdentityUser sınıfından geliyor.
public class ApplicationUser : IdentityUser
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(60, MinimumLength = 3, ErrorMessage = "Ad soyad 3 ile 60 karakter arasında olmalıdır.")]
    public string FullName { get; set; } = "";

    // Üyenin ödünç kayıtları.
    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}
