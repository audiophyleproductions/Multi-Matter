using System.IO;
using System.Diagnostics;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MultiMatter.Pro.Core;

namespace MultiMatter.Pro.App;

public partial class MainWindow : Window
{
    private sealed class TargetRow(DriveSnapshot drive, CheckBox selector,
        TextBlock stage, ProgressBar progress)
    {
        public DriveSnapshot Drive { get; } = drive;
        public CheckBox Selector { get; } = selector;
        public TextBlock Stage { get; } = stage;
        public ProgressBar Progress { get; } = progress;
        public JobStage? LastStage { get; set; }
        public string? EjectReason { get; set; }
        public DateTimeOffset StageBegan { get; set; } = DateTimeOffset.UtcNow;
    }

    private readonly List<string> _sources = [];
    private readonly List<TargetRow> _rows = [];
    private CancellationTokenSource? _cancel;
    private bool _busy;
    private BatchResult? _lastBatch;
    private JobPlan? _lastPlan;
    private SavedReports? _lastReports;

    public MainWindow()
    {
        InitializeComponent();
        foreach (var toggle in new[] { FormatToggle, CopyToggle, VerifyToggle, EjectToggle, OverwriteToggle })
        {
            toggle.Checked += (_, _) => UpdateJobSummary();
            toggle.Unchecked += (_, _) => UpdateJobSummary();
        }
        FileSystemBox.SelectionChanged += (_, _) => UpdateJobSummary();
        VolumeLabelBox.TextChanged += (_, _) => UpdateJobSummary();
        UpdateJobSummary();
        Loaded += async (_, _) => await RefreshAsync();
        Closing += (_, e) =>
        {
            if (!_busy) return;
            e.Cancel = true;
            _cancel?.Cancel();
            MessageBox.Show(this,
                "The running job has been asked to stop. If Windows is formatting a drive, that operation may still have to finish.",
                "Job still active", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
    }

    private void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Add source files", Multiselect = true, CheckFileExists = true };
        if (picker.ShowDialog(this) == true) AddSources(picker.FileNames);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = "Add a source folder" };
        if (picker.ShowDialog(this) == true) AddSources([picker.FolderName]);
    }

    private void AddSources(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            var absolute = Path.GetFullPath(path);
            if (!_sources.Contains(absolute, StringComparer.OrdinalIgnoreCase)) _sources.Add(absolute);
        }
        DisplaySources();
    }

    private void ClearSources_Click(object sender, RoutedEventArgs e)
    {
        _sources.Clear();
        DisplaySources();
    }

    private void DisplaySources()
    {
        SourcesList.Items.Clear();
        foreach (var path in _sources) SourcesList.Items.Add(path);
        UpdateJobSummary();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        if (_busy) return;
        SetBusy(true);
        GlobalStatus.Text = "Scanning eligible USB, SD and microSD volumes...";
        try
        {
            var devices = await WindowsStorageAdapter.DiscoverAsync();
            _rows.Clear();
            _lastBatch = null;
            _lastPlan = null;
            _lastReports = null;
            DrivesPanel.Children.Clear();
            foreach (var drive in devices)
            {
                var selector = new CheckBox { Content = drive.Description, FontSize = 12,
                    Margin = new Thickness(0, 0, 0, 5) };
                var ejectReason = WindowsSafeEject.UnsupportedReason(drive);
                var status = new TextBlock
                {
                    Text = ejectReason is null ? "Ready · Windows Eject available (preview)"
                        : "Ready · Windows Eject unavailable on this drive",
                    Foreground = Brushes.LightGray,
                    Margin = new Thickness(0, 0, 0, 5),
                    ToolTip = ejectReason ?? "Windows may still refuse eject if the drive is busy."
                };
                var bar = new ProgressBar { Height = 5, Minimum = 0, Maximum = 100, Value = 0,
                    Foreground = new SolidColorBrush(Color.FromRgb(52, 149, 255)),
                    Background = new SolidColorBrush(Color.FromRgb(47, 65, 84)) };
                var inner = new StackPanel();
                inner.Children.Add(selector);
                inner.Children.Add(status);
                inner.Children.Add(bar);
                DrivesPanel.Children.Add(new Border {
                    Background = new SolidColorBrush(Color.FromRgb(32, 48, 68)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(49, 72, 98)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6), Child = inner
                });
                _rows.Add(new TargetRow(drive, selector, status, bar) { EjectReason = ejectReason });
                selector.Checked += (_, _) => UpdateJobSummary();
                selector.Unchecked += (_, _) => UpdateJobSummary();
            }
            if (devices.Count == 0)
                DrivesPanel.Children.Add(new TextBlock { Text = "No eligible removable volumes detected.",
                    Margin = new Thickness(6), Foreground = Brushes.LightGray });
            GlobalStatus.Text = $"Found {devices.Count} eligible removable volume(s).";
            UpdateJobSummary();
        }
        catch (Exception ex)
        {
            GlobalStatus.Text = "Drive scan failed: " + ex.Message;
        }
        finally { SetBusy(false); }
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var select = !_rows.All(r => r.Selector.IsChecked == true);
        foreach (var row in _rows) row.Selector.IsChecked = select;
        UpdateJobSummary();
    }

    private async void Start_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var selected = _rows.Where(r => r.Selector.IsChecked == true).Select(r => r.Drive).ToArray();
        var fs = (FileSystemBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "exFAT";
        var plan = new JobPlan(selected, _sources.ToArray(),
            FormatToggle.IsChecked == true, CopyToggle.IsChecked == true,
            VerifyToggle.IsChecked == true, EjectToggle.IsChecked == true, fs, VolumeLabelBox.Text.Trim(),
            OverwriteToggle.IsChecked == true);
        try
        {
            plan.Validate();
            if (plan.Eject)
            {
                var unsupported = selected.Select(d => new { d.Letter,
                    Reason = WindowsSafeEject.UnsupportedReason(d) }).Where(x => x.Reason != null).ToArray();
                if (unsupported.Length != 0)
                    throw new InvalidOperationException("Windows Eject is unavailable for these selected devices:\n\n" +
                        string.Join("\n", unsupported.Select(x => $"{x.Letter}: {x.Reason}")) +
                        "\n\nUncheck Safe eject to continue using these media.");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Invalid job", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (plan.Format)
        {
            var drives = string.Join("\n", selected.Select(x => $"  {x.Letter}: {x.Description}"));
            var decision = MessageBox.Show(this,
                "PERMANENTLY ERASE all existing files on these selected volumes:\n\n" + drives +
                $"\n\nFormat: {fs}\nVolume label: {plan.VolumeLabel}\n\nProceed?",
                "Confirm permanent erasure", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No);
            if (decision != MessageBoxResult.Yes) return;
        }
        if (plan.Copy && plan.OverwriteExisting && !plan.Format)
        {
            var decision = MessageBox.Show(this,
                "Existing target files with matching names may be permanently overwritten. Continue?",
                "Confirm overwrite", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (decision != MessageBoxResult.Yes) return;
        }

        _cancel = new CancellationTokenSource();
        _lastBatch = null;
        _lastReports = null;
        _lastPlan = plan;
        SetBusy(true);
        foreach (var row in _rows.Where(r => r.Selector.IsChecked == true))
        {
            row.Stage.Text = "Starting...";
            row.Progress.IsIndeterminate = false;
            row.Progress.Value = 0;
            row.LastStage = null;
        }
        var progress = new Progress<DriveProgress>(UpdateDriveProgress);
        try
        {
            GlobalStatus.Text = "Building source manifest and checking every destination...";
            var batch = await new BatchJobRunner(new WindowsStorageAdapter())
                .RunAsync(plan, progress, _cancel.Token);
            _lastBatch = batch;
            string reportMessage;
            try
            {
                var report = SaveReport(batch);
                _lastReports = report;
                reportMessage = $"Reports: {report.JsonPath} (JSON), stages CSV, files CSV";
            }
            catch (Exception reportEx)
            {
                reportMessage = "REPORT SAVE FAILED: " + reportEx.Message;
            }
            GlobalStatus.Text = $"Batch finished: {batch.Succeeded} successful, {batch.Failed} failed. " + reportMessage;
            foreach (var drive in batch.Drives)
            {
                var row = _rows.FirstOrDefault(x => x.Drive.Letter == drive.DriveLetter);
                if (row != null)
                {
                    row.Stage.Text = (drive.Success ? "Completed" : drive.Cancelled ? "Cancelled" : "Failed") +
                        $"  ·  {drive.FilesCopied} files copied / {drive.FilesVerified} verified" +
                        (drive.Ejected ? "  ·  Safely ejected" : "") +
                        (drive.Success ? "" : "  ·  " + drive.Stages.LastOrDefault()?.Description);
                    row.Stage.Foreground = drive.Success ? new SolidColorBrush(Color.FromRgb(125, 217, 167))
                        : new SolidColorBrush(Color.FromRgb(255, 143, 143));
                }
            }
            try { SystemSounds.Asterisk.Play(); } catch { }
            MessageBox.Show(this,
                $"Successful drives: {batch.Succeeded}\nFailed/cancelled drives: {batch.Failed}\n\n" +
                string.Join("\n", batch.Drives.Select(x =>
                    $"{x.DriveLetter}: {(x.Success ? "SUCCESS" : x.Cancelled ? "CANCELLED" : "FAILED")} " +
                    $"| Copied {x.FilesCopied} files ({x.BytesCopied / 1048576d:0.0} MiB) " +
                    $"| Verified {x.FilesVerified} files ({x.BytesVerified / 1048576d:0.0} MiB) " +
                    $"| Ejected: {(x.Ejected ? "Yes" : "No")}")) +
                "\n\n" + reportMessage +
                (batch.Failed > 0 ? "\n\nUse 'Prepare retry' after checking the drives. Formatting is NOT repeated automatically." : ""),
                "Multi-Matter Pro results", MessageBoxButton.OK,
                batch.Failed == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (OperationCanceledException)
        {
            GlobalStatus.Text = "Cancelled during preflight. No destination job was launched.";
        }
        catch (Exception ex)
        {
            GlobalStatus.Text = "Job aborted before or during preflight: " + ex.Message;
            MessageBox.Show(this, ex.Message, "Batch could not start", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            SetBusy(false);
        }
    }

    private void UpdateDriveProgress(DriveProgress change)
    {
        if (change.DriveLetter == "*")
        {
            GlobalStatus.Text = change.Detail;
            return;
        }
        var row = _rows.FirstOrDefault(x => x.Drive.Letter.Equals(change.DriveLetter, StringComparison.OrdinalIgnoreCase));
        if (row is null) return;
        if (row.LastStage != change.Stage)
        {
            row.LastStage = change.Stage;
            row.StageBegan = DateTimeOffset.UtcNow;
        }
        var stageName = change.Stage switch
        {
            JobStage.Copying => "Copying",
            JobStage.Verifying => "Verifying SHA-256",
            JobStage.Formatting => "Formatting",
            JobStage.Ejecting => "Ejecting",
            JobStage.Completed => "Completed",
            JobStage.Failed => "Failed",
            JobStage.Cancelled => "Cancelled",
            _ => change.Stage.ToString()
        };
        var metrics = "";
        if (change.Stage is JobStage.Copying or JobStage.Verifying)
        {
            metrics = $"  ·  {change.CompletedBytes / 1048576d:0.0}/{change.TotalBytes / 1048576d:0.0} MiB";
            metrics += $"  ·  {change.CompletedFiles}/{change.TotalFiles} files";
            if (change.BytesPerSecond is > 0)
                metrics += $"  ·  {change.BytesPerSecond.Value / 1048576d:0.0} MiB/s avg";
            if (change.EstimatedRemaining is { } eta)
                metrics += eta.TotalHours >= 1 ? $"  ·  ~{eta.TotalHours:0.0}h left"
                    : $"  ·  ~{eta.Minutes:00}:{eta.Seconds:00} left";
        }
        row.Stage.Text = $"{stageName}{(change.StagePercent.HasValue ? $" {change.StagePercent.Value:0}%" : "")}{metrics}: {change.Detail}";
        row.Stage.Foreground = change.Stage switch
        {
            JobStage.Failed => new SolidColorBrush(Color.FromRgb(255, 143, 143)),
            JobStage.Completed => new SolidColorBrush(Color.FromRgb(125, 217, 167)),
            _ => new SolidColorBrush(Color.FromRgb(187, 208, 231))
        };
        // Failed/cancelled rows must stop animating. Indeterminate is only for
        // active Windows operations that cannot provide trustworthy progress.
        var finished = change.Stage is JobStage.Failed or JobStage.Cancelled or JobStage.Completed;
        row.Progress.IsIndeterminate = !finished && !change.StagePercent.HasValue;
        if (change.StagePercent.HasValue) row.Progress.Value = change.StagePercent.Value;
    }

    private static SavedReports SaveReport(BatchResult batch)
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Multi-Matter Pro", "Reports");
        return JobReportWriter.Save(batch, directory);
    }

    private void PrepareRetry_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _lastBatch is null || _lastPlan is null || _lastBatch.Failed == 0) return;
        var failed = _lastBatch.Drives.Where(x => !x.Success).Select(x => x.DriveLetter)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _rows)
        {
            row.Selector.IsChecked = failed.Contains(row.Drive.Letter);
            if (failed.Contains(row.Drive.Letter))
            {
                row.Stage.Text = "Retry prepared · Check drive, settings and existing files before starting";
                row.Progress.IsIndeterminate = false;
                row.Progress.Value = 0;
            }
        }
        // Never silently repeat a destructive operation. Retry is a new job
        // requiring another explicit click and, for formatting, a fresh confirmation.
        FormatToggle.IsChecked = false;
        EjectToggle.IsChecked = false;
        CopyToggle.IsChecked = _lastPlan.Copy;
        VerifyToggle.IsChecked = _lastPlan.Verify;
        OverwriteToggle.IsChecked = false;
        _lastBatch = null;
        RetryButton.IsEnabled = false;
        UpdateJobSummary();
        GlobalStatus.Text = "Failed drives selected. Inspect/reconnect media and review settings. " +
            "Format and safe eject are OFF; enable them deliberately if required. " +
            "Partially completed files may require explicit overwrite permission. " +
            "If formatting previously succeeded, refresh and reselect the drive first.";
    }

    private void OpenReports_Click(object sender, RoutedEventArgs e)
    {
        if (_lastReports is null) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe",
                "/select,\"" + _lastReports.JsonPath + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not open report", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _cancel?.Cancel();
        GlobalStatus.Text = "Cancellation requested; non-interruptible Windows formatting may finish first.";
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        FilesButton.IsEnabled = !busy;
        FolderButton.IsEnabled = !busy;
        ClearSourcesButton.IsEnabled = !busy;
        RefreshButton.IsEnabled = !busy;
        SelectAllButton.IsEnabled = !busy;
        FormatToggle.IsEnabled = !busy;
        CopyToggle.IsEnabled = !busy;
        VerifyToggle.IsEnabled = !busy;
        EjectToggle.IsEnabled = !busy;
        OverwriteToggle.IsEnabled = !busy && CopyToggle.IsChecked == true && FormatToggle.IsChecked != true;
        FileSystemBox.IsEnabled = !busy && FormatToggle.IsChecked == true;
        VolumeLabelBox.IsEnabled = !busy && FormatToggle.IsChecked == true;
        StartButton.IsEnabled = !busy;
        RetryButton.IsEnabled = !busy && _lastBatch is { Failed: > 0 };
        OpenReportsButton.IsEnabled = !busy && _lastReports != null;
        CancelButton.IsEnabled = busy && _cancel != null;
        foreach (var row in _rows) row.Selector.IsEnabled = !busy;
        if (!busy) UpdateJobSummary();
    }

    private void UpdateJobSummary()
    {
        // This method also runs during startup and is intentionally null-safe.
        if (ReviewSummary == null || FormatToggle == null || CopyToggle == null || _rows == null) return;
        var isFormat = FormatToggle.IsChecked == true;
        FormatOptionsPanel.Visibility = isFormat ? Visibility.Visible : Visibility.Collapsed;
        // Recalculate enabled state whenever Format is toggled, not only when
        // the drive scan finishes. v0.1.2 made these fields visible but left
        // them disabled if the app had started with Format unchecked.
        FileSystemBox.IsEnabled = !_busy && isFormat;
        VolumeLabelBox.IsEnabled = !_busy && isFormat;
        if (!_busy) OverwriteToggle.IsEnabled = CopyToggle.IsChecked == true && !isFormat;
        var selected = _rows.Where(r => r.Selector.IsChecked == true).Select(r => r.Drive).ToArray();
        var stages = new List<string>();
        if (isFormat) stages.Add("Format");
        if (CopyToggle.IsChecked == true) stages.Add("Copy");
        if (VerifyToggle.IsChecked == true) stages.Add("Verify SHA-256");
        if (EjectToggle.IsChecked == true) stages.Add("Safe eject");
        var text = stages.Count == 0 ? "Choose one or more operations" : string.Join("  →  ", stages);
        var payload = CopyToggle.IsChecked == true || VerifyToggle.IsChecked == true;
        ReviewSummary.Text = $"{selected.Length} {(selected.Length == 1 ? "drive" : "drives")}  ·  {_sources.Count} {(_sources.Count == 1 ? "source" : "sources")}  |  {text}";
        EjectSupportText.Text = "";
        if (payload && _sources.Count == 0)
            EjectSupportText.Text = "Add source files or folders to copy or verify.";
        if (isFormat && VerifyToggle.IsChecked == true && CopyToggle.IsChecked != true)
            EjectSupportText.Text = "Format + Verify requires Copy as well (nothing remains after formatting).";
        if (EjectToggle.IsChecked == true)
        {
            var blocked = selected.Select(d => new { d.Letter, Reason = _rows.First(r => r.Drive.Letter == d.Letter).EjectReason }).Where(x => x.Reason != null).ToArray();
            if (blocked.Length != 0)
                EjectSupportText.Text = "Automatic eject is unavailable for: " +
                    string.Join(", ", blocked.Select(d => d.Letter + ":")) +
                    " (Windows Eject command not available). Uncheck Safe eject to continue without it.";
            else if (selected.Length > 0)
                EjectSupportText.Text = "Windows Eject is available for all selected drives (preview). Windows will confirm removal after the job.";
        }
        SelectAllButton.Content = selected.Length == _rows.Count && selected.Length > 0
            ? "Deselect all" : "Select all";
        StartButton.IsEnabled = !_busy && selected.Length > 0 && stages.Count > 0;
    }
}
