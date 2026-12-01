using System.ComponentModel.DataAnnotations;

namespace Duo.Api.Contracts.Loans;

public class CreateLoanRequest
{
    [Required]
    [StringLength(250)]
    public string Description { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Notes { get; set; }

    public DateOnly? DueDate { get; set; }

    public Guid? SourceWalletId { get; set; }
    public Guid? ExpectedCoupleId { get; set; }
    public Guid? RequestId { get; set; }

    [Required]
    [MinLength(1)]
    [MaxLength(50)]
    public List<CreateLoanItemRequest> Items { get; set; } = new();
}

public class CreateLoanItemRequest
{
    [Required]
    [StringLength(250)]
    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public class LoanEventRequest
{
    public Guid? WalletId { get; set; }
    public DateTime? ExpectedUpdatedAt { get; set; }
    public decimal Amount { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }
}
