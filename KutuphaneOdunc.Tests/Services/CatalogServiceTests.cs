using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;

namespace KutuphaneOdunc.Tests.Services;

public class CatalogServiceTests : IAsyncLifetime
{
    private TestDb _db = null!;
    private CatalogService _service = null!;

    public async Task InitializeAsync()
    {
        _db = await TestDb.OlusturAsync(new FixedTimeProvider(new DateTime(2026, 12, 25)));
        _service = new CatalogService(_db.Factory);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task Kitaplar_kategori_adiyla_ve_Turk_alfabesine_gore_sirali_gelmeli()
    {
        var books = await _service.GetBooksAsync();

        Assert.Equal(18, books.Count);
        Assert.All(books, b => Assert.NotEmpty(b.CategoryName));

        // İ, K'den önce gelir; alfabe bilinmeden sıralansaydı en sona giderdi.
        var idler = books.Select(b => b.Id).ToList();
        Assert.True(idler.IndexOf("B008") < idler.IndexOf("B011"));
    }

    [Fact]
    public async Task Kitap_kimligiyle_okunabilmeli()
    {
        var book = await _service.GetBookAsync("B003");

        Assert.NotNull(book);
        Assert.Equal("Veri Yapıları ve Algoritmalar", book.Title);
        Assert.Equal("Bilgisayar Bilimleri", book.CategoryName);
        Assert.Equal(4, book.TotalCopies);
        Assert.Equal(3, book.AvailableCopies);
    }

    [Fact]
    public async Task Olmayan_kitapta_null_donmeli()
    {
        Assert.Null(await _service.GetBookAsync("B999"));
    }

    [Fact]
    public async Task Kategoriler_ada_gore_sirali_gelmeli()
    {
        var categories = await _service.GetCategoriesAsync();

        Assert.Equal(
            new[] { "Bilgisayar Bilimleri", "Bilim", "Edebiyat", "Felsefe", "Tarih" },
            categories.Select(c => c.Name));
    }
}
