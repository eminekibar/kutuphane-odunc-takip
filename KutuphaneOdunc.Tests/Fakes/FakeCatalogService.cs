using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;

namespace KutuphaneOdunc.Tests.Fakes;

// Veritabanı yerine verilen kitapları döndürür.
public class FakeCatalogService(params BookView[] books) : ICatalogService
{
    public Task<IReadOnlyList<BookView>> GetBooksAsync() => Task.FromResult<IReadOnlyList<BookView>>(books);

    public Task<BookView?> GetBookAsync(string id) => Task.FromResult(books.SingleOrDefault(b => b.Id == id));

    public Task<IReadOnlyList<Category>> GetCategoriesAsync() => Task.FromResult<IReadOnlyList<Category>>(
        books.Select(b => new Category { Id = b.CategoryId, Name = b.CategoryName }).DistinctBy(c => c.Id).ToList());
}
