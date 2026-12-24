using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace KutuphaneOdunc.E2ETests;

// K4 ve K6: ödünç alma. Kayıtlar veritabanında (#83); her test yeni kaydolmuş bir üyeyle başlar.
// Sınıftaki testler aynı veritabanını paylaştığı için kopya sayıları önceki değere göre karşılaştırılıyor
// ve testler farklı kitaplar kullanıyor.
public class OduncAlmaTestleri : E2ETest
{
    public OduncAlmaTestleri(AppFixture app) : base(app) { }

    protected override string? Hesap => YeniUye;

    private async Task<int> MevcutKopyaAsync(string kitapId)
    {
        await GitAsync($"/books/{kitapId}");
        return int.Parse((await Page.Locator(".available").TextContentAsync())!);
    }

    private static int Sira(string kod) => int.Parse(kod.Split('-')[2]);

    [Fact]
    public async Task K6_odunc_kodu_tarihi_ve_kopya_sayisi_dogru_olmali()
    {
        var once = await MevcutKopyaAsync("B001");

        var kod = await OduncAlAsync("B001");

        Assert.Matches(new Regex($"^LIB-{Bugun.Year}-\\d{{3,}}$"), kod);
        await Expect(Page.Locator(".result-facts dd").Nth(1)).ToHaveTextAsync(Tarih(Bugun.AddDays(14)));
        await Expect(Page.Locator(".available")).ToHaveTextAsync((once - 1).ToString());
    }

    // Örnek veride bu yıl 101–104 kodlu kayıtlar var; yeni kod bunların devamı olmalı.
    [Fact]
    public async Task K6_yeni_kod_mevcut_kayitlarin_devami_olmali()
    {
        var kod = await OduncAlAsync("B015");

        Assert.True(Sira(kod) >= 105, $"Yeni kod {kod}, örnek verideki {Kod(104)}'ten sonra gelmeli.");
    }

    [Fact]
    public async Task K4_ayni_kitap_ikinci_kez_odunc_alinamaz()
    {
        await OduncAlAsync("B004");

        await Expect(Page.Locator(".borrow-button")).ToBeDisabledAsync();
        await Expect(Page.Locator(".borrow-reason")).ToContainTextAsync("Bu kitabı zaten ödünç aldınız.");

        // Sayfa yenilense de durum veritabanından okunuyor.
        await YenileAsync();
        await Expect(Page.Locator(".borrow-button")).ToBeDisabledAsync();
        await Page.Locator(".borrow-reason a").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/my-loans/LIB-"));
    }

    [Fact]
    public async Task K6_listede_kopya_sayisi_azalmali()
    {
        var once = await MevcutKopyaAsync("B010");

        await OduncAlAsync("B010");
        await GitAsync("/books");

        await Expect(KitapKarti("İstanbul'da Son Vapur").Locator(".stock")).ToContainTextAsync($"Mevcut kopya: {once - 1}");
    }

    [Fact]
    public async Task K6_kodlar_sirayla_artmali()
    {
        var ilk = await OduncAlAsync("B017");
        var ikinci = await OduncAlAsync("B003");

        Assert.Equal(Sira(ilk) + 1, Sira(ikinci));
    }

    [Fact]
    public async Task Odunc_alininca_bildirim_gorunmeli_ve_kapatilabilmeli()
    {
        var kod = await OduncAlAsync("B007");

        var bildirim = Page.Locator(".toast-item.success");
        await Expect(bildirim).ToContainTextAsync($"Kitap ödünç alındı. Ödünç kodunuz: {kod}");

        await bildirim.Locator(".toast-close").ClickAsync();
        await Expect(bildirim).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task K6_son_kopya_alininca_stokta_yok_olmali()
    {
        await OduncAlAsync("B005");

        await Expect(Page.Locator(".available")).ToHaveTextAsync("0");
        await GitAsync("/books");
        await Expect(KitapKarti("Ağ Güvenliğinin Temelleri").Locator(".out-of-stock")).ToHaveTextAsync("Stokta yok");
    }

    [Fact]
    public async Task Odunc_alinan_kitap_Odunc_Kayitlarimda_gorunmeli()
    {
        var kod = await OduncAlAsync("B013");

        await Page.Locator(".result a[href='my-loans']").ClickAsync();

        await Expect(KayitKarti("Anadolu'da İpek Yolu Kervansarayları")).ToContainTextAsync(kod);
    }
}
