using KutuphaneOdunc.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace KutuphaneOdunc.Data;

// Uygulamanın veritabanı. Identity'nin kullanıcı ve rol tablolarına ek olarak kategori, kitap ve ödünç tabloları.
// Tablolar ve ilişkiler docs/veritabani.md'de diyagramla anlatılıyor.
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Loan> Loans => Set<Loan>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity tabloları (AspNetUsers, AspNetRoles, ...) burada oluşur; ilk satırda kalmalı.
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.Property(u => u.FullName).HasMaxLength(60).IsRequired();
        });

        builder.Entity<Category>(category =>
        {
            category.Property(c => c.Name).HasMaxLength(50).IsRequired();
            category.HasIndex(c => c.Name).IsUnique();
        });

        builder.Entity<Book>(book =>
        {
            book.Property(b => b.Id).HasMaxLength(10);
            book.Property(b => b.Title).HasMaxLength(150).IsRequired();
            book.Property(b => b.Author).HasMaxLength(100).IsRequired();
            book.Property(b => b.Publisher).HasMaxLength(100);
            book.Property(b => b.CoverUrl).HasMaxLength(200);

            book.HasOne(b => b.Category)
                .WithMany(c => c.Books)
                .HasForeignKey(b => b.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Kopya sayıları veritabanı seviyesinde de korunuyor: uygulamada bir hata olsa bile
            // kullanılabilir kopya negatif ya da toplamdan büyük kaydedilemez.
            book.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Books_TotalCopies", "\"TotalCopies\" >= 0");
                table.HasCheckConstraint("CK_Books_AvailableCopies",
                    "\"AvailableCopies\" >= 0 AND \"AvailableCopies\" <= \"TotalCopies\"");
            });
        });

        builder.Entity<Loan>(loan =>
        {
            loan.Property(l => l.Code).HasMaxLength(20).IsRequired();
            loan.HasIndex(l => l.Code).IsUnique();

            // Bir üyenin aynı kitap için en fazla bir açık (iade edilmemiş) kaydı olabilir.
            // İade edilen kayıtlar indekse girmediği için aynı kitap sonra tekrar ödünç alınabilir.
            loan.HasIndex(l => new { l.BookId, l.MemberId })
                .IsUnique()
                .HasFilter("\"ReturnedAt\" IS NULL")
                .HasDatabaseName("IX_Loans_OpenLoanPerMember");

            loan.HasOne(l => l.Book)
                .WithMany(b => b.Loans)
                .HasForeignKey(l => l.BookId)
                .OnDelete(DeleteBehavior.Restrict);

            loan.HasOne(l => l.Member)
                .WithMany(u => u.Loans)
                .HasForeignKey(l => l.MemberId)
                .OnDelete(DeleteBehavior.Restrict);

            loan.HasOne(l => l.ReturnedByStaff)
                .WithMany()
                .HasForeignKey(l => l.ReturnedByStaffId)
                .OnDelete(DeleteBehavior.Restrict);

            loan.ToTable(table =>
                table.HasCheckConstraint("CK_Loans_DueAfterBorrow", "\"DueAt\" >= \"BorrowedAt\""));
        });
    }
}
