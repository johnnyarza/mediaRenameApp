namespace MediaRenamer.Core.Tests.Watching;

/// <summary>A clock the test moves forward by hand.</summary>
internal sealed class StepClock(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; private set; } = start;

    public void Advance(TimeSpan by) => Now += by;

    public override DateTimeOffset GetUtcNow() => Now;
}
