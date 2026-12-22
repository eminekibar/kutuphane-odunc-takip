# Veritabanı

Uygulama SQLite kullanıyor. Veritabanı tek bir dosya (`KutuphaneOdunc/kutuphane.db`). Uygulama açılırken eksik migration'ları kendisi uyguluyor; ayrı bir kurulum adımı yok. Şema `KutuphaneOdunc/Data/ApplicationDbContext.cs`'te tanımlı, migration'lar `KutuphaneOdunc/Data/Migrations/` altında.

## Tablolar ve ilişkiler

```mermaid
erDiagram
    Categories ||--o{ Books : "kategorisi"
    Books ||--o{ Loans : "ödünç kayıtları"
    AspNetUsers ||--o{ Loans : "üyenin kayıtları (MemberId)"
    AspNetUsers |o--o{ Loans : "iadeyi onaylayan görevli (ReturnedByStaffId)"
    AspNetUsers ||--o{ AspNetUserRoles : ""
    AspNetRoles ||--o{ AspNetUserRoles : ""

    Categories {
        int Id PK
        string Name UK "en fazla 50"
    }
    Books {
        string Id PK "B001 biçimi"
        string Title "zorunlu, en fazla 150"
        string Author "zorunlu, en fazla 100"
        int CategoryId FK
        string Publisher
        int PublicationYear
        string CoverUrl "boş olabilir"
        int TotalCopies "0 veya fazla"
        int AvailableCopies "0 ile TotalCopies arası"
    }
    Loans {
        int Id PK
        string Code UK "LIB-2026-101"
        string BookId FK
        string MemberId FK
        datetime BorrowedAt
        datetime DueAt "BorrowedAt veya sonrası"
        bool IsExtended
        datetime ReturnedAt "iade edilmemişse boş"
        string ReturnedByStaffId FK "boş olabilir"
    }
    AspNetUsers {
        string Id PK
        string UserName UK
        string Email
        string FullName "zorunlu, 3-60"
        string PasswordHash
    }
    AspNetRoles {
        string Id PK
        string Name UK "Uye, Gorevli"
    }
    AspNetUserRoles {
        string UserId PK,FK
        string RoleId PK,FK
    }
```

`AspNet...` ile başlayan tablolar ASP.NET Core Identity'nin tabloları. Diyagramda sadece bizim kullandıklarımız var; Identity'nin giriş sağlayıcısı, talep (claim) ve token tabloları da veritabanında duruyor ama uygulama onları kullanmıyor.

## Kayıtlar kime ait?

Her ödünç kaydı `MemberId` ile bir kullanıcıya bağlı. Kayıt veritabanında kullanıcı olmadan var olamıyor (yabancı anahtar, boş olamaz). "Kullanıcı yalnızca kendi kayıtlarını görür" kuralı sorgularda `MemberId` ile filtrelenerek uygulanıyor.

İade onaylandığında onaylayan görevlinin kimliği `ReturnedByStaffId`'ye yazılıyor. İade edilmemiş kayıtta bu alan boş.

## Kısıtlar

| Ad | Tablo | Kural | Neden |
|---|---|---|---|
| `IX_Categories_Name` | Categories | Kategori adı tekil | Aynı kategori iki kez eklenmesin. |
| `IX_Loans_Code` | Loans | Ödünç kodu tekil | Kullanıcıya gösterilen kod bir kaydı tek başına belirlemeli. |
| `IX_Loans_OpenLoanPerMember` | Loans | `(BookId, MemberId)` tekil, **sadece `ReturnedAt IS NULL` olan satırlarda** | Bir üyenin aynı kitap için en fazla bir açık kaydı olabilir. İade edilen kayıtlar indekse girmiyor; aynı kitap sonra tekrar ödünç alınabiliyor. Farklı üyeler aynı kitabı aynı anda alabiliyor. |
| `CK_Books_TotalCopies` | Books | `TotalCopies >= 0` | |
| `CK_Books_AvailableCopies` | Books | `AvailableCopies >= 0 AND AvailableCopies <= TotalCopies` | Uygulamada bir hata olsa bile kopya sayısı negatife düşemez ya da toplamı geçemez. |
| `CK_Loans_DueAfterBorrow` | Loans | `DueAt >= BorrowedAt` | |
| Yabancı anahtarlar | Books, Loans | `ON DELETE RESTRICT` | Kaydı olan bir kitap, kitabı olan bir kategori ya da kaydı olan bir kullanıcı silinemez. Geçmiş kayıtlar kaybolmasın. |

## `AvailableCopies` neden saklanıyor?

Kullanılabilir kopya sayısı her seferinde `TotalCopies - (iade edilmemiş kayıt sayısı)` diye hesaplanabilirdi. Bunun yerine kitabın satırında saklanıyor. Her zaman doğru olması gereken kural:

```
AvailableCopies = TotalCopies - (o kitabın ReturnedAt'i boş olan kayıt sayısı)
```

Saklanmasının sebebi son kopya sorunu. İki üye son kopyayı aynı anda almaya çalıştığında ikisi de "1 kopya var" görüp kayıt açarsa kitap eksiye düşer. Sayı satırda durduğu için ödünç alma tek bir koşullu güncellemeyle yapılabiliyor:

```sql
UPDATE Books SET AvailableCopies = AvailableCopies - 1
WHERE Id = @id AND AvailableCopies > 0
```

Veritabanı bu komutu tek seferde çalıştırıyor. İki istek aynı anda gelirse biri satırı 1'den 0'a indiriyor, diğerinin `WHERE` koşulu artık tutmuyor ve 0 satır güncelleniyor. Uygulama bundan kopyanın kalmadığını anlıyor (#82).

Ödünç almada sayı 1 azalıyor, iadede 1 artıyor, görevli toplam kopyayı değiştirdiğinde fark kadar değişiyor. Bu üç işlem dışında hiçbir yer `AvailableCopies`'i değiştirmiyor.

## Tarihler

`BorrowedAt`, `DueAt` ve `ReturnedAt` gün olarak kullanılıyor (saat 00:00). SQLite'ta metin olarak saklanıyor (`2026-12-22 00:00:00`). Kayıt durumu (Aktif, Gecikmiş, İade edildi) saklanmıyor; her gösterimde `LoanRules.GetState` ile bugünün tarihine göre hesaplanıyor. Böylece gün değişince ayrıca bir güncelleme yapmak gerekmiyor.

## Migration komutları

Araç repoda yerel araç olarak tanımlı (`.config/dotnet-tools.json`):

```powershell
dotnet tool restore
```

Model değiştiğinde yeni migration:

```powershell
dotnet ef migrations add <Ad> -p KutuphaneOdunc -o Data/Migrations
```

Veritabanını elle güncellemek (uygulama açılırken zaten yapılıyor):

```powershell
dotnet ef database update -p KutuphaneOdunc
```

Veritabanını sıfırlamak için `KutuphaneOdunc/kutuphane.db` dosyasını silmek yeterli; uygulama bir sonraki açılışta yeniden oluşturuyor.
