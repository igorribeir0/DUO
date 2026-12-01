using System.ComponentModel.DataAnnotations;

namespace Duo.Api.Contracts.Couples;

public class CreateCoupleInvitationRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;
}

public class AcceptCoupleInvitationRequest
{
    [Required]
    [StringLength(64, MinimumLength = 64)]
    public string Token { get; set; } = string.Empty;
}

public class UpdateCouplePrivacyRequest
{
    public Guid CoupleId { get; set; }
    public bool ShareBalance { get; set; }

    public bool ShareIncome { get; set; }

    public bool ShareExpenses { get; set; }
}
