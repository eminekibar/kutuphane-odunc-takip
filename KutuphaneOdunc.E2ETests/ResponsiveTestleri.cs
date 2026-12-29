using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// #50: bonus özelliklerin ekranları 375 (telefon), 768 (tablet) ve 1280 (dizüstü) piksel genişlikte.
// Her ekranda sayfanın yana taşmadığı kontrol ediliyor.
//
// Ekran görüntüleri sadece E2E_EKRAN_KLASORU ortam değişkeni verilirse alınır (ör. wiki'nin images klasörü).
// CI'da bu değişken yok, orada görüntü alınmaz.
public class ResponsiveTestleri : E2ETest
{
    public ResponsiveTestleri(AppFixture app) : base(app) { }

    private static readonly string? EkranKlasoru = Environment.GetEnvironmentVariable("E2E_EKRAN_KLASORU");

    // Her genişlik ayrı bir test olarak çalışıyor; her testin kendi tarayıcı bağlamı var (E2ETest).
    private async Task GenislikAyarlaAsync(int genislik) =>
        await Page.SetViewportSizeAsync(genislik, 900);

    private async Task TasmaYokAsync(string ekran, int genislik)
    {
        var olcu = await Page.EvaluateAsync<int[]>(
            "() => [document.documentElement.scrollWidth, document.documentElement.clientWidth]");

        Assert.True(olcu[0] <= olcu[1],
            $"{ekran} ekranı {genislik}px genişlikte yana taşıyor: içerik {olcu[0]}px, görünen alan {olcu[1]}px.");
    }

    // tamSayfa: false ise sadece görünen alan çekilir (uzun kitap listesinin tamamı gerekmeyen ekranlar için).
    private async Task EkranGoruntusuAsync(string ekran, int genislik, bool tamSayfa)
    {
        if (string.IsNullOrWhiteSpace(EkranKlasoru))
            return;

        Directory.CreateDirectory(EkranKlasoru);
        await Page.ScreenshotAsync(new()
        {
            Path = Path.Combine(EkranKlasoru, $"50-{ekran}-{genislik}.png"),
            FullPage = tamSayfa,
            // Bildirim animasyonu bitmiş halde çekilsin.
            Animations = ScreenshotAnimations.Disabled
        });
    }

    private async Task KontrolEtAsync(string ekran, int genislik, bool tamSayfa = true)
    {
        await TasmaYokAsync(ekran, genislik);
        await EkranGoruntusuAsync(ekran, genislik, tamSayfa);
    }

    // 375'te (640px'ten dar ekranlarda) menü kapalı geliyor; menüdeki rozet ve ad soyad için önce açılmalı.
    private async Task MenuyuAcAsync(int genislik)
    {
        if (genislik > 640)
            return;

        await Page.Locator(".navbar-toggler").ClickAsync();
        await Expect(Page.Locator(".nav-user")).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Kitaplar_sayfasi_siralama_alanlariyla_tasmamali(int genislik)
    {
        await GenislikAyarlaAsync(genislik);
        await GitAsync("/books");

        await Expect(Page.Locator("#book-sort")).ToBeVisibleAsync();
        await Expect(Page.Locator("#book-available-only")).ToBeVisibleAsync();
        await KontrolEtAsync("kitaplar-siralama", genislik, tamSayfa: false);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Kitap_detayi_benzer_kitaplarla_tasmamali(int genislik)
    {
        await GenislikAyarlaAsync(genislik);
        await GitAsync("/books/B011"); // en uzun adlı kitap

        await Expect(Page.Locator(".similar-books .book-card")).Not.ToHaveCountAsync(0);
        await KontrolEtAsync("benzer-kitaplar", genislik);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Odunc_kayitlari_ozetle_tasmamali(int genislik)
    {
        await GenislikAyarlaAsync(genislik);
        await GitAsync("/my-loans");

        await Expect(Page.Locator(".loan-summary")).ToBeVisibleAsync();
        await Expect(Page.Locator(".loan-status")).ToHaveCountAsync(2);
        await KontrolEtAsync("odunc-kayitlari", genislik);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Kayit_detayi_tasmamali(int genislik)
    {
        await GenislikAyarlaAsync(genislik);
        await GitAsync($"/my-loans/{Kod(101)}");

        await Expect(Page.Locator(".loan-status")).ToBeVisibleAsync();
        await KontrolEtAsync("kayit-detayi", genislik);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Katalog_yonetimi_tablo_ve_formla_tasmamali(int genislik)
    {
        await GirisYapAsync(Page, GorevliEposta);
        await GenislikAyarlaAsync(genislik);
        await GitAsync("/staff/books");
        await Expect(Page.Locator(".book-row")).Not.ToHaveCountAsync(0);

        await Page.Locator(".edit-button").First.ClickAsync();
        await Expect(Page.Locator(".book-edit-form")).ToBeVisibleAsync();
        await KontrolEtAsync("katalog-yonetimi", genislik, tamSayfa: false);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Menu_rozet_ve_profil_alaniyla_tasmamali(int genislik)
    {
        await GenislikAyarlaAsync(genislik);
        await GitAsync("/books");

        await MenuyuAcAsync(genislik);
        await Expect(Page.Locator("nav a[href='my-loans'] .loan-badge")).ToHaveTextAsync("2");
        await Expect(Page.Locator(".nav-user .avatar")).ToHaveTextAsync("DY");
        await KontrolEtAsync("menu", genislik, tamSayfa: false);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Bildirim_gorunurken_tasmamali(int genislik)
    {
        // Üç genişlik aynı veritabanında çalışıyor; her biri yeni bir üyeyle ödünç alıyor.
        await YeniUyeOlAsync();
        await GenislikAyarlaAsync(genislik);
        await OduncAlAsync("B001");

        await Expect(Page.Locator(".toast-item")).ToBeVisibleAsync();
        await KontrolEtAsync("bildirim", genislik);

        // Bildirim görünen alanın içinde olmalı, kenardan dışarı taşmamalı.
        var kutu = await Page.Locator(".toast-item").BoundingBoxAsync();
        Assert.NotNull(kutu);
        Assert.True(kutu!.X >= 0 && kutu.X + kutu.Width <= genislik,
            $"Bildirim {genislik}px genişlikte ekranın dışına taşıyor: x={kutu.X}, genişlik={kutu.Width}.");
    }

    // #88: final sayfaları

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Odunc_yonetimi_onay_sorusuyla_tasmamali(int genislik)
    {
        await GirisYapAsync(Page, GorevliEposta);
        await GenislikAyarlaAsync(genislik);
        await GitAsync("/staff/loans");
        await Page.Locator(".view-all").ClickAsync();
        await Page.Locator(".return-button").First.ClickAsync();

        await Expect(Page.Locator(".confirm")).ToBeVisibleAsync();
        await KontrolEtAsync("odunc-yonetimi", genislik);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Giris_sayfasi_tasmamali(int genislik)
    {
        await Page.Context.ClearCookiesAsync();
        await GenislikAyarlaAsync(genislik);
        await Page.GotoAsync("/Account/Login");

        await Expect(Page.Locator("#login-email")).ToBeVisibleAsync();
        await KontrolEtAsync("giris", genislik, tamSayfa: false);
    }

    // #89: hesap sayfaları ve dokunma alanları

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Kayit_sayfasi_hata_mesajlariyla_tasmamali(int genislik)
    {
        await Page.Context.ClearCookiesAsync();
        await GenislikAyarlaAsync(genislik);
        await Page.GotoAsync("/Account/Register");
        await Page.Locator("main form button[type=submit]").ClickAsync();

        await Expect(Page.Locator("main form .text-danger").First).ToBeVisibleAsync();
        await KontrolEtAsync("kayit", genislik);
    }

    [Theory]
    [InlineData(375)]
    [InlineData(768)]
    [InlineData(1280)]
    public async Task Hesabim_sayfasi_tasmamali(int genislik)
    {
        await GenislikAyarlaAsync(genislik);
        await Page.GotoAsync("/Account/Manage");

        await Expect(Page.Locator("#manage-fullname")).ToBeVisibleAsync();
        await KontrolEtAsync("hesabim", genislik);
    }

    // Telefonda parmakla basılan her şey en az 44×44 piksel olmalı. Yazı içindeki linkler bu kuralın dışında.
    private async Task DokunmaAlanlariYeterliAsync(string ekran)
    {
        var kucukler = await Page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('button, .btn, nav a, .navbar-toggler, .form-control, .form-select')]
                .map(e => ({ e, r: e.getBoundingClientRect() }))
                .filter(({ r }) => r.width > 0 && (r.width < 43.5 || r.height < 43.5))
                .map(({ e, r }) => `${e.className || e.id} (${Math.round(r.width)}×${Math.round(r.height)})`)
            """);

        Assert.True(kucukler.Length == 0, $"{ekran} ekranında 44 pikselden küçük: {string.Join(", ", kucukler)}");
    }

    [Fact]
    public async Task Telefonda_uyenin_butonlari_en_az_44_piksel_olmali()
    {
        await GenislikAyarlaAsync(375);

        await GitAsync("/my-loans");
        await MenuyuAcAsync(375);
        await DokunmaAlanlariYeterliAsync("ödünç kayıtları ve menü");

        await FormuAcAsync("B010");
        await Expect(Page.Locator("#borrow-accept")).ToBeVisibleAsync();
        await DokunmaAlanlariYeterliAsync("ödünç alma formu");

        await Page.GotoAsync("/Account/Manage");
        await Expect(Page.Locator("#manage-fullname")).ToBeVisibleAsync();
        await DokunmaAlanlariYeterliAsync("hesabım");
    }

    [Fact]
    public async Task Telefonda_gorevlinin_butonlari_en_az_44_piksel_olmali()
    {
        await GirisYapAsync(Page, GorevliEposta);
        await GenislikAyarlaAsync(375);

        await GitAsync("/staff/loans");
        await Page.Locator(".view-all").ClickAsync();
        await Page.Locator(".return-button").First.ClickAsync();
        await Expect(Page.Locator(".confirm")).ToBeVisibleAsync();
        await DokunmaAlanlariYeterliAsync("ödünç yönetimi");

        await GitAsync("/staff/books");
        await Page.Locator(".edit-button").First.ClickAsync();
        await Expect(Page.Locator(".book-edit-form")).ToBeVisibleAsync();
        await DokunmaAlanlariYeterliAsync("katalog yönetimi");
    }
}
