using System.Diagnostics;

namespace MultiMatter.Pro.Core;

/// <summary>
/// Monotonic, per-drive, per-stage throughput estimator. Reports true completed bytes;
/// never estimates formatting/eject progress. Throttles normal updates to reduce WPF
/// dispatch load during multi-drive batches, while always emitting file completions.
/// ETA is a rolling estimate, not a guaranteed completion time.
/// </summary>
internal sealed class TransferMeter
{
    private readonly string _letter;
    private readonly JobStage _stage;
    private readonly long _totalBytes;
    private readonly int _totalFiles;
    private readonly IProgress<DriveProgress>? _progress;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastReportTicks = -1;
    private const double MinimumUpdateSeconds = 0.15;

    public TransferMeter(string letter, JobStage stage, long totalBytes, int totalFiles,
        IProgress<DriveProgress>? progress)
    {
        _letter = letter;
        _stage = stage;
        _totalBytes = totalBytes;
        _totalFiles = totalFiles;
        _progress = progress;
    }

    public void Report(long completedBytes, int completedFiles, string detail, bool force = false)
    {
        if (_progress is null) return;
        var ticks = _clock.ElapsedTicks;
        if (!force && _lastReportTicks >= 0 &&
            (ticks - _lastReportTicks) / (double)Stopwatch.Frequency < MinimumUpdateSeconds)
            return;
        _lastReportTicks = ticks;
        var seconds = Math.Max(_clock.Elapsed.TotalSeconds, 0.001);
        // Average speed is stable and honest about the full elapsed stage time,
        // including flush/rename. It is neither instantaneous nor media-only throughput.
        double? rate = completedBytes > 0 && seconds >= 0.25 ? completedBytes / seconds : null;
        TimeSpan? eta = null;
        if (rate is > 0 && completedBytes < _totalBytes)
        {
            double remaining = (_totalBytes - completedBytes) / rate.Value;
            if (double.IsFinite(remaining) && remaining < TimeSpan.MaxValue.TotalSeconds)
                eta = TimeSpan.FromSeconds(remaining);
        }
        double pct = _totalBytes == 0
            ? completedFiles == _totalFiles ? 100 : 0
            : Math.Clamp(100d * completedBytes / _totalBytes, 0, 100);
        _progress.Report(new DriveProgress(_letter, _stage, pct,
            completedBytes, _totalBytes, detail, rate, eta, completedFiles, _totalFiles));
    }
}
