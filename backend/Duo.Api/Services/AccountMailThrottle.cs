namespace Duo.Api.Services;

// Single-replica pilot: cap outgoing mail per account and globally.
// No raw addresses or token contents in the throttle.
public sealed class AccountMailThrottle
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, DateTime> recipients = new();
    private readonly Queue<DateTime> recent = new();

    public bool TryAcquire(Guid id)
    {
        lock (gate)
        {
            var now = DateTime.UtcNow;
            var cutoff = now.AddMinutes(-1);
            while (recent.Count > 0 && recent.Peek() <= cutoff) recent.Dequeue();
            foreach (var expired in recipients.Where(p => p.Value <= cutoff).Select(p => p.Key).ToArray())
                recipients.Remove(expired);
            if (recent.Count >= 20 || recipients.ContainsKey(id)) return false;
            recent.Enqueue(now);
            recipients[id] = now;
            return true;
        }
    }
}
