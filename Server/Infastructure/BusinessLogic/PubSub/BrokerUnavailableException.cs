namespace Infastructure.BusinessLogic.PubSub;

public sealed class BrokerUnavailableException : Exception
{
    public BrokerUnavailableException(string message) : base(message)
    {
    }
}
