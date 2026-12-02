using System.Data;
using System.Text.Json;
using Duo.Domain.Entities;
using Duo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Duo.Api.Services.StripeBilling;

namespace Duo.Api.Services;

public sealed class BillingAccess(DuoDbContext db, StripeBilling stripe, IWebHostEnvironment env)
{
    // A test-mode payment must never unlock the actual production service.
    public bool AcceptPaid => stripe.Live || env.IsDevelopment();
    public IQueryable<PaidMembership> ForUser(Guid id) =>
        db.PaidMemberships.Where(x => x.Open && (x.OwnerUserId == id || x.PartnerUserId == id));
    public IQueryable<CourtesyPass> ActiveCourtesy(Guid id, DateTimeOffset now) =>
        db.CourtesyPasses.Where(x => x.UserId == id && x.RevokedAt == null && x.StartsAt <= now &&
            (x.EndsAt == null || x.EndsAt > now));

    public bool Paid(PaidMembership? row, DateTimeOffset now) => AcceptPaid && row != null &&
        row.LiveMode == stripe.Live && row.Open && row.Status == "active" &&
        row.PaidUntil > now && row.CheckedAt > now.AddMinutes(-5);

    public async Task<bool> CanUse(Guid id, CancellationToken ct)
    {
        if (!stripe.Required) return true;
        var now = DateTimeOffset.UtcNow;
        if (await ActiveCourtesy(id, now).AnyAsync(ct)) return true;
        var row = await ForUser(id).AsNoTracking().SingleOrDefaultAsync(ct);
        if (Paid(row, now)) return true;
        if (!AcceptPaid || !stripe.Ready || row == null || row.LiveMode != stripe.Live ||
            (row.CheckoutSessionId == null && row.StripeSubscriptionId == null) ||
            (row.CheckedAt != null && row.CheckedAt > now.AddMinutes(-1))) return false;
        try
        {
            await Reconcile(row.Id, null, null, ct);
        }
        catch (Exception ex) when (ProviderFailure(ex, ct) || Conflict(ex))
        {
            db.ChangeTracker.Clear();
            return false;
        }
        return Paid(await ForUser(id).AsNoTracking().SingleOrDefaultAsync(ct), DateTimeOffset.UtcNow);
    }

    public static bool Conflict(Exception ex) => ex is DbUpdateConcurrencyException ||
        (ex is PostgresException pg && pg.SqlState is "40001" or "23505" or "40P01") ||
        (ex is DbUpdateException { InnerException: PostgresException pe } && pe.SqlState is "40001" or "23505" or "40P01");

    public static bool ProviderFailure(Exception ex, CancellationToken ct) => ex is HttpRequestException ||
        ex is JsonException || ex is InvalidOperationException ||
        (ex is OperationCanceledException && !ct.IsCancellationRequested);

    private bool MatchesOrder(PaidMembership row, JsonElement value)
        => row.LiveMode == stripe.Live && stripe.ModeMatches(value) &&
           Str(Field(value,"metadata"),"duo_order") == row.Id.ToString("N");

    public async Task Reconcile(Guid orderId, string? checkoutHint, string? subscriptionHint, CancellationToken ct)
    {
        if (!stripe.Ready) throw new InvalidOperationException("Billing unavailable.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var row = await db.PaidMemberships.SingleOrDefaultAsync(x => x.Id == orderId,ct);
        if (row == null || !row.Open || row.LiveMode != stripe.Live) return;
        var checkout = row.CheckoutSessionId ?? checkoutHint;
        var subId = row.StripeSubscriptionId ?? subscriptionHint;
        if (checkout != null)
        {
            var session = await stripe.Checkout(checkout,ct);
            if (!MatchesOrder(row,session) || Str(session,"id") != checkout ||
                Str(session,"client_reference_id") != row.Id.ToString("N") ||
                Str(session,"mode") != "subscription" || Str(session,"currency") != "brl" ||
                Num(session,"amount_total") != row.MonthlyCents)
                throw new InvalidOperationException("Invalid checkout identity.");
            row.CheckoutSessionId = checkout;
            var remoteSub = Str(session,"subscription");
            if (remoteSub != null)
            {
                if (subId != null && subId != remoteSub) throw new InvalidOperationException("Subscription mismatch.");
                subId = remoteSub;
            }
            if (Str(session,"status") == "expired" && subId == null)
            {
                row.Open = false; row.Status = "expired"; row.PaidUntil = null;
            }
        }
        if (subId != null)
        {
            var sub = await stripe.Subscription(subId,ct);
            if (!MatchesOrder(row,sub) || Str(sub,"id") != subId || Str(sub,"currency") != "brl")
                throw new InvalidOperationException("Invalid subscription identity.");
            var customer = Str(sub,"customer");
            if (!SafeId(customer,"cus_") || (row.StripeCustomerId != null && row.StripeCustomerId != customer))
                throw new InvalidOperationException("Customer mismatch.");
            row.StripeSubscriptionId = subId; row.StripeCustomerId = customer;
            var status = Str(sub,"status");
            row.Status = status is "active" or "past_due" or "unpaid" or "canceled" or "incomplete" or "incomplete_expired" or "trialing" or "paused" ? status : "invalid";
            row.PaidUntil = null;
            if (status is "canceled" or "incomplete_expired") row.Open = false;
            var data = Field(Field(sub,"items"),"data");
            var invoice = Field(sub,"latest_invoice");
            var intent = Field(invoice,"payment_intent");
            var charge = Field(intent,"latest_charge");
            var end = Num(sub,"current_period_end");
            var start = Num(sub,"current_period_start");
            var lines = Field(Field(invoice,"lines"),"data");
            var paidLine = lines.ValueKind == JsonValueKind.Array && lines.EnumerateArray().Any(line =>
                Str(Field(line,"price"),"id") == row.PriceId && Num(line,"quantity") == 1 &&
                Num(Field(line,"period"),"start") <= start && Num(Field(line,"period"),"end") >= end &&
                Num(line,"amount") == row.MonthlyCents);
            var validItem = data.ValueKind == JsonValueKind.Array && data.GetArrayLength() == 1 &&
                Num(data[0],"quantity") == 1 && Str(Field(data[0],"price"),"id") == row.PriceId &&
                Num(Field(data[0],"price"),"unit_amount") == row.MonthlyCents;
            // Strict first-release rule: card paid in full; no trial, promotion, credit or prorated upgrade.
            if (status == "active" && validItem && paidLine && end > start && start > 0 &&
                end <= DateTimeOffset.UtcNow.AddDays(40).ToUnixTimeSeconds() &&
                Field(sub,"pause_collection").ValueKind == JsonValueKind.Null &&
                Str(invoice,"subscription") == subId && Str(invoice,"customer") == customer &&
                Str(invoice,"status") == "paid" && Str(invoice,"currency") == "brl" &&
                Num(invoice,"amount_paid") == row.MonthlyCents &&
                Str(intent,"status") == "succeeded" && Str(charge,"status") == "succeeded" &&
                True(charge,"paid") && False(charge,"disputed") && False(charge,"refunded") &&
                Num(charge,"amount_refunded") == 0 && Num(charge,"amount") == row.MonthlyCents)
                row.PaidUntil = DateTimeOffset.FromUnixTimeSeconds(end);
        }
        row.CheckedAt = DateTimeOffset.UtcNow;
        row.SetUpdated();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
