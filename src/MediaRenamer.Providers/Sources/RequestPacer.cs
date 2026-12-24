namespace MediaRenamer.Providers.Sources;

/// <summary>Keeps requests within a limit such as 20 per 10 seconds, waiting when the limit is reached.</summary>
public sealed class RequestPacer(int limit, TimeSpan window, TimeProvider timeProvider)
{
    private readonly Queue<DateTimeOffset> _sent = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>Returns when one more request may be sent, and counts it.</summary>
    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            DropOld(timeProvider.GetUtcNow());
            if (_sent.Count >= limit)
            {
                var wait = _sent.Peek() + window - timeProvider.GetUtcNow();
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, timeProvider, cancellationToken);
                }

                _sent.Dequeue();
            }

            _sent.Enqueue(timeProvider.GetUtcNow());
        }
        finally
        {
            _lock.Release();
        }
    }

    private void DropOld(DateTimeOffset now)
    {
        while (_sent.Count > 0 && now - _sent.Peek() >= window)
        {
            _sent.Dequeue();
        }
    }
}
