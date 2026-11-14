namespace Infastructure.BusinessLogic.Replication;

public enum DataInstance
{
    Primary,
    Replica
}

public sealed class ReplicaUnavailableException : InvalidOperationException
{
    public ReplicaUnavailableException()
        : base("Primary and Replica are unavailable.")
    {
    }
}

public sealed record ReplicaStatus(
    bool PrimaryAvailable,
    bool ReplicaAvailable,
    DataInstance? ActiveInstance);

public sealed class ReplicaFailoverRouter
{
    private readonly object sync = new();
    private bool primaryAvailable = true;
    private bool replicaAvailable = true;

    public DataInstance Select()
    {
        lock (sync)
        {
            if (primaryAvailable)
                return DataInstance.Primary;

            if (replicaAvailable)
                return DataInstance.Replica;

            throw new ReplicaUnavailableException();
        }
    }

    public void SetAvailability(DataInstance instance, bool available)
    {
        lock (sync)
        {
            if (instance == DataInstance.Primary)
                primaryAvailable = available;
            else
                replicaAvailable = available;
        }
    }

    public ReplicaStatus GetStatus()
    {
        lock (sync)
        {
            DataInstance? active = primaryAvailable
                ? DataInstance.Primary
                : replicaAvailable
                    ? DataInstance.Replica
                    : null;

            return new ReplicaStatus(primaryAvailable, replicaAvailable, active);
        }
    }
}
