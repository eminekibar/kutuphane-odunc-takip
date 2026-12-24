using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// Kitap detay sayfası ve K3
public class KitapDetayTestleri : E2ETest
{
    public KitapDetayTestleri(AppFixture app) : base(app) { }

    [Fact]
    public async Task Kitap_bilgileri_gorunmeli()
    {
        await GitAsync("/books/B001");

        await Expect(Page.Locator("h1")).ToHaveTextAsync("Yazılım Tasarımına Giriş");
        await Expect(Page.Locator(".facts dd")).ToHaveTextAsync(new[] { "Örnek Yayınları", "2022", "5", "5" });
        await Expect(Page).ToHaveTitleAsync("Yazılım Tasarımına Giriş - Kütüphane Ödünç Takip");
        await Expect(Page.Locator(".borrow-button")).ToBeEnabledAsync();
    }

    [Fact]
    public async Task Kitap_kodu_kucuk_harfle_yazilsa_da_acilmali()
    {
        await GitAsync("/books/b001");

        await Expect(Page.Locator("h1")).ToHaveTextAsync("Yazılım Tasarımına Giriş");
    }

    [Fact]
    public async Task Olmayan_kitapta_bulunamadi_mesaji_gorunmeli()
    {
        await GitAsync("/books/XYZ");

        await Expect(Page.Locator("h1")).ToHaveTextAsync("Kitap bulunamadı");
    }

    // Örnek veride kopyası bitmiş kitap yok; tek kopyalı B005 önce yeni bir üyeye ödünç veriliyor.
    [Fact]
    public async Task K3_kopya_yoksa_odunc_al_pasif_olmali()
    {
        await YeniUyeOlAsync();
        await OduncAlAsync("B005");
        await GirisYapAsync(Page, UyeEposta);

        await GitAsync("/books/B005");

        await Expect(Page.Locator(".available")).ToHaveTextAsync("0");
        await Expect(Page.Locator(".borrow-button")).ToBeDisabledAsync();
        await Expect(Page.Locator(".borrow-reason")).ToHaveTextAsync("Şu anda ödünç alınabilir kopya yok.");
    }

    [Fact]
    public async Task Gorevli_hesabinda_odunc_al_pasif_olmali()
    {
        await GirisYapAsync(Page, GorevliEposta);

        await GitAsync("/books/B001");

        await Expect(Page.Locator(".borrow-button")).ToBeDisabledAsync();
        await Expect(Page.Locator(".borrow-reason")).ToHaveTextAsync("Görevli hesabıyla ödünç alınamaz.");
    }
}

public class KitapDetayAnonimTestleri : E2ETest
{
    public KitapDetayAnonimTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => null;

    [Fact]
    public async Task Giris_yapilmamissa_giris_linki_giris_sayfasina_goturup_geri_dondurmeli()
    {
        await GitAsync("/books/B007");
        await Expect(Page.Locator(".borrow-button")).ToHaveCountAsync(0);

        await Page.Locator(".sign-in-link").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Account/Login\\?ReturnUrl=%2Fbooks%2FB007"));

        await Page.Locator("#login-email").FillAsync(UyeEposta);
        await Page.Locator("#login-password").FillAsync(DenemeSifresi);
        await Page.Locator("main form button[type=submit]").ClickAsync();

        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/books/B007$"));
        await Expect(Page.Locator(".borrow-button")).ToBeEnabledAsync();
    }
}
