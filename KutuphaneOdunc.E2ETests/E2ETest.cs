using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// Bütün uçtan uca test sınıflarının ortak tabanı.
// Her test kendi tarayıcı bağlamıyla (context) başlar; localStorage boştur, testler birbirini etkilemez.
// Testler varsayılan olarak uye1 hesabıyla giriş yapmış başlar (Hesap özelliği); giriş yapmamış
// kullanıcıyı ya da görevliyi deneyen sınıflar Hesap'ı değiştirir.
[Collection(AppCollection.Name)]
public abstract class E2ETest : IAsyncLifetime
{
    protected const string Ad = "Ayşe Yılmaz";
    protected const string Eposta = "ayse@ornek.com";

    // Örnek verideki deneme hesapları (KutuphaneOdunc/Data/SeedData.cs ile aynı değerler).
    protected const string UyeEposta = "uye1@kutuphane.test";
    protected const string Uye2Eposta = "uye2@kutuphane.test";
    protected const string GorevliEposta = "gorevli@kutuphane.test";
    protected const string DenemeSifresi = "Kutuphane1!";

    // Her hesap için giriş bir kez yapılır; oturum çerezi saklanır ve sonraki testlerin bağlamına verilir.
    private static readonly Dictionary<string, string> Oturumlar = new();

    private readonly AppFixture _app;
    private IBrowserContext _context = default!;

    protected E2ETest(AppFixture app)
    {
        _app = app;
    }

    protected IPage Page { get; private set; } = default!;

    // Testin hangi hesapla giriş yapmış başlayacağı. null: giriş yapılmamış.
    protected virtual string? Hesap => UyeEposta;

    // Hesap bu değerdeyse test, kendisi için yeni kaydolmuş bir üyeyle başlar (adı Ad). Ödünç alan testler
    // bunu kullanır: aynı sınıftaki testler aynı veritabanını paylaştığı için birbirinin kayıtlarını görmezler.
    protected const string YeniUye = "yeni-uye";

    // Veritabanı her test sınıfının başında örnek verinin yüklendiği haline döndürülür (AppFixture).
    // xUnit bir sınıfın testlerini art arda çalıştırıyor; sınıf değişince sıfırlanır.
    private static Type? _sonSinif;

    // true ise veritabanı bu sınıfın her testinden önce sıfırlanır (kabul senaryoları, #88).
    protected virtual bool HerTesteTemizVeritabani => false;

    // İkinci oturumlar (YeniOturumAsync); test bitince kapatılır.
    private readonly List<IBrowserContext> _digerBaglamlar = new();

    // E2E_TRACE=1 ise her bağlamın Playwright trace'i TestResults/playwright-traces altına kaydedilir.
    // CI bu klasörü sadece testler başarısız olunca artifact olarak yüklüyor.
    private static readonly bool TraceAcik = Environment.GetEnvironmentVariable("E2E_TRACE") == "1";

    public async Task InitializeAsync()
    {
        if (_sonSinif != GetType() || HerTesteTemizVeritabani)
        {
            await _app.VeritabaniniSifirlaAsync();
            _sonSinif = GetType();
        }

        var options = BaglamAyarlari();
        if (Hesap == YeniUye)
            options.StorageState = await YeniUyeOturumuAsync();
        else if (Hesap is not null)
            options.StorageState = await OturumAsync(Hesap);

        _context = await BaglamAcAsync(options);
        Page = await _context.NewPageAsync();
    }

    private async Task<IBrowserContext> BaglamAcAsync(BrowserNewContextOptions options)
    {
        var context = await _app.Browser.NewContextAsync(options);
        if (TraceAcik)
            await context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true, Sources = true });
        return context;
    }

    private async Task BaglamKapatAsync(IBrowserContext context)
    {
        if (TraceAcik)
        {
            var klasor = Path.Combine(AppContext.BaseDirectory, "TestResults", "playwright-traces");
            await context.Tracing.StopAsync(new() { Path = Path.Combine(klasor, $"{GetType().Name}-{Guid.NewGuid():N}.zip") });
        }
        await context.CloseAsync();
    }

    // Ayrı çerezli ikinci bir tarayıcı oturumu (ödevdeki "iki ayrı oturum"). eposta null ise giriş yapılmamış.
    protected async Task<IPage> YeniOturumAsync(string? eposta)
    {
        var options = BaglamAyarlari();
        if (eposta is not null)
            options.StorageState = await OturumAsync(eposta);

        var context = await BaglamAcAsync(options);
        _digerBaglamlar.Add(context);
        return await context.NewPageAsync();
    }

    private async Task<string> YeniUyeOturumuAsync()
    {
        await using var context = await _app.Browser.NewContextAsync(BaglamAyarlari());
        await KaydolAsync(await context.NewPageAsync());

        return await context.StorageStateAsync();
    }

    // Yeni başlatılmış uygulamada da aynı tarayıcı bağlamıyla devam etmek için (bkz. AppFixture.YenidenBaslatAsync).
    protected AppFixture App => _app;

    private BrowserNewContextOptions BaglamAyarlari() => new()
    {
        BaseURL = _app.BaseUrl,
        Locale = "tr-TR",
        ViewportSize = new() { Width = 1280, Height = 900 }
    };

    private async Task<string> OturumAsync(string eposta)
    {
        var anahtar = $"{_app.BaseUrl}|{eposta}";
        if (Oturumlar.TryGetValue(anahtar, out var kayitli))
            return kayitli;

        await using var context = await _app.Browser.NewContextAsync(BaglamAyarlari());
        var page = await context.NewPageAsync();
        await GirisYapAsync(page, eposta);

        var oturum = await context.StorageStateAsync();
        Oturumlar[anahtar] = oturum;
        return oturum;
    }

    // Giriş formunu doldurup gönderir ve menüde giriş yapan kullanıcının görünmesini bekler.
    // Girişten sonra "/" adresi uygulama içinde "/books"a yönleniyor; ilk sayfanın "load" olayı bu yüzden
    // bazen hiç gelmiyordu. Adres değişince (Commit) yetiniliyor, hazır olduğu menüden anlaşılıyor.
    protected static async Task GirisYapAsync(IPage page, string eposta, string sifre = DenemeSifresi)
    {
        await page.GotoAsync("/Account/Login");
        await page.Locator("#login-email").FillAsync(eposta);
        await page.Locator("#login-password").FillAsync(sifre);
        await page.Locator("main form button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new() { WaitUntil = WaitUntilState.Commit });
        await Expect(page.Locator(".nav-user")).ToBeVisibleAsync();
    }

    public async Task DisposeAsync()
    {
        foreach (var context in _digerBaglamlar)
            await BaglamKapatAsync(context);
        await BaglamKapatAsync(_context);
    }

    protected static DateTime Bugun => DateTime.Today;

    protected static string Tarih(DateTime tarih) => tarih.ToString("dd.MM.yyyy");

    protected static string Kod(int sira) => $"LIB-{Bugun.Year}-{sira}";

    // Sayfaya gider ve Blazor'un açılıp verinin yüklenmesini bekler.
    protected Task GitAsync(string adres) => GitAsync(Page, adres);

    protected static async Task GitAsync(IPage page, string adres)
    {
        await page.GotoAsync(adres);
        await YuklenmesiniBekleAsync(page);
    }

    protected Task YenileAsync() => YenileAsync(Page);

    protected static async Task YenileAsync(IPage page)
    {
        await page.ReloadAsync();
        await YuklenmesiniBekleAsync(page);
    }

    private static async Task YuklenmesiniBekleAsync(IPage page)
    {
        // Ön render kapalı olduğu için sayfa iskeleti (.page) ancak sunucuyla bağlantı kurulup
        // ilk çizim yapıldığında görünür; görününce sayfa etkileşime hazırdır.
        await Expect(page.Locator(".page")).ToBeVisibleAsync();
        await Expect(page.Locator(".loading")).ToHaveCountAsync(0); // sayfaların "Yükleniyor..." yazısı
    }

    // localStorage'ı değiştiren bir JavaScript çalıştırır ve sayfayı yeniler (uygulama veriyi açılışta okuyor).
    protected async Task DepolamayiDegistirAsync(string script)
    {
        await Page.EvaluateAsync(script);
        await YenileAsync();
    }

    protected ILocator KitapKarti(string baslik) =>
        Page.Locator(".book-card").Filter(new() { HasText = baslik });

    protected ILocator KayitKarti(string baslik) =>
        Page.Locator(".loan-status").Filter(new() { HasText = baslik });

    protected async Task FormuAcAsync(string kitapId)
    {
        await GitAsync($"/books/{kitapId}");
        await Page.Locator(".borrow-button").ClickAsync();
    }

    // Ad ve e-posta profilden dolu geliyor; kullanıcı sadece teslim süresi onayını işaretliyor (#83).
    protected Task FormuOnaylaAsync() => Page.Locator("#borrow-accept").CheckAsync();

    protected Task FormuGonderAsync() => Page.Locator("main form button[type=submit]").ClickAsync();

    // Oturumdaki üyeyle kitabı ödünç alır ve oluşan ödünç kodunu döndürür.
    protected async Task<string> OduncAlAsync(string kitapId)
    {
        await FormuAcAsync(kitapId);
        await FormuOnaylaAsync();
        await FormuGonderAsync();

        var kod = Page.Locator(".result .code");
        await Expect(kod).ToBeVisibleAsync();
        return (await kod.TextContentAsync())!.Trim();
    }

    // Bu sayfada yeni bir üye hesabı açar; sayfa o hesapla giriş yapmış olur.
    // Aynı sınıfta, varsayılan hesabın kayıtlarını değiştirmeden ödünç almak isteyen testler için.
    protected Task YeniUyeOlAsync() => KaydolAsync(Page);

    private static async Task KaydolAsync(IPage page)
    {
        await page.GotoAsync("/Account/Register");
        await page.Locator("#register-fullname").FillAsync(Ad);
        await page.Locator("#register-email").FillAsync($"uye-{Guid.NewGuid():N}@kutuphane.test");
        await page.Locator("#register-password").FillAsync(DenemeSifresi);
        await page.Locator("#register-confirm-password").FillAsync(DenemeSifresi);
        await page.Locator("main form button[type=submit]").ClickAsync();
        await Expect(page.Locator(".nav-user .user-name")).ToHaveTextAsync(Ad);
    }
}
