using System.ComponentModel.DataAnnotations;

namespace KutuphaneOdunc.Models;

// Ad soyad ve e-posta formda oturumdaki kullanıcının profilinden dolu ve salt okunur gelir (#83).
// Kayıt bu bilgilerle değil, oturumdaki kullanıcının kimliğiyle açılır; doğrulama yine sunucuda da yapılır.
public class BorrowFormModel
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(60, MinimumLength = 3, ErrorMessage = "Ad soyad 3 ile 60 karakter arasında olmalıdır.")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    public string Email { get; set; } = "";

    // [Required] bool için işe yaramaz (false da bir değer); sadece true kabul edilsin diye Range.
    [Range(typeof(bool), "true", "true", ErrorMessage = "Devam etmek için onay kutusunu işaretleyin.")]
    public bool AcceptTerms { get; set; }
}
