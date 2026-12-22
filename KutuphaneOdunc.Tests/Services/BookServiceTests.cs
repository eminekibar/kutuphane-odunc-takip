using KutuphaneOdunc.Services;
using Microsoft.Extensions.FileProviders;

namespace KutuphaneOdunc.Tests.Services;

// BookService kitapları wwwroot/data/books.json dosyasından okur. Testler geçici bir klasöre
// aynı yolda bir dosya yazıp servisi o klasöre bakan bir PhysicalFileProvider ile çalıştırır.
public sealed class BookServiceTests : IDisposable
{
    private const string SampleJson = """
        [
          {
            "id": "B001",
            "title": "Yazılım Tasarımına Giriş",
            "author": "Ayşe Yılmaz",
            "category": "Bilgisayar Bilimleri",
            "publisher": "Örnek Yayınları",
            "publicationYear": 2022,
            "coverUrl": "images/B001.svg",
            "totalCopies": 5,
            "availableCopies": 3
          },
          {
            "id": "B002",
            "title": "Araştırma Yöntemlerine Giriş",
            "author": "Murat Demir",
            "category": "Bilim",
            "publisher": "Akademi Kitap",
            "publicationYear": 2020,
            "coverUrl": "images/B002.svg",
            "totalCopies": 2,
            "availableCopies": 0
          }
        ]
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "kutuphane-bookservice-" + Guid.NewGuid().ToString("N"));

    public BookServiceTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* geçici klasör */ }
    }

    private BookService CreateService(string? json)
    {
        if (json is not null)
        {
            var path = Path.Combine(_root, "data", "books.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }

        return new BookService(new PhysicalFileProvider(_root));
    }

    [Fact]
    public async Task Json_dosyasindaki_kitap_sayisi_kadar_kitap_donmeli()
    {
        var service = CreateService(SampleJson);

        var books = await service.GetBooksAsync();

        Assert.Equal(2, books.Count);
    }

    [Fact]
    public async Task Ayni_kategorideki_kitaplar_ayni_kategori_kimligini_almali()
    {
        var service = CreateService(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "books.json")));

        var books = await service.GetBooksAsync();

        foreach (var group in books.GroupBy(b => b.Category.Name))
        {
            Assert.Single(group.Select(b => b.CategoryId).Distinct());
            Assert.All(group, b => Assert.Equal(b.CategoryId, b.Category.Id));
        }
        Assert.Equal(books.Select(b => b.Category.Name).Distinct().Count(), books.Select(b => b.CategoryId).Distinct().Count());
    }

    [Fact]
    public async Task Kitabin_butun_alanlari_dolu_gelmeli()
    {
        var service = CreateService(SampleJson);

        var book = (await service.GetBooksAsync())[0];

        Assert.Equal("B001", book.Id);
        Assert.Equal("Yazılım Tasarımına Giriş", book.Title);
        Assert.Equal("Ayşe Yılmaz", book.Author);
        Assert.Equal("Bilgisayar Bilimleri", book.Category.Name);
        Assert.Equal("Örnek Yayınları", book.Publisher);
        Assert.Equal(2022, book.PublicationYear);
        Assert.Equal("images/B001.svg", book.CoverUrl);
        Assert.Equal(5, book.TotalCopies);
        Assert.Equal(3, book.AvailableCopies);
    }

    [Fact]
    public async Task Dosya_yoksa_anlasilir_bir_hata_vermeli()
    {
        var service = CreateService(json: null);

        var error = await Assert.ThrowsAsync<FileNotFoundException>(service.GetBooksAsync);

        Assert.Equal(BookService.BooksPath, error.FileName);
    }

    [Fact]
    public async Task Gercek_books_json_dosyasi_okunabilmeli()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "books.json"));
        var service = CreateService(json);

        var books = await service.GetBooksAsync();

        Assert.Equal(18, books.Count);
        Assert.All(books, b =>
        {
            Assert.False(string.IsNullOrWhiteSpace(b.Id));
            Assert.False(string.IsNullOrWhiteSpace(b.Title));
            Assert.True(b.TotalCopies >= 1);
        });
    }
}
