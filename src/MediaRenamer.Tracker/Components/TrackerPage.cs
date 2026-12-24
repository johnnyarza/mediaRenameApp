using MediaRenamer.Tracker.Library;
using Microsoft.AspNetCore.Components;

namespace MediaRenamer.Tracker.Components;

/// <summary>
/// Base of the interactive pages. A page lives as long as the browser tab, so each load or change gets its own service
/// scope (and database context) instead of sharing one for the whole visit.
/// </summary>
public abstract class TrackerPage : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _gone = new();
    private bool _watchingScan;

    [Inject]
    private IServiceScopeFactory Scopes { get; set; } = null!;

    [Inject]
    protected TimeProvider Time { get; set; } = null!;

    [Inject]
    protected ScanState ScanState { get; set; } = null!;

    /// <summary>Cancelled when the page is closed.</summary>
    protected CancellationToken Gone => _gone.Token;

    protected DateOnly Today => DateOnly.FromDateTime(Time.GetLocalNow().DateTime);

    /// <summary>True from asking for a scan until it has finished and the page has reloaded.</summary>
    protected bool Scanning => _watchingScan || ScanState.Status.IsRunning;

    protected async Task<T> UseAsync<TService, T>(Func<TService, Task<T>> work)
        where TService : notnull
    {
        await using var scope = Scopes.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    protected async Task UseAsync<TService>(Func<TService, Task> work)
        where TService : notnull
    {
        await using var scope = Scopes.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>Waits for the requested (or running) library update to finish, then reloads the page's data.</summary>
    protected async Task ReloadAfterScanAsync(Func<Task> reload)
    {
        if (_watchingScan)
        {
            return;
        }

        _watchingScan = true;
        try
        {
            var startedBefore = ScanState.Status.LastStarted;
            var sawRunning = false;
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            for (var ticks = 0; await timer.WaitForNextTickAsync(Gone); ticks++)
            {
                var status = ScanState.Status;
                sawRunning |= status.IsRunning;
                if (!status.IsRunning && (sawRunning || status.LastStarted != startedBefore || ticks >= 5))
                {
                    break;
                }

                await InvokeAsync(StateHasChanged);
            }

            await reload();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            _watchingScan = false;
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>For pages that need to let go of something (events) when they close.</summary>
    protected virtual void OnClosed()
    {
    }

    public void Dispose()
    {
        OnClosed();
        _gone.Cancel();
        _gone.Dispose();
        GC.SuppressFinalize(this);
    }
}
