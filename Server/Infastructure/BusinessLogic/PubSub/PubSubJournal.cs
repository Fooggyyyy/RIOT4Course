using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.PubSub;

public sealed class PubSubJournal
{
    private readonly ConcurrentQueue<PubSubJournalEntry> _entries = new();
    private const int MaxEntries = 500;

    public void Write(
        string clientId,
        string eventType,
        string component,
        string action,
        string result,
        string? error = null)
    {
        _entries.Enqueue(new PubSubJournalEntry(
            DateTime.Now,
            clientId,
            eventType,
            component,
            action,
            result,
            error));

        while (_entries.Count > MaxEntries && _entries.TryDequeue(out _))
        {
        }
    }

    public IReadOnlyList<PubSubJournalEntry> GetEntries() => _entries.ToArray();
}
