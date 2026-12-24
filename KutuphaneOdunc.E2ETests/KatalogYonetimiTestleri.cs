using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// /staff/books: görevlinin kitap düzenlemesi. Veritabanı bütün testlerde ortak olduğu için
// kopya sayısını değiştiren test sonunda eski değeri geri yazıyor.
public class KatalogYonetimiTestleri : E2ETest
{
    public KatalogYonetimiTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => GorevliEposta;

    private ILocator Satir(string baslik) => Page.Locator(".book-row").Filter(new() { HasText = baslik });

    private async Task KopyaKaydetAsync(ILocator satir, int kopya)
    {
        await satir.Locator(".edit-button").ClickAsync();
        await Page.Locator("#edit-copies").FillAsync(kopya.ToString());
        await Page.Locator(".save-button").ClickAsync();
    }

    [Fact]
    public async Task Toplam_kopya_oduncteki_sayinin_altina_dusurulememeli()
    {
        await GitAsync("/staff/books");
        var satir = Satir("Veri Yapıları ve Algoritmalar"); // B003: 4 kopya, 1'i ödünçte (101)

        await KopyaKaydetAsync(satir, 0);
        await Expect(Page.Locator(".save-error")).ToHaveTextAsync(
            "Toplam kopya, iade edilmemiş ödünç sayısının (1) altına düşürülemez.");
        await Expect(satir.Locator(".total")).ToHaveTextAsync("4");

        await Page.Locator("#edit-copies").FillAsync("1");
        await Page.Locator(".save-button").ClickAsync();
        await Expect(Page.Locator(".feedback")).ToHaveTextAsync("Kitap güncellendi: Veri Yapıları ve Algoritmalar");
        await YenileAsync();
        await Expect(satir.Locator(".total")).ToHaveTextAsync("1");
        await Expect(satir.Locator(".available")).ToHaveTextAsync("0");

        await KopyaKaydetAsync(satir, 4);
        await Expect(satir.Locator(".available")).ToHaveTextAsync("3");
    }

    [Fact]
    public async Task Bos_formda_hata_mesajlari_gorunmeli()
    {
        await GitAsync("/staff/books");

        await Page.Locator(".new-book").ClickAsync();
        await Page.Locator(".save-button").ClickAsync();

        // Kitap adı, yazar, kategori ve yayınevi.
        await Expect(Page.Locator(".validation-message")).ToHaveCountAsync(4);
        await Expect(Page.Locator("#edit-title")).ToHaveAttributeAsync("aria-invalid", "true");
    }
}
