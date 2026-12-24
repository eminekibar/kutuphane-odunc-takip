using Bunit;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using StaffBooks = KutuphaneOdunc.Components.Pages.Staff.Books;

namespace KutuphaneOdunc.Tests.Pages;

public class StaffBooksPageTests : BunitContext
{
    private readonly FakeCatalogAdminService _yonetim = new();
    private readonly ToastService _toasts = new();

    public StaffBooksPageTests()
    {
        Services.AddSingleton<ICatalogService>(new FakeCatalogService(
            new BookView("B001", "Araştırma Yöntemleri", "Ayşe Yılmaz", 1, "Bilim", "Yayınevi", 2020, null, 4, 3),
            new BookView("B002", "İstanbul'da Son Vapur", "Işık Kaya", 2, "Edebiyat", "Yayınevi", 2021, "images/B002.svg", 2, 2)));
        Services.AddSingleton<ICatalogAdminService>(_yonetim);
        Services.AddSingleton(_toasts);
    }

    private static void DuzenleyiAc(IRenderedComponent<StaffBooks> cut, int satir) =>
        cut.FindAll(".edit-button")[satir].Click();

    [Fact]
    public void Tabloda_toplam_kullanilabilir_ve_odunctekiler_yazmali()
    {
        var satir = Render<StaffBooks>().FindAll(".book-row")[0];

        Assert.Contains("Araştırma Yöntemleri", satir.TextContent);
        Assert.Equal("4", satir.QuerySelector(".total")!.TextContent);
        Assert.Equal("3", satir.QuerySelector(".available")!.TextContent);
        Assert.Equal("1", satir.QuerySelector(".on-loan")!.TextContent);
        Assert.Equal("images/default.svg", satir.QuerySelector("img")!.GetAttribute("src"));
    }

    [Theory]
    [InlineData("istanbul", 1)]
    [InlineData("IŞIK", 1)]
    [InlineData("yok böyle", 0)]
    [InlineData("", 2)]
    public void Arama_ad_ve_yazarda_Turkce_harflere_duyarsiz_olmali(string arama, int beklenen)
    {
        var cut = Render<StaffBooks>();

        cut.Find("#staff-book-search").Input(arama);

        Assert.Equal(beklenen, cut.FindAll(".book-row").Count);
    }

    [Fact]
    public void Duzenle_formu_kitabin_bilgileriyle_acmali_ve_kaydetmeli()
    {
        var cut = Render<StaffBooks>();

        DuzenleyiAc(cut, 0);
        Assert.Equal("Araştırma Yöntemleri", cut.Find("#edit-title").GetAttribute("value"));
        Assert.Contains("Şu an ödünçte: 1", cut.Find("#edit-copies-note").TextContent);
        cut.Find("#edit-copies").Change("6");
        cut.Find("form").Submit();

        var (id, model) = Assert.Single(_yonetim.Istekler);
        Assert.Equal("B001", id);
        Assert.Equal(6, model.TotalCopies);
        cut.WaitForAssertion(() => Assert.Equal("Kaydedildi.", cut.Find(".feedback").TextContent));
        Assert.Empty(cut.FindAll("form"));
        Assert.Equal(ToastKind.Success, Assert.Single(_toasts.Messages).Kind);
    }

    [Fact]
    public void Sunucu_reddederse_mesaj_gorunmeli_ve_form_acik_kalmali()
    {
        _yonetim.Sonuc = OperationResult.Fail("Toplam kopya, iade edilmemiş ödünç sayısının (1) altına düşürülemez.");
        var cut = Render<StaffBooks>();

        DuzenleyiAc(cut, 0);
        cut.Find("#edit-copies").Change("0");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(_yonetim.Sonuc.Message, cut.Find("[role=alert]").TextContent));
        Assert.Equal("0", cut.Find("#edit-copies").GetAttribute("value"));
        Assert.Empty(_toasts.Messages);
    }

    [Fact]
    public void Yeni_kitap_bos_formla_acilmali_ve_Vazgec_kapatmali()
    {
        var cut = Render<StaffBooks>();

        cut.Find(".new-book").Click();
        Assert.Equal("Yeni kitap", cut.Find(".form-title").TextContent);
        cut.Find("form").Submit();
        Assert.Empty(_yonetim.Istekler);

        cut.Find("#edit-title").Change("Kitap");
        cut.Find("#edit-author").Change("Yazar");
        cut.Find("#edit-category").Change("2");
        cut.Find("#edit-publisher").Change("Yayınevi");
        cut.Find("form").Submit();
        Assert.Null(Assert.Single(_yonetim.Istekler).Id);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("form")));
        cut.Find(".new-book").Click();
        cut.Find(".cancel-button").Click();
        Assert.Empty(cut.FindAll("form"));
    }
}
