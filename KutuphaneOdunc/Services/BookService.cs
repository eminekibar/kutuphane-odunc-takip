using System.Text.Json;
using KutuphaneOdunc.Models;
using Microsoft.Extensions.FileProviders;

namespace KutuphaneOdunc.Services;

// Kitapları Data/Seed/books.json dosyasından okur. Uygulama artık sunucuda çalıştığı için
// dosya HTTP isteğiyle değil, doğrudan diskten okunuyor.
public class BookService : IBookService
{
    public const string BooksPath = "Data/Seed/books.json";

    // JSON'daki alan adları küçük harfle başlıyor (camelCase); Web varsayılanları bunu eşleştirir.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IFileProvider _files;

    public BookService(IFileProvider files)
    {
        _files = files;
    }

    public async Task<List<Book>> GetBooksAsync()
    {
        var file = _files.GetFileInfo(BooksPath);
        if (!file.Exists)
            throw new FileNotFoundException("Kitap verisi bulunamadı.", BooksPath);

        await using var stream = file.CreateReadStream();
        var rows = await JsonSerializer.DeserializeAsync<List<BookJson>>(stream, JsonOptions) ?? new List<BookJson>();

        // JSON'da kategori sadece ad olarak duruyor. Aynı adlı kitaplar aynı Category nesnesini paylaşıyor;
        // Id'ler dosyadaki ilk görülme sırasına göre veriliyor.
        var categories = new Dictionary<string, Category>();
        foreach (var name in rows.Select(r => r.Category).Distinct())
            categories[name] = new Category { Id = categories.Count + 1, Name = name };

        return rows.Select(r => new Book
        {
            Id = r.Id,
            Title = r.Title,
            Author = r.Author,
            CategoryId = categories[r.Category].Id,
            Category = categories[r.Category],
            Publisher = r.Publisher,
            PublicationYear = r.PublicationYear,
            CoverUrl = r.CoverUrl,
            TotalCopies = r.TotalCopies,
            AvailableCopies = r.AvailableCopies
        }).ToList();
    }

    // books.json'daki bir satır.
    private sealed record BookJson(
        string Id, string Title, string Author, string Category, string Publisher,
        int PublicationYear, string? CoverUrl, int TotalCopies, int AvailableCopies);
}
