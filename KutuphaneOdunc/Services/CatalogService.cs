using System.Globalization;
using System.Linq.Expressions;
using KutuphaneOdunc.Data;
using KutuphaneOdunc.Models;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Services;

public class CatalogService : ICatalogService
{
    // SQLite Türk alfabesi sırasını bilmiyor (Ç, İ, Ş sona gidiyor); sıralama bellekte yapılıyor.
    private static readonly StringComparer TurkishOrder = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true);

    private static readonly Expression<Func<Book, BookView>> ToView = b => new BookView(
        b.Id, b.Title, b.Author, b.CategoryId, b.Category.Name, b.Publisher,
        b.PublicationYear, b.CoverUrl, b.TotalCopies, b.AvailableCopies);

    private readonly IDbContextFactory<ApplicationDbContext> _factory;

    public CatalogService(IDbContextFactory<ApplicationDbContext> factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<BookView>> GetBooksAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var books = await db.Books.Select(ToView).ToListAsync();
        return books.OrderBy(b => b.Title, TurkishOrder).ToList();
    }

    public async Task<BookView?> GetBookAsync(string id)
    {
        await using var db = await _factory.CreateDbContextAsync();
        return await db.Books.Where(b => b.Id == id).Select(ToView).SingleOrDefaultAsync();
    }

    public async Task<IReadOnlyList<Category>> GetCategoriesAsync()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var categories = await db.Categories.AsNoTracking().ToListAsync();
        return categories.OrderBy(c => c.Name, TurkishOrder).ToList();
    }
}
