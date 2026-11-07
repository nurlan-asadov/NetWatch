namespace NetWatch.Core.Processes;

public sealed record ProcessKey
{
    public int Pid { get; }
    public long CreationTimeFileTimeUtc { get; }
    public ProcessKey(int pid, long creationTimeFileTimeUtc)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pid);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(creationTimeFileTimeUtc);
        Pid = pid;
        CreationTimeFileTimeUtc = creationTimeFileTimeUtc;
    }
}
