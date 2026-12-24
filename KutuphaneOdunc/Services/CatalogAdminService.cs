using System.ComponentModel.DataAnnotations;
using KutuphaneOdunc.Data;
using KutuphaneOdunc.Models;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Services;

public class CatalogAdminService : ICatalogAdminService
{
    private readonly IDbContextFactory<ApplicationDbContext> _factory;
    private readonly ICurrentUser _currentUser;

    public CatalogAdminService(IDbContextFactory<ApplicationDbContext> factory, ICurrentUser currentUser)
    {
        _factory = factory;
        _currentUser = currentUser;
    }

    public async Task<OperationResult> CreateBookAsync(BookEditModel model)
    {
        if (await CheckAsync(model) is { } error)
            return error;

        await using var db = await _factory.CreateDbContextAsync();
        // SQLite'ta transaction yazma kilidini baştan alır; aynı anda eklenen iki kitap aynı Id'yi üretemez.
        await using var transaction = await db.Database.BeginTransactionAsync();

        if (!await db.Categories.AnyAsync(c => c.Id == model.CategoryId))
            return CategoryNotFound();

        var book = new Book
        {
            Id = await NextIdAsync(db),
            Title = model.Title.Trim(),
            Author = model.Author.Trim(),
            CategoryId = model.CategoryId,
            Publisher = model.Publisher.Trim(),
            PublicationYear = model.PublicationYear,
            CoverUrl = CoverOrNull(model),
            TotalCopies = model.TotalCopies,
            AvailableCopies = model.TotalCopies
        };
        db.Books.Add(book);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return OperationResult.Ok($"Kitap eklendi: {book.Title} ({book.Id})");
    }

    public async Task<OperationResult> UpdateBookAsync(string id, BookEditModel model)
    {
        if (await CheckAsync(model) is { } error)
            return error;

        await using var db = await _factory.CreateDbContextAsync();
        // Açık kayıtları saymak ve kitabı güncellemek aynı transaction'da: arada bir üye bu kitabı
        // ödünç alamaz, bu yüzden sayı güncelleme anında da doğrudur.
        await using var transaction = await db.Database.BeginTransactionAsync();

        var book = await db.Books.SingleOrDefaultAsync(b => b.Id == id);
        if (book is null)
            return OperationResult.Fail("Kitap bulunamadı.");

        if (!await db.Categories.AnyAsync(c => c.Id == model.CategoryId))
            return CategoryNotFound();

        var open = await db.Loans.CountAsync(l => l.BookId == id && l.ReturnedAt == null);
        if (model.TotalCopies < open)
            return OperationResult.Fail($"Toplam kopya, iade edilmemiş ödünç sayısının ({open}) altına düşürülemez.");

        book.Title = model.Title.Trim();
        book.Author = model.Author.Trim();
        book.CategoryId = model.CategoryId;
        book.Publisher = model.Publisher.Trim();
        book.PublicationYear = model.PublicationYear;
        book.CoverUrl = CoverOrNull(model);
        book.TotalCopies = model.TotalCopies;
        book.AvailableCopies = model.TotalCopies - open;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return OperationResult.Ok($"Kitap güncellendi: {book.Title}");
    }

    // Yetki ve form kontrolü. Sorun yoksa null döner.
    private async Task<OperationResult?> CheckAsync(BookEditModel model)
    {
        if (!await _currentUser.IsInRoleAsync(Roles.Staff))
            return OperationResult.Fail("Bu işlem için görevli yetkisi gerekir.");

        return Validator.TryValidateObject(model, new ValidationContext(model), null, validateAllProperties: true)
            ? null
            : OperationResult.Fail("Form bilgileri geçersiz.");
    }

    private static OperationResult CategoryNotFound() => OperationResult.Fail("Kategori bulunamadı.");

    private static string? CoverOrNull(BookEditModel model) =>
        string.IsNullOrWhiteSpace(model.CoverUrl) ? null : model.CoverUrl.Trim();

    // "B" ve en az 3 haneli sıra: en büyük sıranın bir fazlası.
    private static async Task<string> NextIdAsync(ApplicationDbContext db)
    {
        var ids = await db.Books.Select(b => b.Id).ToListAsync();
        var max = ids
            .Select(id => int.TryParse(id.AsSpan(1), out var number) ? number : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"B{max + 1:000}";
    }
}
