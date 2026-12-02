using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Duo.Api.Helpers;
using Duo.Api.Services;
using Duo.Domain.Entities;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using static Duo.Api.Services.StripeBilling;

namespace Duo.Api.Controllers;

[ApiController, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/membership")]
[EnableRateLimiting("membership")]
public sealed class MembershipController(DuoDbContext db, StripeBilling stripe, BillingAccess access) : ControllerBase
{
    public sealed record CheckoutRequest(string Plan, int ExpectedMonthlyCents);
    public sealed record SeatRequest(string Code);
    private bool CheckoutAvailable => stripe.Ready && access.AcceptPaid;
    private IActionResult Unavailable() => StatusCode(503, new { message = "Cobranca indisponivel. Nenhum novo pagamento deve ser realizado." });
    private IActionResult Changed() => Conflict(new { message = "Consulte seu plano novamente antes de repetir a operacao." });

    [HttpGet("plans"), AllowAnonymous]
    public IActionResult Plans()
    {
        var valid = MembershipRules.ValidPrices(stripe.Individual, stripe.Couple);
        return Ok(new { currency = "BRL", checkoutAvailable = CheckoutAvailable,
            individualMonthlyCents = valid ? (int?)stripe.Individual : null,
            coupleMonthlyCents = valid ? (int?)stripe.Couple : null,
            savingsCents = valid ? (int?)MembershipRules.SavingsCents(stripe.Individual, stripe.Couple) : null,
            individualSeats = 1, coupleSeats = 2 });
    }

    [HttpGet("me"), Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User, db);
        if (id == null) return Unauthorized();
        var now = DateTimeOffset.UtcNow;
        var row = await access.ForUser(id.Value).AsNoTracking().SingleOrDefaultAsync(ct);
        var syncFailed = false;
        if (CheckoutAvailable && row != null && row.LiveMode == stripe.Live && (row.CheckedAt == null || row.CheckedAt < now.AddMinutes(-1)) &&
            (row.CheckoutSessionId != null || row.StripeSubscriptionId != null))
        {
            try { await access.Reconcile(row.Id, null, null, ct); }
            catch (Exception ex) when (BillingAccess.ProviderFailure(ex,ct) || BillingAccess.Conflict(ex)) { syncFailed = true; db.ChangeTracker.Clear(); }
            row = await access.ForUser(id.Value).AsNoTracking().SingleOrDefaultAsync(ct);
        }
        var pass = await access.ActiveCourtesy(id.Value,now).AsNoTracking().Select(x => new { x.StartsAt, x.EndsAt }).SingleOrDefaultAsync(ct);
        var paid = access.Paid(row,DateTimeOffset.UtcNow);
        var kind = pass != null ? "courtesy" : paid ? "paid" : stripe.Required ? "required" : "pilot";
        return Ok(new { kind, courtesy = pass, checkoutAvailable = CheckoutAvailable, requiresSubscription = stripe.Required,
            canUse = !stripe.Required || paid || pass != null, syncFailed,
            subscription = row == null ? null : new { row.Plan, row.MonthlyCents, row.Status, row.PaidUntil,
                owner = row.OwnerUserId == id, partnerAssigned = row.PartnerUserId != null,
                canInvite = paid && row.OwnerUserId == id && row.Plan == "couple" && row.PartnerUserId == null,
                canManage = row.OwnerUserId == id && row.StripeCustomerId != null,
                canResume = row.OwnerUserId == id && row.StripeSubscriptionId == null && row.Status == "checkout_pending" } });
    }

    [HttpPost("checkout"), Authorize]
    [EnableRateLimiting("billing-action")]
    public async Task<IActionResult> Checkout(CheckoutRequest request, CancellationToken ct)
    {
        if (!CheckoutAvailable) return Unavailable();
        if (request.Plan is not ("individual" or "couple") || stripe.Price(request.Plan) != request.ExpectedMonthlyCents)
            return BadRequest(new { message = "Preco ou plano alterado. Atualize a pagina." });
        var id = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (id == null) return Unauthorized();
        var email = await db.Users.Where(x => x.DomainUserId == id && x.EmailConfirmed).Select(x => x.Email).SingleOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(email)) return Forbid();
        try
        {
            PaidMembership row;
            await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
            {
                if (await access.ActiveCourtesy(id.Value,DateTimeOffset.UtcNow).AnyAsync(ct))
                    return Conflict(new { message = "Voce ja possui passe de cortesia ativo." });
                var existing = await access.ForUser(id.Value).SingleOrDefaultAsync(ct);
                if (existing != null)
                {
                    if (existing.OwnerUserId != id || existing.LiveMode != stripe.Live ||
                        existing.StripeSubscriptionId != null || existing.Plan != request.Plan ||
                        existing.MonthlyCents != request.ExpectedMonthlyCents || existing.Status != "checkout_pending")
                        return Conflict(new { message = "Existe uma assinatura ou contratacao em andamento. Consulte seu plano." });
                    row = existing;
                }
                else
                {
                    row = new PaidMembership { OwnerUserId = id.Value, Plan = request.Plan,
                        PriceId = stripe.PriceId(request.Plan), MonthlyCents = request.ExpectedMonthlyCents,
                        LiveMode = stripe.Live, CheckoutExpiresAt = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddHours(2).ToUnixTimeSeconds()) };
                    db.PaidMemberships.Add(row);
                    await db.SaveChangesAsync(ct);
                }
                await tx.CommitAsync(ct);
            }
            if (row.CheckoutSessionId == null && (row.CheckoutExpiresAt <= DateTimeOffset.UtcNow.AddMinutes(31) ||
                row.PriceId != stripe.PriceId(row.Plan)))
                return Conflict(new { message = "Contratacao pendente de conciliacao. Contate o suporte antes de iniciar outra." });
            if (!await stripe.CheckPrice(row.PriceId,row.MonthlyCents,ct)) return Unavailable();
            var session = row.CheckoutSessionId != null ? await stripe.Checkout(row.CheckoutSessionId,ct) :
                await stripe.CreateCheckout(row,email,ct);
            var sessionId = Str(session,"id");
            if (!SafeId(sessionId,"cs_") || !stripe.ModeMatches(session) ||
                Str(session,"client_reference_id") != row.Id.ToString("N") ||
                Str(Field(session,"metadata"),"duo_order") != row.Id.ToString("N") ||
                Str(session,"mode") != "subscription" || Str(session,"currency") != "brl" ||
                Num(session,"amount_total") != row.MonthlyCents) return Unavailable();
            row.CheckoutSessionId = sessionId;
            row.SetUpdated();
            await db.SaveChangesAsync(ct);
            if (Str(session,"status") != "open")
            {
                db.ChangeTracker.Clear();
                await access.Reconcile(row.Id,null,null,ct);
                return Changed();
            }
            var url = HostedUrl(session,"checkout.stripe.com");
            return url == null ? Unavailable() : Ok(new { url });
        }
        catch (Exception ex) when (BillingAccess.Conflict(ex)) { return Changed(); }
        catch (Exception ex) when (BillingAccess.ProviderFailure(ex,ct)) { return Unavailable(); }
    }

    [HttpPost("portal"), Authorize]
    [EnableRateLimiting("billing-action")]
    public async Task<IActionResult> Portal(CancellationToken ct)
    {
        if (!CheckoutAvailable) return Unavailable();
        var id = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (id == null) return Unauthorized();
        var row = await db.PaidMemberships.AsNoTracking().Where(x => x.OwnerUserId == id && x.LiveMode == stripe.Live &&
            x.StripeCustomerId != null).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        if (row?.StripeCustomerId == null) return NotFound();
        try
        {
            var url = HostedUrl(await stripe.Portal(row.StripeCustomerId,ct),"billing.stripe.com");
            return url == null ? Unavailable() : Ok(new { url });
        }
        catch (Exception ex) when (BillingAccess.ProviderFailure(ex,ct)) { return Unavailable(); }
    }

    [HttpPost("seats/invite"), Authorize]
    public async Task<IActionResult> Invite(CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (id == null) return Unauthorized();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var row = await access.ForUser(id.Value).SingleOrDefaultAsync(ct);
            if (!access.Paid(row,DateTimeOffset.UtcNow) || row!.OwnerUserId != id || row.Plan != "couple" || row.PartnerUserId != null)
                return Conflict(new { message = "Nenhuma vaga paga disponivel." });
            var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            row.InviteHash = Hash(code);
            row.InviteExpiresAt = DateTimeOffset.UtcNow.AddHours(24);
            row.SetUpdated(); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return Ok(new { code, expiresAt = row.InviteExpiresAt });
        }
        catch (Exception ex) when (BillingAccess.Conflict(ex)) { return Changed(); }
    }
    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)));

    [HttpPost("seats/accept"), Authorize]
    public async Task<IActionResult> Accept(SeatRequest request, CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (id == null) return Unauthorized();
        if (request.Code is not { Length: 64 } || request.Code.Any(c => !Uri.IsHexDigit(c))) return BadRequest();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var hash = Hash(request.Code.ToUpperInvariant());
            var row = await db.PaidMemberships.SingleOrDefaultAsync(x => x.InviteHash == hash,ct);
            if (!access.Paid(row,DateTimeOffset.UtcNow) || row!.Plan != "couple" || row.OwnerUserId == id ||
                row.PartnerUserId != null || row.InviteExpiresAt <= DateTimeOffset.UtcNow ||
                !await db.Users.AnyAsync(x => x.DomainUserId == id && x.EmailConfirmed,ct))
                return Conflict(new { message = "Convite invalido ou expirado." });
            if (await access.ForUser(id.Value).AnyAsync(ct)) return Conflict(new { message = "Voce ja possui uma contratacao vinculada." });
            row.PartnerUserId = id; row.InviteHash = null; row.InviteExpiresAt = null; row.SetUpdated();
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return Ok(new { message = "Segunda vaga vinculada. O compartilhamento financeiro permanece independente." });
        }
        catch (Exception ex) when (BillingAccess.Conflict(ex)) { return Changed(); }
    }

    [HttpPost("seats/leave"), Authorize]
    public async Task<IActionResult> Leave(CancellationToken ct)
    {
        var id = await CurrentUser.GetActiveUserIdAsync(User,db);
        if (id == null) return Unauthorized();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var row = await access.ForUser(id.Value).SingleOrDefaultAsync(ct);
            if (row == null || row.Plan != "couple" || row.PartnerUserId == null) return NotFound();
            row.PartnerUserId = null; row.InviteHash = null; row.InviteExpiresAt = null; row.SetUpdated();
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return NoContent();
        }
        catch (Exception ex) when (BillingAccess.Conflict(ex)) { return Changed(); }
    }

    // Signature verification precedes parsing. Events are triggers, not payment authority.
    // Re-read current provider state so duplicate/out-of-order events do not extend access.
    [HttpPost("stripe/webhook"), AllowAnonymous, DisableRateLimiting, RequestSizeLimit(262144)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        if (!stripe.Ready) return Unavailable();
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer,ct);
        var bytes = buffer.ToArray();
        if (!stripe.ValidSignature(bytes,Request.Headers["Stripe-Signature"].ToString(),DateTimeOffset.UtcNow)) return BadRequest();
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var evt = document.RootElement;
            if (!stripe.ModeMatches(evt)) return BadRequest();
            var type = Str(evt,"type");
            var obj = Field(Field(evt,"data"),"object");
            string? checkout = null, subscription = null;
            if (type is "checkout.session.completed" or "checkout.session.expired")
                checkout = Str(obj,"id");
            else if (type is "customer.subscription.created" or "customer.subscription.updated" or "customer.subscription.deleted")
                subscription = Str(obj,"id");
            else if (type is "invoice.paid" or "invoice.payment_failed")
            {
                var invoice = Str(obj,"id");
                if (!SafeId(invoice,"in_")) return BadRequest();
                subscription = Str(await stripe.Invoice(invoice!,ct),"subscription");
            }
            else if (type is "charge.refunded" or "charge.dispute.created" or "charge.dispute.closed")
            {
                var charge = type == "charge.refunded" ? Str(obj,"id") : Str(obj,"charge");
                if (!SafeId(charge,"ch_")) return BadRequest();
                var invoice = Str(await stripe.Charge(charge!,ct),"invoice");
                if (SafeId(invoice,"in_")) subscription = Str(await stripe.Invoice(invoice!,ct),"subscription");
            }
            else return Ok();
            if (checkout == null && subscription == null) return Ok();
            var source = checkout != null ? await stripe.Checkout(checkout,ct) : await stripe.Subscription(subscription!,ct);
            if (!stripe.ModeMatches(source)) return BadRequest();
            if (!Guid.TryParseExact(Str(Field(source,"metadata"),"duo_order"),"N",out var orderId)) return Ok();
            await access.Reconcile(orderId,checkout,subscription,ct);
            return Ok();
        }
        catch (ArgumentException) { return BadRequest(); }
        catch (Exception ex) when (BillingAccess.Conflict(ex) || BillingAccess.ProviderFailure(ex,ct)) { return Unavailable(); }
    }
}
