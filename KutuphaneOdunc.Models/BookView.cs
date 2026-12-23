namespace KutuphaneOdunc.Models;

// Sayfalarda gösterilen kitap bilgisi. Kategori adıyla birlikte gelir; veritabanı nesnesi arayüze çıkmaz.
public record BookView(
    string Id, string Title, string Author, int CategoryId, string CategoryName, string Publisher,
    int PublicationYear, string? CoverUrl, int TotalCopies, int AvailableCopies);
