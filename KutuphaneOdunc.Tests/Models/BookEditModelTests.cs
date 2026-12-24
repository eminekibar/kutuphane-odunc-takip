using System.ComponentModel.DataAnnotations;
using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Tests.Models;

public class BookEditModelTests
{
    private static BookEditModel Gecerli() => new()
    {
        Title = "Yeni Kitap", Author = "Yazar", CategoryId = 1, Publisher = "Yayınevi", PublicationYear = 2020, TotalCopies = 3
    };

    private static List<string> Hatalar(Action<BookEditModel>? degistir = null)
    {
        var model = Gecerli();
        degistir?.Invoke(model);
        var sonuclar = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), sonuclar, validateAllProperties: true);
        return sonuclar.Select(s => s.ErrorMessage!).ToList();
    }

    [Fact]
    public void Gecerli_model_hata_vermemeli()
    {
        Assert.Empty(Hatalar());
        Assert.Empty(Hatalar(m => { m.PublicationYear = 1450; m.TotalCopies = 0; }));
        Assert.Empty(Hatalar(m => { m.PublicationYear = DateTime.Today.Year; m.TotalCopies = 100; }));
    }

    [Fact]
    public void Metin_alanlari_bos_ya_da_cok_uzun_olamamali()
    {
        Assert.Equal(new[] { "Kitap adı zorunludur." }, Hatalar(m => m.Title = "  "));
        Assert.Equal(new[] { "Kitap adı en fazla 150 karakter olabilir." }, Hatalar(m => m.Title = new string('a', 151)));
        Assert.Equal(new[] { "Yazar zorunludur." }, Hatalar(m => m.Author = ""));
        Assert.Equal(new[] { "Yazar en fazla 100 karakter olabilir." }, Hatalar(m => m.Author = new string('a', 101)));
        Assert.Equal(new[] { "Yayınevi zorunludur." }, Hatalar(m => m.Publisher = ""));
        Assert.Equal(new[] { "Yayınevi en fazla 100 karakter olabilir." }, Hatalar(m => m.Publisher = new string('a', 101)));
        Assert.Equal(new[] { "Kapak adresi en fazla 200 karakter olabilir." }, Hatalar(m => m.CoverUrl = new string('a', 201)));
    }

    [Fact]
    public void Kategori_secilmeli()
    {
        Assert.Equal(new[] { "Kategori seçin." }, Hatalar(m => m.CategoryId = 0));
    }

    [Fact]
    public void Basim_yili_1450_ile_bu_yil_arasinda_olmali()
    {
        var mesaj = $"Basım yılı 1450 ile {DateTime.Today.Year} arasında olmalıdır.";

        Assert.Equal(new[] { mesaj }, Hatalar(m => m.PublicationYear = 1449));
        Assert.Equal(new[] { mesaj }, Hatalar(m => m.PublicationYear = DateTime.Today.Year + 1));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Toplam_kopya_0_ile_100_arasinda_olmali(int kopya)
    {
        Assert.Equal(new[] { "Toplam kopya 0 ile 100 arasında olmalıdır." }, Hatalar(m => m.TotalCopies = kopya));
    }
}
