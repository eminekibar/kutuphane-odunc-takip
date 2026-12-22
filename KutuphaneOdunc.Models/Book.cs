using System.ComponentModel.DataAnnotations;

namespace KutuphaneOdunc.Models;

public class Book
{
    // "B001" biçiminde. Adresler (/books/B001) vizeden beri bu kimliği kullanıyor.
    [StringLength(10)]
    public string Id { get; set; } = "";

    [Required(ErrorMessage = "Kitap adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Kitap adı en fazla 150 karakter olabilir.")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Yazar zorunludur.")]
    [StringLength(100, ErrorMessage = "Yazar en fazla 100 karakter olabilir.")]
    public string Author { get; set; } = "";

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    [StringLength(100, ErrorMessage = "Yayınevi en fazla 100 karakter olabilir.")]
    public string Publisher { get; set; } = "";

    public int PublicationYear { get; set; }

    [StringLength(200)]
    public string? CoverUrl { get; set; }

    public int TotalCopies { get; set; }

    // Saklanır, her seferinde hesaplanmaz. Her zaman TotalCopies - (iade edilmemiş kayıt sayısı) olmalı.
    // Saklanmasının sebebi: son kopya kontrolü tek bir koşullu UPDATE ile yapılabiliyor (#82).
    public int AvailableCopies { get; set; }

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}
