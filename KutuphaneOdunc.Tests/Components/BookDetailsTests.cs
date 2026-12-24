using Bunit;
using KutuphaneOdunc.Components.Shared;
using KutuphaneOdunc.Models;
using static KutuphaneOdunc.Tests.Fakes.TestData;

namespace KutuphaneOdunc.Tests.Components;

public class BookDetailsTests : BunitContext
{
    private static BookView OrnekKitap(int mevcutKopya = 3) =>
        KitapGorunumu("B001", "Yazılım Tasarımına Giriş", "Ayşe Yılmaz", "Bilgisayar Bilimleri",
            toplam: 5, mevcut: mevcutKopya, yil: 2022, kapak: "images/B001.svg");

    private static List<string> Bilgiler(IRenderedComponent<BookDetails> cut) =>
        cut.FindAll(".facts dd").Select(d => d.TextContent.Trim()).ToList();

    [Fact]
    public void Kitap_bilgileri_gosterilmeli()
    {
        var cut = Render<BookDetails>(p => p.Add(x => x.Book, OrnekKitap()));

        Assert.Equal("Yazılım Tasarımına Giriş", cut.Find("h1").TextContent);
        Assert.Equal("Ayşe Yılmaz", cut.Find(".author").TextContent);
        Assert.Equal(new[] { "Örnek Yayınları", "2022", "5", "3" }, Bilgiler(cut));
    }

    [Fact]
    public void Normal_durumda_buton_aktif_olmali_ve_mesaj_olmamali()
    {
        var cut = Render<BookDetails>(p => p.Add(x => x.Book, OrnekKitap()));

        Assert.False(cut.Find("button").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll(".borrow-reason"));
    }

    // Buton durumunu sayfa seçer (BorrowAvailability); bileşen her durum için doğru metni göstermeli.
    [Theory]
    [InlineData(BorrowAvailability.StaffAccount, "Görevli hesabıyla ödünç alınamaz.")]
    [InlineData(BorrowAvailability.AlreadyBorrowed, "Bu kitabı zaten ödünç aldınız.")]
    [InlineData(BorrowAvailability.NoCopies, "Şu anda ödünç alınabilir kopya yok.")]
    public void Pasif_durumlarda_buton_pasif_olmali_ve_sebebi_yazmali(BorrowAvailability durum, string mesaj)
    {
        var cut = Render<BookDetails>(p => p
            .Add(x => x.Book, OrnekKitap())
            .Add(x => x.Availability, durum));

        Assert.True(cut.Find(".borrow-button").HasAttribute("disabled"));
        Assert.Equal(mesaj, cut.Find(".borrow-reason").TextContent.Trim());
    }

    [Fact]
    public void Giris_yapilmamissa_buton_yerine_giris_linki_olmali()
    {
        var cut = Render<BookDetails>(p => p
            .Add(x => x.Book, OrnekKitap())
            .Add(x => x.Availability, BorrowAvailability.SignInRequired));

        Assert.Empty(cut.FindAll(".borrow-button"));
        var link = cut.Find(".sign-in-link");
        Assert.Equal("Ödünç almak için giriş yapın", link.TextContent);
        Assert.Equal("Account/Login?ReturnUrl=%2Fbooks%2FB001", link.GetAttribute("href"));
    }

    [Fact]
    public void Zaten_odunc_alinmissa_kayda_link_verilmeli()
    {
        var cut = Render<BookDetails>(p => p
            .Add(x => x.Book, OrnekKitap())
            .Add(x => x.Availability, BorrowAvailability.AlreadyBorrowed)
            .Add(x => x.ActiveLoanCode, "LIB-2026-105"));

        Assert.Equal("my-loans/LIB-2026-105", cut.Find(".borrow-reason a").GetAttribute("href"));
    }

    [Fact]
    public void Pasif_butonun_sebebi_ekran_okuyucuya_baglanmali()
    {
        var cut = Render<BookDetails>(p => p
            .Add(x => x.Book, OrnekKitap(mevcutKopya: 0))
            .Add(x => x.Availability, BorrowAvailability.NoCopies));

        Assert.Equal("borrow-reason", cut.Find("button").GetAttribute("aria-describedby"));
        Assert.NotNull(cut.Find("#borrow-reason"));
    }

    [Fact]
    public void Butona_tiklayinca_OnBorrowClick_cagrilmali()
    {
        var cagrildi = false;
        var cut = Render<BookDetails>(p => p
            .Add(x => x.Book, OrnekKitap())
            .Add(x => x.OnBorrowClick, () => cagrildi = true));

        cut.Find("button").Click();

        Assert.True(cagrildi);
    }

    [Fact]
    public void Gorsel_yuklenemezse_varsayilan_kapak_gosterilmeli()
    {
        var cut = Render<BookDetails>(p => p.Add(x => x.Book, OrnekKitap()));

        cut.Find("img").TriggerEvent("onerror", new Microsoft.AspNetCore.Components.Web.ErrorEventArgs());

        Assert.Equal("images/default.svg", cut.Find("img").GetAttribute("src"));
    }
}
