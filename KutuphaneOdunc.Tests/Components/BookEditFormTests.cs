using Bunit;
using KutuphaneOdunc.Components.Shared;
using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Tests.Components;

public class BookEditFormTests : BunitContext
{
    private readonly List<BookEditModel> _kaydedilenler = new();

    private static BookEditModel Model() => new()
    {
        Title = "Kitap", Author = "Yazar", CategoryId = 2, Publisher = "Yayınevi", PublicationYear = 2020, TotalCopies = 3
    };

    private IRenderedComponent<BookEditForm> Ciz(BookEditModel model, int odunc = 0) => Render<BookEditForm>(p => p
        .Add(x => x.Model, model)
        .Add(x => x.Categories, new List<Category> { new() { Id = 1, Name = "Bilim" }, new() { Id = 2, Name = "Tarih" } })
        .Add(x => x.OpenLoanCount, odunc)
        .Add(x => x.OnSave, (BookEditModel m) => _kaydedilenler.Add(m)));

    private static List<string> Hatalar(IRenderedComponent<BookEditForm> cut) =>
        cut.FindAll(".validation-message").Select(e => e.TextContent).ToList();

    [Fact]
    public void Bos_baslikla_OnSave_cagrilmamali()
    {
        var cut = Ciz(Model());

        cut.Find("#edit-title").Change("");
        cut.Find("form").Submit();

        Assert.Empty(_kaydedilenler);
        Assert.Equal(new[] { "Kitap adı zorunludur." }, Hatalar(cut));
    }

    [Fact]
    public void Gecerli_form_OnSave_i_girilen_bilgilerle_cagirmali()
    {
        var cut = Ciz(Model());

        cut.Find("#edit-title").Change("Yeni Ad");
        cut.Find("#edit-category").Change("1");
        cut.Find("#edit-copies").Change("5");
        cut.Find("form").Submit();

        var kaydedilen = Assert.Single(_kaydedilenler);
        Assert.Equal("Yeni Ad", kaydedilen.Title);
        Assert.Equal(1, kaydedilen.CategoryId);
        Assert.Equal(5, kaydedilen.TotalCopies);
    }

    [Fact]
    public void Sayi_olmayan_kopya_icin_Turkce_mesaj_gorunmeli()
    {
        var cut = Ciz(Model());

        cut.Find("#edit-copies").Change("");
        cut.Find("form").Submit();

        Assert.Empty(_kaydedilenler);
        Assert.Contains("Toplam kopya sayı olmalıdır.", Hatalar(cut));
    }

    [Fact]
    public void Oduncteki_kopya_sayisi_varsa_yazmali()
    {
        Assert.Equal("Şu an ödünçte: 2. Toplam kopya bunun altına inemez.", Ciz(Model(), odunc: 2).Find("#edit-copies-note").TextContent);
        Assert.Empty(Ciz(Model()).FindAll("#edit-copies-note"));
    }

    [Fact]
    public void Kayit_surerken_buton_pasif_olmali()
    {
        var bekleyen = new TaskCompletionSource();
        var cut = Render<BookEditForm>(p => p
            .Add(x => x.Model, Model())
            .Add(x => x.Categories, new List<Category>())
            .Add(x => x.OnSave, (BookEditModel _) => bekleyen.Task));

        cut.Find("form").Submit();
        Assert.True(cut.Find(".save-button").HasAttribute("disabled"));

        bekleyen.SetResult();
        cut.WaitForAssertion(() => Assert.False(cut.Find(".save-button").HasAttribute("disabled")));
    }
}
