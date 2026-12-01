using System.ComponentModel.DataAnnotations;

namespace Duo.Api.Contracts.Auth;

public class EmailActionRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";
}

public class AccountTokenRequest : EmailActionRequest
{
    [Required, StringLength(4096)]
    public string Token { get; set; } = "";
}

public class VerifyEmailRequest : AccountTokenRequest
{
    [Required, StringLength(128)]
    public string Password { get; set; } = "";
}

public class ResetAccountPasswordRequest : AccountTokenRequest
{
    [Required, StringLength(128, MinimumLength = 12)]
    public string NewPassword { get; set; } = "";
}

public class ChangeAccountPasswordRequest
{
    [Required, StringLength(128)]
    public string CurrentPassword { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 12)]
    public string NewPassword { get; set; } = "";
}

public class UpdateAccountProfileRequest
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = "";
}
