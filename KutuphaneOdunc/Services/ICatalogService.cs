using KutuphaneOdunc.Models;

namespace KutuphaneOdunc.Services;

public interface ICatalogService
{
    // Kategori adıyla, başlığa göre sıralı.
    Task<IReadOnlyList<BookView>> GetBooksAsync();

    Task<BookView?> GetBookAsync(string id);

    Task<IReadOnlyList<Category>> GetCategoriesAsync();
}
