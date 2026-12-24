using Bunit;
using KutuphaneOdunc.Components.Shared;
using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Tests.Components;

// Ad soyad ve e-posta oturumdaki kullanıcının profilinden gelir (#83); kullanıcı sadece onay kutusunu işaretler.
public class BorrowFormTests : BunitContext
{
    private const string AdSoyad = "Deniz Yılmaz";
    private const string Eposta = "uye1@kutuphane.test";

    private static List<string> HataMesajlari(IRenderedComponent<BorrowForm> cut) =>
        cut.FindAll(".validation-message").Select(e => e.TextContent).ToList();

    private IRenderedComponent<BorrowForm> Ciz(Func<BorrowFormModel, Task>? onSubmit = null,
        string adSoyad = AdSoyad, string eposta = Eposta) =>
        Render<BorrowForm>(p => p
            .Add(x => x.FullName, adSoyad)
            .Add(x => x.Email, eposta)
            .Add(x => x.OnSubmit, onSubmit ?? (_ => Task.CompletedTask)));

    [Fact]
    public void Ad_ve_e_posta_profilden_dolu_ve_salt_okunur_olmali()
    {
        var cut = Ciz();

        Assert.Equal(AdSoyad, cut.Find("#borrow-fullname").GetAttribute("value"));
        Assert.Equal(Eposta, cut.Find("#borrow-email").GetAttribute("value"));
        Assert.True(cut.Find("#borrow-fullname").HasAttribute("readonly"));
        Assert.True(cut.Find("#borrow-email").HasAttribute("readonly"));
    }

    [Fact]
    public void Bilgileri_duzeltmek_icin_Hesabim_linki_olmali()
    {
        var cut = Ciz();

        Assert.Equal("Account/Manage", cut.Find(".profile-note a").GetAttribute("href"));
    }

    [Fact]
    public void Onay_kutusu_isaretlenmeden_gonderilmemeli_ve_mesaj_gorunmeli()
    {
        var cagrildi = false;
        var cut = Ciz(_ => { cagrildi = true; return Task.CompletedTask; });

        cut.Find("form").Submit();

        Assert.False(cagrildi);
        Assert.Equal(new[] { "Devam etmek için onay kutusunu işaretleyin." }, HataMesajlari(cut));
        Assert.Contains("invalid", cut.Find("#borrow-accept").ClassList);
    }

    [Fact]
    public void Onay_kutusu_isaretlenince_OnSubmit_profil_bilgileriyle_cagrilmali()
    {
        BorrowFormModel? gelen = null;
        var cut = Ciz(m => { gelen = m; return Task.CompletedTask; });

        cut.Find("#borrow-accept").Change(true);
        cut.Find("form").Submit();

        Assert.NotNull(gelen);
        Assert.Equal(AdSoyad, gelen!.FullName);
        Assert.Equal(Eposta, gelen.Email);
        Assert.True(gelen.AcceptTerms);
        Assert.Empty(HataMesajlari(cut));
    }

    // Profil bilgisi kuralları geçmiyorsa (ör. çok kısa ad) form yine gönderilmez; mesaj alanın altında görünür.
    [Fact]
    public void Profildeki_ad_gecersizse_gonderilmemeli()
    {
        var cagrildi = false;
        var cut = Ciz(_ => { cagrildi = true; return Task.CompletedTask; }, adSoyad: "Al");

        cut.Find("#borrow-accept").Change(true);
        cut.Find("form").Submit();

        Assert.False(cagrildi);
        Assert.Equal(new[] { "Ad soyad 3 ile 60 karakter arasında olmalıdır." }, HataMesajlari(cut));
    }

    [Fact]
    public void Gonderim_surerken_buton_pasif_olmali_ve_Gonderiliyor_yazmali()
    {
        var bekleyen = new TaskCompletionSource();
        var cagrilmaSayisi = 0;
        var cut = Ciz(_ => { cagrilmaSayisi++; return bekleyen.Task; });
        cut.Find("#borrow-accept").Change(true);

        cut.Find("form").Submit();

        var buton = cut.Find("button[type=submit]");
        Assert.True(buton.HasAttribute("disabled"));
        Assert.Equal("Gönderiliyor…", buton.TextContent.Trim());

        // Buton pasifken form ikinci kez gönderilse de OnSubmit bir kez çağrılmış olmalı.
        cut.Find("form").Submit();
        Assert.Equal(1, cagrilmaSayisi);

        cut.InvokeAsync(bekleyen.SetResult);
        cut.WaitForAssertion(() => Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.Equal("Ödünç Al", cut.Find("button[type=submit]").TextContent.Trim());
    }

    [Fact]
    public void Vazgec_butonu_OnCancel_i_cagirmali()
    {
        var cagrildi = false;
        var cut = Render<BorrowForm>(p => p
            .Add(x => x.FullName, AdSoyad)
            .Add(x => x.Email, Eposta)
            .Add(x => x.OnCancel, () => cagrildi = true));

        cut.Find("button.btn-outline-secondary").Click();

        Assert.True(cagrildi);
    }

    [Theory]
    [InlineData("borrow-fullname", "Ad soyad")]
    [InlineData("borrow-email", "E-posta")]
    [InlineData("borrow-accept", "Kitabı 14 gün içinde teslim edeceğimi kabul ediyorum.")]
    public void Her_alanin_etiketi_olmali(string alanId, string etiket)
    {
        var cut = Ciz();

        Assert.Equal(etiket, cut.Find($"label[for='{alanId}']").TextContent);
        Assert.NotNull(cut.Find($"#{alanId}"));
    }
}
