using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;

namespace KutuphaneOdunc.Tests.Fakes;

// Gelen istekleri kaydeder ve verilen sonucu döndürür. Id, yeni kitapta null.
public class FakeCatalogAdminService : ICatalogAdminService
{
    public List<(string? Id, BookEditModel Model)> Istekler { get; } = new();

    public OperationResult Sonuc { get; set; } = OperationResult.Ok("Kaydedildi.");

    public Task<OperationResult> CreateBookAsync(BookEditModel model) => Kaydet(null, model);

    public Task<OperationResult> UpdateBookAsync(string id, BookEditModel model) => Kaydet(id, model);

    private Task<OperationResult> Kaydet(string? id, BookEditModel model)
    {
        Istekler.Add((id, model));
        return Task.FromResult(Sonuc);
    }
}
