using Bunit;
using KutuphaneOdunc.Components.Pages;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using static KutuphaneOdunc.Tests.Fakes.TestData;

namespace KutuphaneOdunc.Tests.Pages;

public class BooksPageTests : BunitContext
{
    private static BookView[] OrnekKitaplar() =>
    [
        KitapGorunumu("B001", "Yazılım Tasarımına Giriş", "Ayşe Yılmaz", "Bilgisayar Bilimleri", toplam: 5, mevcut: 3),
        KitapGorunumu("B002", "Araştırma Yöntemlerine Giriş", "Murat Demir", "Bilim", toplam: 2, mevcut: 0)
    ];

    [Fact]
    public void Sayfa_acilinca_kitaplar_ve_kategoriler_listelenmeli()
    {
        Services.AddSingleton<ICatalogService>(new FakeCatalogService(OrnekKitaplar()));

        var cut = Render<Books>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".book-card").Count));
        Assert.Empty(cut.FindAll(".loading"));
        var kategoriler = cut.FindAll("#book-category option").Select(o => o.TextContent).ToList();
        Assert.Equal(new[] { "Tüm kategoriler", "Bilgisayar Bilimleri", "Bilim" }, kategoriler);
    }

    [Fact]
    public void Kitaplar_yuklenirken_yukleniyor_yazmali()
    {
        var bekleyen = new BekleyenCatalogService();
        Services.AddSingleton<ICatalogService>(bekleyen);

        var cut = Render<Books>();

        Assert.Equal("Yükleniyor...", cut.Find(".loading").TextContent);
        Assert.Empty(cut.FindAll(".book-card"));

        cut.InvokeAsync(() => bekleyen.Tamamla(OrnekKitaplar()));

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".book-card").Count));
    }

    [Fact]
    public void Kitaplar_okunamazsa_hata_mesaji_gorunmeli()
    {
        Services.AddSingleton<ICatalogService>(new HataVerenCatalogService());

        var cut = Render<Books>();

        cut.WaitForAssertion(() =>
            Assert.Contains("Kitap listesi yüklenemedi", cut.Find(".alert-danger").TextContent));
        Assert.Empty(cut.FindAll(".book-card"));
    }

    [Fact]
    public void Kitap_secilince_detay_sayfasina_gidilmeli()
    {
        Services.AddSingleton<ICatalogService>(new FakeCatalogService(OrnekKitaplar()));
        var navigation = Services.GetRequiredService<NavigationManager>();

        var cut = Render<Books>();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".book-card").Count));

        // Liste ada göre sıralı geldiği için kart sırasıyla değil adıyla bulunuyor (#49).
        cut.FindAll(".book-card").Single(k => k.QuerySelector(".title")!.TextContent == "Yazılım Tasarımına Giriş").Click();

        Assert.EndsWith("/books/B001", navigation.Uri);
    }

    // Sonucu test istediğinde veren servis: "Yükleniyor..." durumunu yakalamak için.
    private sealed class BekleyenCatalogService : ICatalogService
    {
        private readonly TaskCompletionSource<IReadOnlyList<BookView>> _sonuc = new();
        private FakeCatalogService _gercek = new();

        public Task<IReadOnlyList<BookView>> GetBooksAsync() => _sonuc.Task;
        public Task<BookView?> GetBookAsync(string id) => _gercek.GetBookAsync(id);
        public Task<IReadOnlyList<Category>> GetCategoriesAsync() => _gercek.GetCategoriesAsync();

        public void Tamamla(BookView[] kitaplar)
        {
            _gercek = new FakeCatalogService(kitaplar);
            _sonuc.SetResult(kitaplar);
        }
    }

    // Veritabanına ulaşılamamış gibi hata fırlatan servis.
    private sealed class HataVerenCatalogService : ICatalogService
    {
        private static Task<T> Hata<T>() => Task.FromException<T>(new InvalidOperationException("Veritabanına ulaşılamadı."));

        public Task<IReadOnlyList<BookView>> GetBooksAsync() => Hata<IReadOnlyList<BookView>>();
        public Task<BookView?> GetBookAsync(string id) => Hata<BookView?>();
        public Task<IReadOnlyList<Category>> GetCategoriesAsync() => Hata<IReadOnlyList<Category>>();
    }
}
