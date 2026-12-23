using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #80: oturum açma ve rol bazlı erişim. Erişim tablosu pano README'sinde ve wiki 80-oturum-roller'da.

public class AnonimYetkiTestleri : E2ETest
{
    public AnonimYetkiTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => null;

    [Theory]
    [InlineData("/my-loans")]
    [InlineData("/staff/loans")]
    [InlineData("/staff/books")]
    public async Task Giris_gerektiren_sayfa_giris_sayfasina_yonlenmeli(string adres)
    {
        await Page.GotoAsync(adres);

        await Expect(Page).ToHaveURLAsync(new Regex("/Account/Login\\?ReturnUrl=", RegexOptions.IgnoreCase));
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Giriş Yap");
    }

    [Fact]
    public async Task Giris_yapinca_istenen_sayfaya_donmeli()
    {
        await Page.GotoAsync("/my-loans");
        await Page.Locator("#login-email").FillAsync(UyeEposta);
        await Page.Locator("#login-password").FillAsync(DenemeSifresi);
        await Page.Locator("main form button[type=submit]").ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("/my-loans$"));
        await Expect(Page.Locator("h1")).ToHaveTextAsync("Ödünç Kayıtlarım");
    }

    [Fact]
    public async Task Yanlis_sifrede_hata_gostermeli()
    {
        await Page.GotoAsync("/Account/Login");
        await Page.Locator("#login-email").FillAsync(UyeEposta);
        await Page.Locator("#login-password").FillAsync("YanlisSifre1!");
        await Page.Locator("main form button[type=submit]").ClickAsync();

        await Expect(Page.Locator(".alert-danger")).ToHaveTextAsync("Hata: E-posta ya da şifre yanlış.");
    }

    [Fact]
    public async Task Menude_giris_ve_kayit_linkleri_olmali()
    {
        await GitAsync("/books");

        await Expect(Page.Locator("nav a", new() { HasText = "Giriş Yap" })).ToBeVisibleAsync();
        await Expect(Page.Locator("nav a[href='Account/Register']")).ToBeVisibleAsync();
        await Expect(Page.Locator("nav a[href='my-loans']")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Kayit_olan_kullanici_uye_olarak_giris_yapmis_olmali()
    {
        var eposta = $"yeni-{Guid.NewGuid():N}@kutuphane.test";

        await Page.GotoAsync("/Account/Register");
        await Page.Locator("#register-fullname").FillAsync("Elif Demir");
        await Page.Locator("#register-email").FillAsync(eposta);
        await Page.Locator("#register-password").FillAsync("Deneme12!");
        await Page.Locator("#register-confirm-password").FillAsync("Deneme12!");
        await Page.Locator("main form button[type=submit]").ClickAsync();

        await Expect(Page.Locator(".nav-user .user-name")).ToHaveTextAsync("Elif Demir");
        await Expect(Page.Locator("nav a[href='my-loans']")).ToBeVisibleAsync();
        await Expect(Page.Locator("nav a[href='staff/loans']")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Kayit_formu_ad_soyad_ve_eposta_dogrulamali()
    {
        await Page.GotoAsync("/Account/Register");
        await Page.Locator("#register-fullname").FillAsync("Al");
        await Page.Locator("#register-email").FillAsync("ali@");
        await Page.Locator("#register-password").FillAsync("Deneme12!");
        await Page.Locator("#register-confirm-password").FillAsync("Deneme12!");
        // Tarayıcının kendi e-posta kontrolü devreye girmesin; sunucudaki doğrulama deneniyor.
        await Page.Locator("main form").EvaluateAsync("f => f.noValidate = true");
        await Page.Locator("main form button[type=submit]").ClickAsync();

        await Expect(Page.Locator(".validation-message")).ToContainTextAsync(
            ["Ad soyad 3 ile 60 karakter arasında olmalıdır.", "Geçerli bir e-posta adresi girin."]);
    }
}

public class UyeYetkiTestleri : E2ETest
{
    public UyeYetkiTestleri(AppFixture app) : base(app) { }

    [Theory]
    [InlineData("/staff/loans")]
    [InlineData("/staff/books")]
    public async Task Uye_gorevli_sayfasini_acamamali(string adres)
    {
        await Page.GotoAsync(adres);

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Bu sayfaya erişim yetkiniz yok.");
    }

    [Fact]
    public async Task Menude_ad_soyad_ve_odunc_kayitlarim_olmali_yonetim_linkleri_olmamali()
    {
        await GitAsync("/books");

        await Expect(Page.Locator(".nav-user .user-name")).ToHaveTextAsync("Deniz Yılmaz");
        await Expect(Page.Locator("nav a[href='my-loans']")).ToBeVisibleAsync();
        await Expect(Page.Locator("nav a[href='staff/loans']")).ToHaveCountAsync(0);
        await Expect(Page.Locator("nav a[href='staff/books']")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Cikis_yapinca_giris_linki_gorunmeli()
    {
        await GitAsync("/books");

        await Page.Locator("nav .logout-button").ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("/books$"));
        await Expect(Page.Locator("nav a", new() { HasText = "Giriş Yap" })).ToBeVisibleAsync();
        await Expect(Page.Locator(".nav-user")).ToHaveCountAsync(0);
    }
}

public class GorevliYetkiTestleri : E2ETest
{
    public GorevliYetkiTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => GorevliEposta;

    [Theory]
    [InlineData("/staff/loans", "Ödünç Yönetimi")]
    [InlineData("/staff/books", "Katalog Yönetimi")]
    public async Task Gorevli_yonetim_sayfalarini_acabilmeli(string adres, string baslik)
    {
        await GitAsync(adres);

        await Expect(Page.Locator("h1")).ToHaveTextAsync(baslik);
    }

    [Fact]
    public async Task Menude_yonetim_linkleri_olmali_odunc_kayitlarim_olmamali()
    {
        await GitAsync("/books");

        await Expect(Page.Locator(".nav-user .user-name")).ToHaveTextAsync("Selin Kaya");
        await Expect(Page.Locator("nav a[href='staff/loans']")).ToBeVisibleAsync();
        await Expect(Page.Locator("nav a[href='staff/books']")).ToBeVisibleAsync();
        await Expect(Page.Locator("nav a[href='my-loans']")).ToHaveCountAsync(0);
    }
}
