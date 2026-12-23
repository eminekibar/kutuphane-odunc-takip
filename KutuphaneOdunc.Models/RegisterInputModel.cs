using System.ComponentModel.DataAnnotations;

namespace KutuphaneOdunc.Models;

// Kayıt formu. Ad soyad ve e-posta mesajları ödünç formuyla (BorrowFormModel) aynı.
public class RegisterInputModel
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(60, MinimumLength = 3, ErrorMessage = "Ad soyad 3 ile 60 karakter arasında olmalıdır.")]
    [Display(Name = "Ad soyad")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az 6 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Password { get; set; } = "";

    [DataType(DataType.Password)]
    [Display(Name = "Şifre (tekrar)")]
    [Compare(nameof(Password), ErrorMessage = "Şifreler aynı değil.")]
    public string ConfirmPassword { get; set; } = "";
}
