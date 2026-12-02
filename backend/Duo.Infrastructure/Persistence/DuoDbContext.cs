using Duo.Domain.Entities;
using Duo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Duo.Infrastructure.Persistence;

public class DuoDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public DuoDbContext(
        DbContextOptions<DuoDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> DomainUsers => Set<User>();

    public DbSet<Wallet> Wallets => Set<Wallet>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<Couple> Couples => Set<Couple>();

    public DbSet<CoupleMember> CoupleMembers => Set<CoupleMember>();

    public DbSet<CoupleInvitation> CoupleInvitations =>
        Set<CoupleInvitation>();

    public DbSet<Loan> Loans => Set<Loan>();

    public DbSet<LoanItem> LoanItems => Set<LoanItem>();

    public DbSet<LoanEvent> LoanEvents => Set<LoanEvent>();

    public DbSet<CreditCard> CreditCards => Set<CreditCard>();
    public DbSet<CardPurchase> CardPurchases => Set<CardPurchase>();
    public DbSet<CardInstallment> CardInstallments => Set<CardInstallment>();
    public DbSet<CardBillPayment> CardBillPayments => Set<CardBillPayment>();

    public DbSet<FinancialGoal> FinancialGoals => Set<FinancialGoal>();

    public DbSet<GoalContribution> GoalContributions => Set<GoalContribution>();

    public DbSet<ScheduledBill> ScheduledBills => Set<ScheduledBill>();

    public DbSet<CourtesyPass> CourtesyPasses => Set<CourtesyPass>();

    public DbSet<PaidMembership> PaidMemberships => Set<PaidMembership>();

    public DbSet<MonthlyBudget> MonthlyBudgets => Set<MonthlyBudget>();
    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();

    protected override void OnModelCreating(
        ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<CreditCard>(e =>
        {
            e.ToTable("CreditCards");
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.CreditLimit).HasPrecision(18, 2);
            e.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.UpdatedAt).IsConcurrencyToken();
        });
        builder.Entity<CardPurchase>(e =>
        {
            e.ToTable("CardPurchases");
            e.Property(x => x.Description).HasMaxLength(250).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.CardId, x.RequestId }).IsUnique();
            e.HasOne(x => x.Card).WithMany().HasForeignKey(x => x.CardId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CardInstallment>(e =>
        {
            e.ToTable("CardInstallments");
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.PurchaseId, x.Number }).IsUnique();
            e.HasIndex(x => x.BillMonth);
            e.HasOne(x => x.Purchase).WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CardBillPayment>(e =>
        {
            e.ToTable("CardBillPayments");
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.CardId, x.BillMonth }).IsUnique().HasFilter("\"IsCancelled\" = FALSE");
            e.HasIndex(x => x.TransactionId).IsUnique();
            e.HasIndex(x => new { x.CardId, x.RequestId }).IsUnique();
            e.HasOne(x => x.Card).WithMany().HasForeignKey(x => x.CardId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Transaction).WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<User>().ToTable("Users");
        builder.Entity<Wallet>().ToTable("Wallets");
        builder.Entity<Category>().ToTable("Categories");
        builder.Entity<Transaction>().ToTable("Transactions");
        builder.Entity<Couple>().ToTable("Couples");
        builder.Entity<CoupleMember>().ToTable("CoupleMembers");
        builder.Entity<CoupleInvitation>().ToTable("CoupleInvitations");
        builder.Entity<Loan>().ToTable("Loans");
        builder.Entity<LoanItem>().ToTable("LoanItems");
        builder.Entity<LoanEvent>().ToTable("LoanEvents");

        builder.Entity<FinancialGoal>(entity =>
        {
            entity.ToTable("FinancialGoals");
            entity.Property(x => x.Title).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Target).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.OwnerUserId, x.RequestId }).IsUnique();
            entity.HasIndex(x => x.PartnerUserId);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.PartnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Couple>().WithMany().HasForeignKey(x => x.CoupleId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.UpdatedAt).IsConcurrencyToken();
        });

        builder.Entity<GoalContribution>(entity =>
        {
            entity.ToTable("GoalContributions");
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.HasIndex(x => new { x.GoalId, x.UserId, x.RequestId }).IsUnique();
            entity.HasOne<FinancialGoal>().WithMany().HasForeignKey(x => x.GoalId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ScheduledBill>(entity =>
        {
            entity.ToTable("ScheduledBills");
            entity.Property(x => x.Description).IsRequired().HasMaxLength(250);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(x => new { x.UserId, x.SeriesId, x.Occurrence }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.DueDate });
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MonthlyBudget>(entity =>
        {
            entity.ToTable("MonthlyBudgets");
            entity.Property(x => x.Month).HasMaxLength(7).IsRequired();
            entity.Property(x => x.Limit).HasPrecision(18,2);
            entity.Property(x => x.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(x => new { x.UserId, x.Month, x.CategoryId }).IsUnique();
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupportRequest>(entity =>
        {
            entity.ToTable("SupportRequests");
            entity.Property(x => x.Kind).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Message).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Reply).HasMaxLength(2000);
            entity.Property(x => x.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(x => new { x.UserId,x.RequestId }).IsUnique();
            entity.HasIndex(x => new { x.Status,x.CreatedAt });
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PaidMembership>(entity =>
        {
            entity.ToTable("PaidMemberships");
            entity.Property(x => x.Plan).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.PriceId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.CheckoutSessionId).HasMaxLength(128);
            entity.Property(x => x.StripeSubscriptionId).HasMaxLength(128);
            entity.Property(x => x.StripeCustomerId).HasMaxLength(128);
            entity.Property(x => x.InviteHash).HasMaxLength(64);
            entity.Property(x => x.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(x => x.OwnerUserId).IsUnique().HasFilter("\"Open\" = TRUE");
            entity.HasIndex(x => x.PartnerUserId).IsUnique().HasFilter("\"Open\" = TRUE AND \"PartnerUserId\" IS NOT NULL");
            entity.HasIndex(x => x.CheckoutSessionId).IsUnique();
            entity.HasIndex(x => x.StripeSubscriptionId).IsUnique();
            entity.HasIndex(x => x.InviteHash).IsUnique();
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.PartnerUserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<CourtesyPass>(entity =>
        {
            entity.ToTable("CourtesyPasses");
            entity.Property(x => x.Reason).IsRequired().HasMaxLength(250);
            entity.Property(x => x.RevocationReason).HasMaxLength(250);
            entity.Property(x => x.UpdatedAt).IsConcurrencyToken();
            entity.HasIndex(x => x.UserId).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.GrantedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<User>().WithMany().HasForeignKey(x => x.RevokedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.HasIndex(x => x.DomainUserId)
                .IsUnique();

            entity.HasOne(x => x.DomainUser)
                .WithOne()
                .HasForeignKey<ApplicationUser>(
                    x => x.DomainUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<User>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(x => x.ProfileImageUrl)
                .HasMaxLength(500);
        });

        builder.Entity<Wallet>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(x => x.InitialBalance)
                .HasPrecision(18, 2);

            entity.Property(x => x.Currency)
                .HasMaxLength(3);

            entity.Property(x => x.Color)
                .HasMaxLength(20);

            entity.HasOne(x => x.User)
                .WithMany(x => x.Wallets)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.UserId);
        });

        builder.Entity<Category>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(x => x.Icon)
                .HasMaxLength(100);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Transaction>(entity =>
        {
            entity.Property(x => x.Amount)
                .HasPrecision(18, 2);

            entity.Property(x => x.Description)
                .IsRequired()
                .HasMaxLength(250);

            entity.Property(x => x.Notes)
                .HasMaxLength(1000);

            entity.HasOne<ScheduledBill>().WithMany().HasForeignKey(x => x.ScheduledBillId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.ScheduledBillId).IsUnique()
                .HasFilter("\"ScheduledBillId\" IS NOT NULL AND \"IsConfirmed\" = TRUE");

            entity.HasOne(x => x.Wallet)
                .WithMany(x => x.Transactions)
                .HasForeignKey(x => x.WalletId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.Category)
                .WithMany()
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Couple>()
                .WithMany()
                .HasForeignKey(x => x.CoupleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Loan>()
                .WithMany()
                .HasForeignKey(x => x.LoanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.UserId,
                x.TransactionDate
            });
        });

        builder.Entity<Couple>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<CoupleMember>(entity =>
        {
            entity.HasOne(x => x.Couple)
                .WithMany(x => x.Members)
                .HasForeignKey(x => x.CoupleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new
            {
                x.CoupleId,
                x.UserId
            }).IsUnique();

            entity.HasIndex(x => x.UserId)
                .IsUnique()
                .HasFilter("\"IsActive\" = TRUE");
        });

        builder.Entity<CoupleInvitation>(entity =>
        {
            entity.Property(x => x.Token)
                .IsRequired()
                .HasMaxLength(128);

            entity.HasIndex(x => x.Token)
                .IsUnique();

            entity.Property(x => x.InvitedEmail)
                .HasMaxLength(256);

            entity.HasOne(x => x.Couple)
                .WithMany()
                .HasForeignKey(x => x.CoupleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.InvitedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.AcceptedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Loan>(entity =>
        {
            entity.Property(x => x.Description)
                .IsRequired()
                .HasMaxLength(250);

            entity.Property(x => x.Notes)
                .HasMaxLength(1000);

            entity.HasOne(x => x.Couple)
                .WithMany(x => x.Loans)
                .HasForeignKey(x => x.CoupleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.LenderUser)
                .WithMany()
                .HasForeignKey(x => x.LenderUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.BorrowerUser)
                .WithMany()
                .HasForeignKey(x => x.BorrowerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(x => x.Items)
                .WithOne(x => x.Loan)
                .HasForeignKey(x => x.LoanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Navigation(x => x.Items)
                .HasField("_items")
                .UsePropertyAccessMode(
                    PropertyAccessMode.Field);

            entity.Ignore(x => x.OriginalAmount);
            entity.Ignore(x => x.RepaidAmount);
            entity.Ignore(x => x.ForgivenAmount);
            entity.Ignore(x => x.OutstandingAmount);

            entity.Property(x => x.UpdatedAt)
                .IsConcurrencyToken();
        });

        builder.Entity<LoanItem>(entity =>
        {
            entity.Property(x => x.Amount)
                .HasPrecision(18, 2);

            entity.Property(x => x.Description)
                .IsRequired()
                .HasMaxLength(250);

            entity.HasMany(x => x.Events)
                .WithOne(x => x.LoanItem)
                .HasForeignKey(x => x.LoanItemId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Navigation(x => x.Events)
                .HasField("_events")
                .UsePropertyAccessMode(
                    PropertyAccessMode.Field);

            entity.Ignore(x => x.RepaidAmount);
            entity.Ignore(x => x.ForgivenAmount);
            entity.Ignore(x => x.OutstandingAmount);
            entity.Ignore(x => x.IsSettled);
        });

        builder.Entity<LoanEvent>(entity =>
        {
            entity.Property(x => x.Amount)
                .HasPrecision(18, 2);

            entity.Property(x => x.Description)
                .HasMaxLength(500);

            entity.HasOne(x => x.Loan)
                .WithMany()
                .HasForeignKey(x => x.LoanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
