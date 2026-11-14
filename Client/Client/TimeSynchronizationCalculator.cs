namespace Client;

public static class TimeSynchronizationCalculator
{
    public static TimeSpan CalculateOffset(DateTime serverTime, DateTime localTimeAtRequest, TimeSpan rtt) =>
        serverTime - (localTimeAtRequest + TimeSpan.FromTicks(rtt.Ticks / 2));

    public static DateTime Correct(DateTime localTime, TimeSpan offset) => localTime + offset;
}
