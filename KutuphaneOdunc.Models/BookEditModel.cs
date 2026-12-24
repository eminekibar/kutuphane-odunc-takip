using System.ComponentModel.DataAnnotations;

namespace KutuphaneOdunc.Models;

// Görevlinin kitap ekleme ve düzenleme formu. Aynı kurallar kaydederken sunucuda yeniden kontrol edilir.
public class BookEditModel
{
    [Required(ErrorMessage = "Kitap adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Kitap adı en fazla 150 karakter olabilir.")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Yazar zorunludur.")]
    [StringLength(100, ErrorMessage = "Yazar en fazla 100 karakter olabilir.")]
    public string Author { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Kategori seçin.")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Yayınevi zorunludur.")]
    [StringLength(100, ErrorMessage = "Yayınevi en fazla 100 karakter olabilir.")]
    public string Publisher { get; set; } = "";

    [PublicationYear]
    public int PublicationYear { get; set; } = DateTime.Today.Year;

    [Range(0, 100, ErrorMessage = "Toplam kopya 0 ile 100 arasında olmalıdır.")]
    public int TotalCopies { get; set; } = 1;

    // Boş bırakılırsa varsayılan kapak gösterilir.
    [StringLength(200, ErrorMessage = "Kapak adresi en fazla 200 karakter olabilir.")]
    public string? CoverUrl { get; set; }
}

// Üst sınır içinde bulunulan yıl. [Range] sadece sabit sayı kabul ettiği için ayrı bir kural yazıldı.
public sealed class PublicationYearAttribute : ValidationAttribute
{
    public const int FirstYear = 1450;

    public override bool IsValid(object? value) => value is int year && year >= FirstYear && year <= DateTime.Today.Year;

    public override string FormatErrorMessage(string name) =>
        $"Basım yılı {FirstYear} ile {DateTime.Today.Year} arasında olmalıdır.";
}
