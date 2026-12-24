using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// Ödevdeki dört kabul senaryosu (#88). Her senaryo örnek verinin yüklendiği temiz veritabanıyla başlıyor.
// Kullanılan hesaplar, adımlar ve gözlenen sonuçlar README'deki tabloda (#90); testler o tabloyla aynı sırayı izliyor.
// Çakışma senaryolarında (S2, S4) her kullanıcı ayrı bir tarayıcı bağlamında, yani ayrı çerezli ayrı oturumda.
//
// SCREENSHOTS=1 ise her senaryonun sonunda docs/images/senaryolar altına ekran görüntüsü kaydedilir.
public class KabulSenaryolariTestleri : E2ETest
{
    public KabulSenaryolariTestleri(AppFixture app) : base(app) { }

    protected override bool HerTesteTemizVeritabani => true;

    // Her test oturumlarını kendisi açıyor.
    protected override string? Hesap => null;

    private static readonly bool EkranGoruntusuAl = Environment.GetEnvironmentVariable("SCREENSHOTS") == "1";

    private static async Task EkranGoruntusuAsync(IPage page, string ad)
    {
        if (!EkranGoruntusuAl)
            return;

        var klasor = Path.Combine(RepoKoku(), "docs", "images", "senaryolar");
        Directory.CreateDirectory(klasor);
        await page.ScreenshotAsync(new()
        {
            Path = Path.Combine(klasor, $"{ad}.png"),
            // Görünen alan yeterli; tam sayfada yan menü ekran yüksekliğinde kalıp yarıda kesiliyor.
            FullPage = false,
            Animations = ScreenshotAnimations.Disabled
        });
    }

    private static string RepoKoku()
    {
        var klasor = new DirectoryInfo(AppContext.BaseDirectory);
        while (klasor is not null && !File.Exists(Path.Combine(klasor.FullName, "KutuphaneOdunc.sln")))
            klasor = klasor.Parent;
        return klasor?.FullName ?? throw new InvalidOperationException("Çözüm klasörü bulunamadı.");
    }

    private static ILocator Kart(IPage page, string baslik) =>
        page.Locator(".loan-status").Filter(new() { HasText = baslik });

    private static ILocator TeslimTarihi(ILocator kart) => kart.Locator(".facts dd").Nth(2);

    private static ILocator Kullanilabilir(IPage page) => page.Locator(".book-details .facts dd").Last;

    private static async Task FormuHazirlaAsync(IPage page, string kitapId)
    {
        await GitAsync(page, $"/books/{kitapId}");
        await page.Locator(".borrow-button").ClickAsync();
        await page.Locator("#borrow-accept").CheckAsync();
    }

    // S1 - Geçerli ödünç ve uzatma (uye1)
    [Fact]
    public async Task S1_gecerli_odunc_uzatma_ve_yeniden_baslatma()
    {
        var page = await YeniOturumAsync(UyeEposta);

        // 1-2: ödünç al; kod LIB- ile başlıyor, son teslim bugün + 14 gün.
        await FormuHazirlaAsync(page, "B007");
        await page.Locator("main form button[type=submit]").ClickAsync();
        await Expect(page.Locator(".result .code")).ToHaveTextAsync(new Regex($@"^LIB-{Bugun.Year}-\d+$"));
        await Expect(page.Locator(".result-facts dd").Nth(1)).ToHaveTextAsync(Tarih(Bugun.AddDays(14)));
        var kod = (await page.Locator(".result .code").TextContentAsync())!.Trim();

        // 3: uzat; son teslim bugün + 21 gün.
        await GitAsync(page, "/my-loans");
        var kart = Kart(page, "Hücreden Organizmaya");
        await Expect(TeslimTarihi(kart)).ToHaveTextAsync(Tarih(Bugun.AddDays(14)));
        await kart.Locator(".extend-button").ClickAsync();
        await Expect(TeslimTarihi(kart)).ToHaveTextAsync(Tarih(Bugun.AddDays(21)));

        // 4: ikinci uzatma yok.
        await Expect(kart.Locator(".extend-button")).ToBeDisabledAsync();
        await Expect(kart.Locator(".extend-reason")).ToHaveTextAsync("Süre bir kez uzatılabilir.");
        await Expect(kart.Locator(".badge-extended")).ToBeVisibleAsync();

        // 5: uygulama yeniden başlatılıyor (aynı veritabanı dosyası). Yeni oturumda kayıt aynı.
        await App.YenidenBaslatAsync();
        var yeniSayfa = await YeniOturumAsync(null);
        await GirisYapAsync(yeniSayfa, UyeEposta);
        await GitAsync(yeniSayfa, $"/my-loans/{kod}");
        await Expect(yeniSayfa.Locator(".loan-status .code")).ToHaveTextAsync(kod);
        await Expect(TeslimTarihi(yeniSayfa.Locator(".loan-status"))).ToHaveTextAsync(Tarih(Bugun.AddDays(21)));
        await Expect(yeniSayfa.Locator(".loan-status .extend-button")).ToBeDisabledAsync();

        await EkranGoruntusuAsync(yeniSayfa, "S1-uzatilmis-kayit-yeniden-baslatma-sonrasi");
    }

    // S2 - Son kopya (uye1 ve uye2, iki ayrı oturum)
    [Fact]
    public async Task S2_son_kopyayi_ayni_anda_iki_uye_isteyince_biri_almali()
    {
        var uye1 = await YeniOturumAsync(UyeEposta);
        var uye2 = await YeniOturumAsync(Uye2Eposta);

        // 1: B005'in tek kopyası var; ikisi de formu açıp onay kutusunu işaretliyor.
        await FormuHazirlaAsync(uye1, "B005");
        await FormuHazirlaAsync(uye2, "B005");
        await Expect(Kullanilabilir(uye1)).ToHaveTextAsync("1");
        await Expect(Kullanilabilir(uye2)).ToHaveTextAsync("1");

        // 2: iki gönderim aynı anda.
        await Task.WhenAll(
            uye1.Locator("main form button[type=submit]").ClickAsync(),
            uye2.Locator("main form button[type=submit]").ClickAsync());

        // 3: tam olarak biri kod aldı, diğeri ret mesajı gördü. Hangi mesajın geldiği isteklerin sunucuya
        // varış sırasına bağlı: ön kontrolden önce yetişirse "son kopyası az önce...", sonra gelirse "kopyası yok".
        await Expect(uye1.Locator(".result")).ToBeVisibleAsync();
        await Expect(uye2.Locator(".result")).ToBeVisibleAsync();
        var basarili = new List<IPage>();
        foreach (var page in new[] { uye1, uye2 })
        {
            if (await page.Locator(".result.alert-success").CountAsync() == 1)
                basarili.Add(page);
            else
                await Expect(page.Locator(".result.alert-danger")).ToHaveTextAsync(new Regex(
                    "Bu kitabın son kopyası az önce başka bir üye tarafından ödünç alındı\\.|Bu kitabın şu anda ödünç alınabilir kopyası yok\\."));
        }
        Assert.Single(basarili);
        var kaybeden = basarili[0] == uye1 ? uye2 : uye1;
        await EkranGoruntusuAsync(kaybeden, "S2-son-kopya-reddedilen-uye");

        // 4: iki sayfa da yenileniyor: kullanılabilir 0, negatif değil; buton pasif.
        foreach (var page in new[] { uye1, uye2 })
        {
            await YenileAsync(page);
            await Expect(Kullanilabilir(page)).ToHaveTextAsync("0");
            await Expect(page.Locator(".borrow-button")).ToBeDisabledAsync();
        }

        // 5: görevli B005 için tek açık kayıt görüyor.
        var gorevli = await YeniOturumAsync(GorevliEposta);
        await GitAsync(gorevli, "/staff/loans");
        await gorevli.Locator(".view-all").ClickAsync();
        await gorevli.Locator("#loan-state").SelectOptionAsync("Active");
        await gorevli.Locator("#loan-search").FillAsync("Ağ Güvenliğinin Temelleri");
        await Expect(gorevli.Locator(".loan-row")).ToHaveCountAsync(1);
        await EkranGoruntusuAsync(gorevli, "S2-gorevli-tek-acik-kayit");
    }

    // S3 - İade ve gecikme (gorevli, aynı oturumda iki sekme)
    [Fact]
    public async Task S3_gecikmis_kaydin_iadesi_ve_ikinci_sekmede_tekrar_iade()
    {
        var page = await YeniOturumAsync(GorevliEposta);

        // 1: B003'ün kullanılabilir sayısı not ediliyor; 101 gecikenlerde.
        await GitAsync(page, "/books/B003");
        var once = int.Parse((await Kullanilabilir(page).TextContentAsync())!);
        await GitAsync(page, "/staff/loans");
        var satir = page.Locator(".loan-row").Filter(new() { HasText = Kod(101) });
        await Expect(satir.Locator(".overdue-days")).ToHaveTextAsync("6 gün gecikti");

        // İkinci sekme listeyi iade öncesinde açıyor.
        var ikinciSekme = await page.Context.NewPageAsync();
        await GitAsync(ikinciSekme, "/staff/loans");
        var eskiSatir = ikinciSekme.Locator(".loan-row").Filter(new() { HasText = Kod(101) });
        await Expect(eskiSatir.Locator(".return-button")).ToBeVisibleAsync();

        // 2: iade; sayı bir arttı.
        await satir.Locator(".return-button").ClickAsync();
        await page.Locator(".confirm-yes").ClickAsync();
        await Expect(page.Locator(".feedback")).ToHaveTextAsync(
            $"İade alındı. Veri Yapıları ve Algoritmalar için kullanılabilir kopya: {once + 1}.");
        await Expect(page.Locator(".empty")).ToHaveTextAsync("Gecikmiş kayıt yok.");
        await EkranGoruntusuAsync(page, "S3-iade-alindi");

        // 3: ikinci sekmede aynı kayıt için tekrar onay: reddediliyor, sayı değişmiyor.
        await eskiSatir.Locator(".return-button").ClickAsync();
        await ikinciSekme.Locator(".confirm-yes").ClickAsync();
        await Expect(ikinciSekme.Locator(".feedback[role=alert]")).ToHaveTextAsync(
            "Bu kayıt zaten iade edilmiş; kopya sayısı değişmedi.");
        await EkranGoruntusuAsync(ikinciSekme, "S3-ikinci-sekmede-tekrar-iade");

        await GitAsync(page, "/books/B003");
        await Expect(Kullanilabilir(page)).ToHaveTextAsync((once + 1).ToString());
    }

    // S4 - Kayıt erişimi (uye1 ve uye2, iki ayrı oturum)
    [Fact]
    public async Task S4_uye_baskasinin_kaydini_goremez()
    {
        var uye1 = await YeniOturumAsync(UyeEposta);
        var uye2 = await YeniOturumAsync(Uye2Eposta);

        // 1: uye1'in 102 kaydının son teslim tarihi.
        await GitAsync(uye1, $"/my-loans/{Kod(102)}");
        var teslim = TeslimTarihi(uye1.Locator(".loan-status"));
        await Expect(teslim).ToHaveTextAsync(Tarih(Bugun.AddDays(9)));

        // 2: uye2 aynı adresi açınca erişim reddediliyor; kaydın hiçbir bilgisi sayfada yok.
        await GitAsync(uye2, $"/my-loans/{Kod(102)}");
        await Expect(uye2.Locator("main [role=alert]")).ToHaveTextAsync("Bu kayda erişim yetkiniz yok.");
        await Expect(uye2.Locator("main")).Not.ToContainTextAsync("Rüzgârın Getirdiği Mektuplar");
        await Expect(uye2.Locator("main")).Not.ToContainTextAsync("Deniz Yılmaz");
        await EkranGoruntusuAsync(uye2, "S4-erisim-reddedildi");

        // 3: uye2'nin listesinde 102 yok.
        await GitAsync(uye2, "/my-loans");
        await Expect(uye2.Locator(".loan-status").First).ToBeVisibleAsync();
        await Expect(uye2.Locator("main")).Not.ToContainTextAsync(Kod(102));

        // 4: uye1 için kayıt değişmedi.
        await YenileAsync(uye1);
        await Expect(teslim).ToHaveTextAsync(Tarih(Bugun.AddDays(9)));
    }
}
