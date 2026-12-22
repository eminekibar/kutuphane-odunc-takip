using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace KutuphaneOdunc.Models;

public class Loan
{
    public int Id { get; set; }

    // Kullanıcıya gösterilen benzersiz kod: LIB-{yıl}-{sıra}, ör. LIB-2026-101.
    [Required]
    [StringLength(20)]
    public string Code { get; set; } = "";

    [Required]
    public string BookId { get; set; } = "";
    public Book Book { get; set; } = null!;

    // Kaydın sahibi olan üye.
    [Required]
    public string MemberId { get; set; } = "";
    public ApplicationUser Member { get; set; } = null!;

    public DateTime BorrowedAt { get; set; }
    public DateTime DueAt { get; set; }
    public bool IsExtended { get; set; }
    public DateTime? ReturnedAt { get; set; }

    // İadeyi onaylayan görevli. İade edilmemiş kayıtta boş.
    public string? ReturnedByStaffId { get; set; }
    public ApplicationUser? ReturnedByStaff { get; set; }

    [NotMapped]
    [JsonIgnore]
    public LoanDates Dates => new(BorrowedAt, DueAt, IsExtended, ReturnedAt);
}
