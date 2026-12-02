using Microsoft.AspNetCore.Identity;
using Duo.Domain.Entities;

namespace Duo.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public bool BillReminderEnabled { get; set; }
    public DateOnly? LastReminderAttempt { get; set; }

    public Guid DomainUserId { get; set; }

    public User DomainUser { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;
}
