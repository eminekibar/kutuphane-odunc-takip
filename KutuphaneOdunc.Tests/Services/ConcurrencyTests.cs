using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;
using KutuphaneOdunc.Tests.Fakes;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Tests.Services;

// Aynı anda gelen istekler. Her istek ayrı bir LoanService ve ayrı bir veritabanı bağlantısıyla çalışır.
public class ConcurrencyTests : IAsyncLifetime
{
    private readonly FixedTimeProvider _time = new(new DateTime(2026, 12, 25));
    private TestDb _db = null!;

    public async Task InitializeAsync() => _db = await TestDb.DosyadaOlusturAsync(_time);

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private LoanService Servis(ApplicationUser user, string rol)
    {
        var oturum = new FakeCurrentUser();
        oturum.GirisYap(user, rol);
        return new LoanService(_db.Factory, oturum, _time);
    }

    private Task<OperationResult> OduncAl(ApplicationUser uye, string kitapId) =>
        Servis(uye, Roles.Member).BorrowAsync(kitapId, new BorrowFormModel { FullName = uye.FullName, Email = uye.Email!, AcceptTerms = true });

    private Task<OperationResult> IadeAl(string kod) => Servis(_db.Gorevli, Roles.Staff).ReturnAsync(kod);

    // Bütün işlemler hazır olunca kapı açılır ve hepsi birlikte başlar.
    private static async Task<OperationResult[]> AyniAnda(params Func<Task<OperationResult>>[] islemler)
    {
        var kapi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var isler = islemler.Select(islem => Task.Run(async () =>
        {
            await kapi.Task;
            return await islem();
        })).ToArray();

        kapi.SetResult();
        return await Task.WhenAll(isler);
    }

    private async Task<int> AcikKayitAsync(string kitapId)
    {
        await using var db = await _db.Factory.CreateDbContextAsync();
        return await db.Loans.CountAsync(l => l.BookId == kitapId && l.ReturnedAt == null);
    }

    [Fact]
    public async Task Son_kopyayi_ayni_anda_isteyen_iki_uyeden_sadece_biri_alabilmeli()
    {
        // Yarışın sonucu zamanlamaya bağlı olduğu için 20 kez deneniyor; her turun sonunda kitap iade ediliyor.
        for (var tur = 1; tur <= 20; tur++)
        {
            var sonuclar = await AyniAnda(() => OduncAl(_db.Uye1, "B005"), () => OduncAl(_db.Uye2, "B005"));

            var basarili = Assert.Single(sonuclar, s => s.Success);
            Assert.Contains("kopya", Assert.Single(sonuclar, s => !s.Success).Message);
            Assert.Equal(1, await AcikKayitAsync("B005"));
            Assert.Equal(0, await _db.KopyaAsync("B005"));

            Assert.True((await IadeAl(basarili.Loan!.Code)).Success);
            Assert.Equal(1, await _db.KopyaAsync("B005"));
        }
    }

    [Fact]
    public async Task Ayni_uye_iki_sekmeden_ayni_kitabi_bir_kez_alabilmeli()
    {
        var once = await _db.KopyaAsync("B001");

        var sonuclar = await AyniAnda(() => OduncAl(_db.Uye1, "B001"), () => OduncAl(_db.Uye1, "B001"));

        Assert.Single(sonuclar, s => s.Success);
        Assert.Equal(
            "Bu kitap için iade edilmemiş bir ödünç kaydınız var.",
            Assert.Single(sonuclar, s => !s.Success).Message);
        Assert.Equal(1, await AcikKayitAsync("B001"));
        Assert.Equal(once - 1, await _db.KopyaAsync("B001"));
    }

    [Fact]
    public async Task Ayni_kaydin_iki_iadesinde_kopya_bir_kez_artmali()
    {
        var once = await _db.KopyaAsync("B003");

        var sonuclar = await AyniAnda(() => IadeAl("LIB-2026-101"), () => IadeAl("LIB-2026-101"));

        Assert.Single(sonuclar, s => s.Success);
        Assert.Equal(
            "Bu kayıt zaten iade edilmiş; kopya sayısı değişmedi.",
            Assert.Single(sonuclar, s => !s.Success).Message);
        Assert.Equal(once + 1, await _db.KopyaAsync("B003"));
    }

    [Fact]
    public async Task Ayni_anda_alinan_on_kitabin_kodlari_farkli_olmali()
    {
        string[] kitaplar = ["B001", "B002", "B004", "B005", "B006", "B007", "B008", "B010", "B011", "B012"];

        var sonuclar = await AyniAnda(kitaplar
            .Select((id, i) => (Func<Task<OperationResult>>)(() => OduncAl(i % 2 == 0 ? _db.Uye1 : _db.Uye2, id)))
            .ToArray());

        Assert.All(sonuclar, s => Assert.True(s.Success, s.Message));
        Assert.Equal(10, sonuclar.Select(s => s.Loan!.Code).Distinct().Count());
    }
}
