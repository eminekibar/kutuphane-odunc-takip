using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Services;

// Görevlinin katalog işlemleri. Her metot rolü içeride yeniden kontrol eder.
public interface ICatalogAdminService
{
    Task<OperationResult> CreateBookAsync(BookEditModel model);
    Task<OperationResult> UpdateBookAsync(string id, BookEditModel model);
}
