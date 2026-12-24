using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;

namespace KutuphaneOdunc.Tests.Fakes;

// Testlerde kitap ve kayıt oluştururken tekrar eden kısımlar.
public static class TestData
{
    private static readonly Dictionary<string, Category> Categories = new();

    // Aynı ad her çağrıda aynı Id'yi alır; aynı kategorideki kitaplar CategoryId ile eşleşir.
    public static Category Kategori(string ad)
    {
        lock (Categories)
        {
            if (!Categories.TryGetValue(ad, out var category))
            {
                category = new Category { Id = Categories.Count + 1, Name = ad };
                Categories[ad] = category;
            }
            return category;
        }
    }

    // Sayfa ve bileşen testleri için kitap, servisin döndürdüğü biçimde.
    public static BookView KitapGorunumu(string id, string baslik = "Kitap", string yazar = "Yazar",
        string kategori = "Kategori", int toplam = 3, int mevcut = 3, int yil = 2020,
        string yayinevi = "Örnek Yayınları", string? kapak = null)
    {
        var category = Kategori(kategori);
        return new BookView(id, baslik, yazar, category.Id, category.Name, yayinevi, yil, kapak, toplam, mevcut);
    }

    public static ApplicationUser Uye(string adSoyad, string eposta) => new() { FullName = adSoyad, Email = eposta };

    // localStorage'a yazılacak biçim (LibraryState kayıtları böyle saklıyor).
    public static List<StoredLoan> Saklanan(IEnumerable<Loan> kayitlar) => kayitlar.Select(StoredLoan.From).ToList();
}
