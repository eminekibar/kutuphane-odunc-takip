using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;

namespace KutuphaneOdunc.Tests.Services;

// Ödünç kuralları, örnek veri yüklü gerçek SQLite üzerinde. Örnek kayıtlar:
// 101 uye1/B003 gecikmiş, 102 uye1/B009 aktif, 103 uye2/B014 iade edilmiş, 104 uye2/B016 aktif.
public class LoanServiceTests : IAsyncLifetime
{
    private static readonly DateTime Today = new(2026, 12, 25);

    private readonly FixedTimeProvider _time = new(Today.AddHours(15));
    private readonly FakeCurrentUser _user = new();
    private TestDb _db = null!;
    private LoanService _service = null!;

    public async Task InitializeAsync()
    {
        _db = await TestDb.OlusturAsync(_time);
        _service = YeniServis();
        Uye1();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private LoanService YeniServis() => new(_db.Factory, _user, _time);

    private void Uye1() => _user.GirisYap(_db.Uye1, Roles.Member);
    private void Uye2() => _user.GirisYap(_db.Uye2, Roles.Member);
    private void Gorevli() => _user.GirisYap(_db.Gorevli, Roles.Staff);

    private static BorrowFormModel Form(string ad = "Deniz Yılmaz") => new() { FullName = ad, Email = "uye1@kutuphane.test", AcceptTerms = true };

    private static void Reddedildi(string mesaj, OperationResult sonuc)
    {
        Assert.False(sonuc.Success);
        Assert.Equal(mesaj, sonuc.Message);
    }

    [Fact]
    public async Task Odunc_alinca_kod_teslim_tarihi_ve_kopya_dogru_olmali()
    {
        var once = await _db.KopyaAsync("B001");

        var sonuc = await _service.BorrowAsync("B001", Form());

        Assert.True(sonuc.Success);
        Assert.Contains("LIB-2026-105", sonuc.Message);
        var kayit = await _db.KayitAsync("LIB-2026-105");
        Assert.Equal(_db.Uye1.Id, kayit.MemberId);
        Assert.Equal(Today, kayit.BorrowedAt);
        Assert.Equal(TimeSpan.FromDays(14), kayit.DueAt - kayit.BorrowedAt);
        Assert.Equal(once - 1, await _db.KopyaAsync("B001"));
    }

    [Fact]
    public async Task Yeni_yilda_kod_sirasi_101den_baslamali()
    {
        _time.Advance(TimeSpan.FromDays(10));

        var sonuc = await _service.BorrowAsync("B001", Form());

        Assert.Equal("LIB-2027-101", sonuc.Loan?.Code);
    }

    [Fact]
    public async Task Kopyasi_kalmayan_kitap_odunc_alinamamali()
    {
        Assert.True((await _service.BorrowAsync("B005", Form())).Success);

        Uye2();
        var sonuc = await _service.BorrowAsync("B005", Form());

        Reddedildi("Bu kitabın şu anda ödünç alınabilir kopyası yok.", sonuc);
        Assert.Equal(0, await _db.KopyaAsync("B005"));
    }

    [Fact]
    public async Task Iade_edilmemis_kitap_ikinci_kez_odunc_alinamamali()
    {
        var once = await _db.KopyaAsync("B009");

        Reddedildi("Bu kitap için iade edilmemiş bir ödünç kaydınız var.", await _service.BorrowAsync("B009", Form()));

        Assert.Equal(once, await _db.KopyaAsync("B009"));
    }

    [Fact]
    public async Task Iade_edilen_kitap_tekrar_odunc_alinabilmeli()
    {
        Gorevli();
        Assert.True((await _service.ReturnAsync("LIB-2026-102")).Success);

        Uye1();
        Assert.True((await _service.BorrowAsync("B009", Form())).Success);
    }

    [Fact]
    public async Task Olmayan_kitap_odunc_alinamamali()
    {
        Reddedildi("Kitap bulunamadı.", await _service.BorrowAsync("B999", Form()));
    }

    [Fact]
    public async Task Gorevli_ve_giris_yapmamis_kullanici_odunc_alamamali()
    {
        const string mesaj = "Ödünç almak için üye hesabıyla giriş yapın.";

        Gorevli();
        Reddedildi(mesaj, await _service.BorrowAsync("B001", Form()));

        _user.CikisYap();
        Reddedildi(mesaj, await _service.BorrowAsync("B001", Form()));

        Assert.Equal(4, await _db.KayitSayisiAsync());
    }

    [Fact]
    public async Task Gecersiz_formla_kayit_olusmamali()
    {
        var once = await _db.KopyaAsync("B001");

        Reddedildi("Form bilgileri geçersiz.", await _service.BorrowAsync("B001", Form(ad: "")));

        Assert.Equal(4, await _db.KayitSayisiAsync());
        Assert.Equal(once, await _db.KopyaAsync("B001"));
    }

    // Onay kutusu tarayıcıda zorunlu; istek elle gönderilse bile sunucu kabul etmemeli (#83).
    [Fact]
    public async Task Onay_kutusu_isaretlenmeden_kayit_olusmamali()
    {
        var form = Form();
        form.AcceptTerms = false;

        Reddedildi("Form bilgileri geçersiz.", await _service.BorrowAsync("B001", form));

        Assert.Equal(4, await _db.KayitSayisiAsync());
    }

    [Fact]
    public async Task Sure_bir_kez_7_gun_uzatilabilmeli()
    {
        var once = (await _db.KayitAsync("LIB-2026-102")).DueAt;

        Assert.True((await _service.ExtendAsync("LIB-2026-102")).Success);
        Reddedildi("Bu kaydın süresi daha önce uzatıldı.", await _service.ExtendAsync("LIB-2026-102"));

        var kayit = await _db.KayitAsync("LIB-2026-102");
        Assert.Equal(once.AddDays(7), kayit.DueAt);
        Assert.True(kayit.IsExtended);
    }

    [Fact]
    public async Task Gecikmis_kayit_uzatilamamali()
    {
        Reddedildi("Gecikmiş kaydın süresi uzatılamaz.", await _service.ExtendAsync("LIB-2026-101"));
    }

    [Fact]
    public async Task Iade_edilmis_kayit_uzatilamamali()
    {
        Uye2();

        Reddedildi("İade edilmiş kaydın süresi uzatılamaz.", await _service.ExtendAsync("LIB-2026-103"));
    }

    [Fact]
    public async Task Baskasinin_kaydi_uzatilamamali_ve_degismemeli()
    {
        var once = (await _db.KayitAsync("LIB-2026-102")).Dates;

        Uye2();
        Reddedildi("Kayıt bulunamadı.", await _service.ExtendAsync("LIB-2026-102"));

        Assert.Equal(once, (await _db.KayitAsync("LIB-2026-102")).Dates);
    }

    [Fact]
    public async Task Kaydi_sahibi_ve_gorevli_gorebilmeli_baska_uye_gorememeli()
    {
        var sahibi = await _service.GetLoanAsync("LIB-2026-102");
        Assert.Equal(LoanAccessStatus.Found, sahibi.Status);
        Assert.Equal("Rüzgârın Getirdiği Mektuplar", sahibi.Loan?.BookTitle);
        Assert.Equal("Deniz Yılmaz", sahibi.Loan?.MemberName);

        Uye2();
        Assert.Equal(new LoanAccess(LoanAccessStatus.Forbidden), await _service.GetLoanAsync("LIB-2026-102"));

        _user.CikisYap();
        Assert.Equal(new LoanAccess(LoanAccessStatus.Forbidden), await _service.GetLoanAsync("LIB-2026-102"));

        Gorevli();
        Assert.Equal(LoanAccessStatus.Found, (await _service.GetLoanAsync("LIB-2026-102")).Status);
        Assert.Equal(new LoanAccess(LoanAccessStatus.NotFound), await _service.GetLoanAsync("LIB-2026-999"));
    }

    [Fact]
    public async Task Uye_sadece_kendi_kayitlarini_gormeli()
    {
        Assert.Equal(new[] { "LIB-2026-101", "LIB-2026-102" }, (await _service.GetMyLoansAsync()).Select(l => l.Code));

        _user.CikisYap();
        Assert.Empty(await _service.GetMyLoansAsync());
    }

    [Fact]
    public async Task Acik_kayit_kontrolu_sadece_kullanicinin_iade_edilmemis_kaydina_bakmali()
    {
        Assert.True(await _service.HasOpenLoanAsync("B009"));
        Assert.False(await _service.HasOpenLoanAsync("B016"));

        Uye2();
        Assert.True(await _service.HasOpenLoanAsync("B016"));
        Assert.False(await _service.HasOpenLoanAsync("B014"));
    }

    [Fact]
    public async Task Gorevli_iade_alinca_kopya_bir_kez_artmali()
    {
        var once = await _db.KopyaAsync("B003");
        Gorevli();

        Assert.True((await _service.ReturnAsync("LIB-2026-101")).Success);
        Reddedildi("Bu kayıt zaten iade edilmiş; kopya sayısı değişmedi.", await _service.ReturnAsync("LIB-2026-101"));

        var kayit = await _db.KayitAsync("LIB-2026-101");
        Assert.Equal(Today, kayit.ReturnedAt);
        Assert.Equal(_db.Gorevli.Id, kayit.ReturnedByStaffId);
        Assert.Equal(once + 1, await _db.KopyaAsync("B003"));
    }

    [Fact]
    public async Task Uye_iade_alamamali()
    {
        Reddedildi("Bu işlem için görevli yetkisi gerekir.", await _service.ReturnAsync("LIB-2026-101"));

        Assert.Null((await _db.KayitAsync("LIB-2026-101")).ReturnedAt);
    }

    [Fact]
    public async Task Gecikenler_listesinde_sadece_gecikmis_kayit_olmali()
    {
        Gorevli();

        Assert.Equal("LIB-2026-101", Assert.Single(await _service.GetOverdueLoansAsync()).Code);
    }

    [Theory]
    [InlineData(null, null, new[] { 101, 102, 103, 104 })]
    [InlineData(LoanState.Active, null, new[] { 102, 104 })]
    [InlineData(LoanState.Overdue, null, new[] { 101 })]
    [InlineData(LoanState.Returned, null, new[] { 103 })]
    [InlineData(null, "lib-2026-104", new[] { 104 })]
    [InlineData(null, "VERİ YAPILARI", new[] { 101 })]
    [InlineData(null, "can aydın", new[] { 103, 104 })]
    [InlineData(LoanState.Active, "deniz", new[] { 102 })]
    public async Task Gorevli_butun_kayitlari_durum_ve_metinle_suzebilmeli(LoanState? durum, string? arama, int[] beklenen)
    {
        Gorevli();

        var kayitlar = await _service.GetAllLoansAsync(durum, arama);

        Assert.Equal(beklenen.Select(sira => $"LIB-2026-{sira}"), kayitlar.Select(l => l.Code).Order());
    }

    [Fact]
    public async Task Uyeye_gorevli_listeleri_bos_donmeli()
    {
        Assert.Empty(await _service.GetAllLoansAsync());
        Assert.Empty(await _service.GetOverdueLoansAsync());
    }

    [Fact]
    public async Task Kayit_uygulama_yeniden_baslayinca_da_gorunmeli()
    {
        await _service.BorrowAsync("B001", Form());

        // Yeni servis yeni context açar; bellekte önceki işlemden kalan bir şey yok.
        var kayit = (await YeniServis().GetMyLoansAsync()).Single(l => l.Code == "LIB-2026-105");

        Assert.Equal("B001", kayit.BookId);
        Assert.Equal(Today.AddDays(14), kayit.DueAt);
    }
}
