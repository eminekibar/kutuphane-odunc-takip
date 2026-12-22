using System.Text.Json;
using KutuphaneOdunc.Models;
using Microsoft.Extensions.FileProviders;

namespace KutuphaneOdunc.Services;

// Kitapları wwwroot/data/books.json dosyasından okur. Uygulama artık sunucuda çalıştığı için
// dosya HTTP isteğiyle değil, doğrudan diskten okunuyor.
public class BookService : IBookService
{
    public const string BooksPath = "data/books.json";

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
        var books = await JsonSerializer.DeserializeAsync<List<Book>>(stream, JsonOptions);
        return books ?? new List<Book>();
    }
}
