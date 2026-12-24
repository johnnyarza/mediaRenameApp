using System.Diagnostics;
using MediaRenamer.Providers.Sources;

namespace MediaRenamer.Providers.Tests.Sources;

public class RequestPacerTests
{
    [Fact]
    public async Task Waits_when_the_limit_is_reached()
    {
        var pacer = new RequestPacer(2, TimeSpan.FromMilliseconds(300), TimeProvider.System);
        var clock = Stopwatch.StartNew();

        await pacer.WaitAsync(CancellationToken.None);
        await pacer.WaitAsync(CancellationToken.None);
        var beforeLimit = clock.Elapsed;
        await pacer.WaitAsync(CancellationToken.None);

        Assert.True(beforeLimit < TimeSpan.FromMilliseconds(200), $"first two took {beforeLimit}");
        Assert.True(clock.Elapsed >= TimeSpan.FromMilliseconds(250), $"third came after {clock.Elapsed}");
    }
}
