using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// K11: sayfa yenilense de veriler kalmalı
public class KalicilikTestleri : E2ETest
{
    public KalicilikTestleri(AppFixture app) : base(app) { }

    // Her test yeni kaydolmuş bir üyeyle başlar; kopya sayısı önceki değere göre karşılaştırılıyor.
    protected override string? Hesap => YeniUye;

    [Fact]
    public async Task K11_yenileme_sonrasi_kopya_sayisi_kalmali()
    {
        await OduncAlAsync("B001");
        var sayi = await Page.Locator(".available").TextContentAsync();

        await YenileAsync();
        await Expect(Page.Locator(".available")).ToHaveTextAsync(sayi!);
        await Expect(Page.Locator(".borrow-button")).ToBeDisabledAsync();
    }

    [Fact]
    public async Task K11_yeni_sekmede_de_kitap_odunc_alinmis_gorunmeli()
    {
        await OduncAlAsync("B003");

        var yeniSekme = await Page.Context.NewPageAsync();
        await yeniSekme.GotoAsync("/books/B003");

        await Expect(yeniSekme.Locator(".borrow-button")).ToBeDisabledAsync();
    }

    [Fact]
    public async Task Bozuk_veride_uygulama_cokmemeli()
    {
        await GitAsync("/books");
        await DepolamayiDegistirAsync("localStorage.setItem('kutuphane.loans', 'bozuk veri');");

        await Expect(Page.Locator(".book-card")).ToHaveCountAsync(18);
        await Expect(Page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
    }
}
