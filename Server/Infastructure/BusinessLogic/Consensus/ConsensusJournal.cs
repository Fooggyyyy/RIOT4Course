using System.Collections.Concurrent;

namespace Infastructure.BusinessLogic.Consensus;

public sealed class ConsensusJournal
{
    private readonly ConcurrentQueue<ConsensusJournalEntry> _entries = new();
    private const int MaxEntries = 1000;

    public void Write(string message)
    {
        _entries.Enqueue(new ConsensusJournalEntry(DateTime.Now, message));
        while (_entries.Count > MaxEntries && _entries.TryDequeue(out _))
        {
        }
    }

    public IReadOnlyList<ConsensusJournalEntry> GetEntries() => _entries.ToArray();
}
