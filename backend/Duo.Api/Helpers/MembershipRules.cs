namespace Duo.Api.Helpers;

public static class MembershipRules
{
    public static bool IsActive(DateTimeOffset starts, DateTimeOffset? ends, DateTimeOffset? revoked, DateTimeOffset now)
        => revoked == null && starts <= now && (ends == null || now < ends.Value);

    public static bool ValidPrices(int individualCents, int coupleCents)
        => individualCents > 0 && individualCents <= 1000000 &&
           coupleCents > individualCents && coupleCents < 2L * individualCents;

    public static int SavingsCents(int individualCents, int coupleCents)
        => ValidPrices(individualCents, coupleCents) ? 2 * individualCents - coupleCents : 0;
}
