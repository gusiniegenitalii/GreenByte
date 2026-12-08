namespace Greenbyte.Domain;

public sealed class CommandLimitExceededException(int limit)
    : Exception($"Command limit exceeded ({limit}). Possible infinite loop.")
{
    public int Limit { get; } = limit;
}
