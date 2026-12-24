namespace MediaRenamer.Tracker.Web;

/// <summary>The toasts of one browser tab (scoped: one per Blazor circuit). Pages show them, the layout draws them.</summary>
public sealed class ToastService
{
    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(5);
    private readonly Lock _lock = new();
    private List<Toast> _items = [];

    public event Action? Changed;

    public IReadOnlyList<Toast> Items => _items;

    public void Show(string text, BadgeTone tone)
    {
        var toast = new Toast(Guid.NewGuid(), text, tone);
        Update(items => [.. items.TakeLast(3), toast]);
        _ = HideLaterAsync(toast.Id);
    }

    public void Show((string Text, BadgeTone Tone) message) => Show(message.Text, message.Tone);

    public void Hide(Guid id) => Update(items => [.. items.Where(t => t.Id != id)]);

    private async Task HideLaterAsync(Guid id)
    {
        await Task.Delay(ShownFor);
        Hide(id);
    }

    private void Update(Func<List<Toast>, List<Toast>> change)
    {
        lock (_lock)
        {
            _items = change(_items);
        }

        Changed?.Invoke();
    }
}
