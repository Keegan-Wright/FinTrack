namespace FinanceTracker.Tests.Unit.FinanceTracker.BackgroundJobs;

/// <summary>
/// How many times a test job ran, shared through the container.
/// </summary>
public sealed class Attempts
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Add() => Interlocked.Increment(ref _count);
}
