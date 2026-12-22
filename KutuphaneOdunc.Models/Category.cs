using System.ComponentModel.DataAnnotations;

namespace KutuphaneOdunc.Models;

public class Category
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Kategori adı zorunludur.")]
    [StringLength(50, ErrorMessage = "Kategori adı en fazla 50 karakter olabilir.")]
    public string Name { get; set; } = "";

    public ICollection<Book> Books { get; set; } = new List<Book>();
}
