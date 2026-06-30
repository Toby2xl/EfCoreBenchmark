using System.Diagnostics;

namespace EfCoreBenchmark.Helpers;

public static class StopwatchExtensions
{
    public static TimeSpan Measure(Action action)
    {
        var stopwatch = Stopwatch.StartNew();
        action();
        stopwatch.Stop();
        return stopwatch.Elapsed;
    }

    public static async Task<TimeSpan> MeasureAsync(Func<Task> action)
    {
        var stopwatch = Stopwatch.StartNew();
        await action().ConfigureAwait(false);
        stopwatch.Stop();
        return stopwatch.Elapsed;
    }

    public static double ThroughputPerSecond(this Stopwatch stopwatch, long itemCount)
    {
        var seconds = stopwatch.Elapsed.TotalSeconds;
        return seconds <= 0 ? 0 : itemCount / seconds;
    }
}
