using System.ComponentModel.DataAnnotations;
using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Tests.Models;

// Kayıt formunun doğrulaması. Sayfadaki DataAnnotationsValidator da aynı öznitelikleri kullanıyor.
public class RegisterInputModelTests
{
    private static RegisterInputModel GecerliForm() => new()
    {
        FullName = "Ayşe Yılmaz",
        Email = "ayse@ornek.com",
        Password = "Deneme12!",
        ConfirmPassword = "Deneme12!"
    };

    private static List<string> HatalarAlan(RegisterInputModel model, string alan)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results.Where(r => r.MemberNames.Contains(alan)).Select(r => r.ErrorMessage!).ToList();
    }

    [Fact]
    public void Gecerli_form_hatasiz_olmali()
    {
        var model = GecerliForm();
        var results = new List<ValidationResult>();

        Assert.True(Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));
    }

    [Fact]
    public void Ad_soyad_bos_olamaz()
    {
        var model = GecerliForm();
        model.FullName = "";

        Assert.Equal(["Ad soyad zorunludur."], HatalarAlan(model, nameof(RegisterInputModel.FullName)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(61)]
    public void Ad_soyad_3_ile_60_karakter_arasinda_olmali(int uzunluk)
    {
        var model = GecerliForm();
        model.FullName = new string('a', uzunluk);

        Assert.Equal(["Ad soyad 3 ile 60 karakter arasında olmalıdır."], HatalarAlan(model, nameof(RegisterInputModel.FullName)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(60)]
    public void Ad_soyad_sinirdaki_uzunluklarda_gecerli_olmali(int uzunluk)
    {
        var model = GecerliForm();
        model.FullName = new string('a', uzunluk);

        Assert.Empty(HatalarAlan(model, nameof(RegisterInputModel.FullName)));
    }

    [Theory]
    [InlineData("ali@")]
    [InlineData("ali")]
    public void Gecersiz_eposta_kabul_edilmemeli(string eposta)
    {
        var model = GecerliForm();
        model.Email = eposta;

        Assert.Equal(["Geçerli bir e-posta adresi girin."], HatalarAlan(model, nameof(RegisterInputModel.Email)));
    }

    [Fact]
    public void Eposta_bos_olamaz()
    {
        var model = GecerliForm();
        model.Email = "";

        Assert.Equal(["E-posta zorunludur."], HatalarAlan(model, nameof(RegisterInputModel.Email)));
    }

    [Fact]
    public void Sifre_en_az_6_karakter_olmali()
    {
        var model = GecerliForm();
        model.Password = model.ConfirmPassword = "Ab1!";

        Assert.Equal(["Şifre en az 6 karakter olmalıdır."], HatalarAlan(model, nameof(RegisterInputModel.Password)));
    }

    [Fact]
    public void Sifreler_ayni_olmali()
    {
        var model = GecerliForm();
        model.ConfirmPassword = "Baska12!";

        Assert.Equal(["Şifreler aynı değil."], HatalarAlan(model, nameof(RegisterInputModel.ConfirmPassword)));
    }
}
