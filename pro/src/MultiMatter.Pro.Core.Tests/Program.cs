using System.Collections.Concurrent;
using System.Text;
using MultiMatter.Pro.Core;

namespace MultiMatter.Pro.Core.Tests;

/// <summary>
/// Filesystem integration tests run ONLY in uniquely named temporary directories.
/// No WMI, USB, formatting APIs, administrator privileges or removable drives required.
/// Uses a simulated storage adapter and a private destination-root injection hook.
/// </summary>
internal static class Program
{
    private static async Task<int> Main()
    {
        var checks = new (string Name, Func<Task> Run)[]
        {
            ("Copy + verify on two simulated drives, folders and empty files", CopyVerifyTwoDrives),
            ("Verify-only identifies a one-byte corruption", VerifyOnlyDetectsCorruption),
            ("No-overwrite prevents replacement; explicit overwrite succeeds", OverwritePolicy),
            ("One failing drive does not stop another", IndependentDriveFailures),
            ("Changed content with identical size/mtime is detected during copying", DetectContentMutation),
            ("Cancelled transfer leaves no partial files", CancellationCleansTemporaryFile),
            ("Format+copy+verify stage order on simulated drive", SimulatedCombinedJob),
            ("Insufficient capacity prevents formatting", CapacityPreventsDestructiveWork),
            ("Source on target is rejected before formatting", SameDriveSourcesBlocked),
            ("Maximum individual file size checked before hashing", ManifestMaxSizeGuard),
            ("Unsafe operation matrix is rejected", PlanValidation),
            ("Existing target junction/symlink cannot redirect a write", DestinationJunctionGuard),
            ("Source reached through a directory junction is rejected", SourceAncestorJunctionGuard),
            ("Safe eject succeeds only after copy and verify stages", EjectAfterVerifiedTransfer),
            ("An unsuccessful copy prevents safe eject", EjectBlockedAfterCopyFailure),
            ("An eject refusal remains a failed stage, never reported as success", EjectVetoIsReported),
            ("SD and USB identities can request Windows Shell eject", ShellPolicySupportsReaders),
            ("Shell eject is rejected when device identity is incomplete", ShellPolicyRejectsWeakIdentity),
            ("Only the exact Windows Eject verb is matched", EjectVerbRecognition),
            ("Shell eject success requires observed unmount and not-ready state", EjectObservationRequiresUnmount),
            ("Every selected drive runs concurrently, including more than eight", AllSelectedDrivesRunTogether),
            ("Per-file copy and verification outcomes are reported", DetailedOutcomes),
            ("JSON and CSV reports preserve hashes and prevent formulas", CsvAndJsonReports),
            ("Transfer meter emits bounded percent, rate and ETA", ThroughputMeter),
            ("Cancellation reaches all active drives without a queue", CancelAllActiveDrives),
            ("A disappearing target fails without ejecting", DisconnectedDriveNeverEjected),
            ("Shell actions are serialized without limiting drive concurrency", ShellActionsAreSerialized)
        };
        int failed = 0, skipped = 0;
        foreach (var (name, action) in checks)
        {
            try
            {
                await action();
                Console.WriteLine($"PASS  {name}");
            }
            catch (SkipException ex)
            {
                skipped++;
                Console.WriteLine($"SKIP  {name} ({ex.Message})");
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine($"FAIL  {name}: {ex}");
            }
        }
        Console.WriteLine($"RESULT {checks.Length - failed - skipped} passed, {failed} failed, {skipped} skipped");
        return failed == 0 ? 0 : 1;
    }

    private static async Task CopyVerifyTwoDrives()
    {
        using var rig = new Rig();
        var a = rig.AddTarget("X");
        var b = rig.AddTarget("Y");
        var source = rig.WriteSource("Video A.mp4", Enumerable.Range(0, 400_000).Select(i => (byte)(i % 253)).ToArray());
        var folder = rig.AddSourceFolder("Artwork");
        File.WriteAllText(Path.Combine(folder, "English + 中文.txt"), "hello 世界");
        File.WriteAllBytes(Path.Combine(folder, "empty.bin"), []);
        var plan = Plan([a, b], [source, folder], copy: true, verify: true);
        var result = await rig.Runner.RunAsync(plan);
        Assert(result.Succeeded == 2 && result.Failed == 0, "Both drives must succeed");
        foreach (var target in new[] { a, b })
        {
            var root = rig.Root(target);
            Assert(File.ReadAllBytes(Path.Combine(root, "Video A.mp4")).SequenceEqual(File.ReadAllBytes(source)), "Binary content differs");
            Assert(File.ReadAllText(Path.Combine(root, "Artwork", "English + 中文.txt")) == "hello 世界", "Unicode folder copy differs");
            Assert(new FileInfo(Path.Combine(root, "Artwork", "empty.bin")).Length == 0, "Empty file missing");
            Assert(!Directory.EnumerateFiles(root, "*.partial", SearchOption.AllDirectories).Any(), "Partial files left behind");
        }
    }

    private static async Task VerifyOnlyDetectsCorruption()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var source = rig.WriteSource("demo.bin", Encoding.UTF8.GetBytes("123456789"));
        var target = Path.Combine(rig.Root(drive), "demo.bin");
        File.Copy(source, target);
        Assert((await rig.Runner.RunAsync(Plan([drive], [source], verify: true))).Succeeded == 1, "Matching file should verify");
        File.WriteAllBytes(target, Encoding.UTF8.GetBytes("12345678X"));
        var corrupt = await rig.Runner.RunAsync(Plan([drive], [source], verify: true));
        Assert(corrupt.Failed == 1 && corrupt.Drives[0].Error?.Contains("SHA-256 mismatch") == true,
            "Same-sized corruption must fail SHA-256 verification");
    }

    private static async Task OverwritePolicy()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var source = rig.WriteSource("demo.bin", Encoding.UTF8.GetBytes("new content"));
        var target = Path.Combine(rig.Root(drive), "demo.bin");
        File.WriteAllText(target, "old content");
        var refused = await rig.Runner.RunAsync(Plan([drive], [source], copy: true));
        Assert(refused.Failed == 1, "Overwrite without permission must be refused");
        Assert(File.ReadAllText(target) == "old content", "Refused overwrite modified existing file");
        var allowed = await rig.Runner.RunAsync(Plan([drive], [source], copy: true, overwrite: true));
        Assert(allowed.Succeeded == 1 && File.ReadAllText(target) == "new content", "Authorized overwrite failed");
    }

    private static async Task IndependentDriveFailures()
    {
        using var rig = new Rig();
        var x = rig.AddTarget("X");
        var y = rig.AddTarget("Y");
        var source = rig.WriteSource("demo.bin", Encoding.UTF8.GetBytes("payload"));
        File.WriteAllText(Path.Combine(rig.Root(x), "demo.bin"), "existing");
        var result = await rig.Runner.RunAsync(Plan([x, y], [source], copy: true));
        Assert(result.Succeeded == 1 && result.Failed == 1, "Expected one success and one failure");
        Assert(File.ReadAllText(Path.Combine(rig.Root(x), "demo.bin")) == "existing", "Failed drive modified");
        Assert(File.ReadAllText(Path.Combine(rig.Root(y), "demo.bin")) == "payload", "Other drive was not copied");
    }

    private static async Task DetectContentMutation()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var source = rig.WriteSource("demo.bin", Encoding.UTF8.GetBytes("AAAAAAA"));
        var timestamp = File.GetLastWriteTimeUtc(source);
        var target = Path.Combine(rig.Root(drive), "demo.bin");
        File.WriteAllText(target, "ORIGINAL");
        rig.Storage.OnRevalidate = (snapshot, call) =>
        {
            if (snapshot.Letter == "X" && call == 4)
            {
                File.WriteAllText(source, "BBBBBBB"); // same file length
                File.SetLastWriteTimeUtc(source, timestamp); // same modification time
            }
        };
        var result = await rig.Runner.RunAsync(Plan([drive], [source], copy: true, overwrite: true));
        Assert(result.Failed == 1 && result.Drives[0].Error?.Contains("Source content changed") == true,
            "Copy stream must be SHA-256 checked against the source manifest");
        Assert(File.ReadAllText(target) == "ORIGINAL", "Existing file must remain untouched after mismatch");
        Assert(!Directory.EnumerateFiles(rig.Root(drive), "*.partial", SearchOption.AllDirectories).Any(), "Partial file not cleaned");
    }

    private static async Task CancellationCleansTemporaryFile()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var source = rig.WriteSource("demo.bin", new byte[100_000]);
        using var tokenSource = new CancellationTokenSource();
        rig.Storage.OnRevalidate = (_, call) => { if (call == 4) tokenSource.Cancel(); };
        var result = await rig.Runner.RunAsync(Plan([drive], [source], copy: true), ct: tokenSource.Token);
        Assert(result.Failed == 1, "Cancelled drive must not succeed");
        Assert(!File.Exists(Path.Combine(rig.Root(drive), "demo.bin")), "Cancelled file should not be published");
        Assert(!Directory.EnumerateFiles(rig.Root(drive), "*.partial", SearchOption.AllDirectories).Any(), "Cancelled partial file remained");
    }

    private static async Task SimulatedCombinedJob()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var source = rig.WriteSource("demo.bin", Encoding.UTF8.GetBytes("fresh after simulated format"));
        File.WriteAllText(Path.Combine(rig.Root(drive), "stale.txt"), "stale");
        var plan = Plan([drive], [source], format: true, copy: true, verify: true);
        var result = await rig.Runner.RunAsync(plan);
        Assert(result.Succeeded == 1 && rig.Storage.Formats == 1, "Simulated format+copy+verify failed");
        Assert(!File.Exists(Path.Combine(rig.Root(drive), "stale.txt")), "Simulated formatting did not clear old files");
        Assert(result.Drives[0].Stages.Select(x => x.Stage).SequenceEqual(
            [JobStage.Formatting, JobStage.Copying, JobStage.Verifying]), "Incorrect stage ordering");
    }

    private static async Task CapacityPreventsDestructiveWork()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X") with { PartitionBytes = 8 };
        var source = rig.WriteSource("demo.bin", new byte[32]);
        File.WriteAllText(Path.Combine(rig.Root(drive), "keep.txt"), "do not delete");
        var result = await rig.Runner.RunAsync(Plan([drive], [source], format: true, copy: true));
        Assert(result.Failed == 1 && rig.Storage.Formats == 0, "Invalid capacity should not format");
        Assert(File.Exists(Path.Combine(rig.Root(drive), "keep.txt")), "Old file deleted despite preflight failure");
    }

    private static async Task SameDriveSourcesBlocked()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var source = Path.Combine(rig.Root(drive), "source.bin");
        File.WriteAllBytes(source, [1, 2, 3]);
        await ExpectThrows<InvalidOperationException>(() => rig.Runner.RunAsync(
            Plan([drive], [source], format: true, copy: true)));
        Assert(rig.Storage.Formats == 0 && File.Exists(source), "Source-on-target preflight failed");
    }

    private static async Task ManifestMaxSizeGuard()
    {
        using var rig = new Rig();
        var source = rig.WriteSource("large.bin", new byte[16]);
        await ExpectThrows<IOException>(() => ManifestBuilder.CreateAsync(
            [source], CancellationToken.None, maxSingleFileBytes: 8));
    }

    private static Task PlanValidation()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        try
        {
            Plan([drive], ["missing"], format: true, verify: true).Validate();
            throw new Exception("Format+verify without copy should be rejected");
        }
        catch (ArgumentException) { }
        return Task.CompletedTask;
    }

    private static async Task DestinationJunctionGuard()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var folder = rig.AddSourceFolder("Media");
        File.WriteAllText(Path.Combine(folder, "secret.txt"), "payload");
        var external = Path.Combine(rig.BasePath, "outside-target");
        Directory.CreateDirectory(external);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(rig.Root(drive), "Media"), external);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            throw new SkipException("Operating system did not permit a directory symlink: " + e.Message);
        }
        var result = await rig.Runner.RunAsync(Plan([drive], [folder], copy: true));
        Assert(result.Failed == 1, "Symlinked target path must fail");
        Assert(!File.Exists(Path.Combine(external, "secret.txt")), "Copy escaped the target root");
    }

    private static async Task SourceAncestorJunctionGuard()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var real = rig.AddSourceFolder("genuine");
        File.WriteAllText(Path.Combine(real, "source.txt"), "original source");
        var alias = Path.Combine(rig.BasePath, "source-alias");
        try { Directory.CreateSymbolicLink(alias, real); }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            throw new SkipException("Operating system did not permit a directory symlink: " + e.Message);
        }
        await ExpectThrows<InvalidOperationException>(() => rig.Runner.RunAsync(
            Plan([drive], [Path.Combine(alias, "source.txt")], format: true, copy: true)));
        Assert(rig.Storage.Formats == 0, "Junction path allowed destructive formatting");
    }

    private static async Task EjectAfterVerifiedTransfer()
    {
        using var rig = new Rig();
        var target = rig.AddTarget("X");
        var source = rig.WriteSource("successful.txt", Encoding.UTF8.GetBytes("verified payload"));
        var plan = Plan([target], [source], copy: true, verify: true) with { Eject = true };
        var result = await rig.Runner.RunAsync(plan);
        Assert(result.Succeeded == 1 && result.Drives[0].Ejected && rig.Storage.Ejections == 1,
            "A verified drive must eject once");
        Assert(result.Drives[0].Stages.Select(x => x.Stage).SequenceEqual(
            [JobStage.Copying, JobStage.Verifying, JobStage.Ejecting]),
            "Eject must run after copy and verification");
    }

    private static async Task EjectBlockedAfterCopyFailure()
    {
        using var rig = new Rig();
        var target = rig.AddTarget("X");
        var source = rig.WriteSource("locked.txt", Encoding.UTF8.GetBytes("new file"));
        File.WriteAllText(Path.Combine(rig.Root(target), "locked.txt"), "old file");
        var plan = Plan([target], [source], copy: true, verify: true) with { Eject = true };
        var result = await rig.Runner.RunAsync(plan);
        Assert(result.Failed == 1 && !result.Drives[0].Ejected && rig.Storage.Ejections == 0,
            "A failed copy must never eject");
    }

    private static async Task EjectVetoIsReported()
    {
        using var rig = new Rig();
        var target = rig.AddTarget("X");
        rig.Storage.VetoEject = true;
        var result = await rig.Runner.RunAsync(Plan([target], [], format: true) with { Eject = true });
        Assert(result.Failed == 1 && !result.Drives[0].Ejected && rig.Storage.Ejections == 1,
            "A veto must be reported as a failed job");
        Assert(result.Drives[0].Stages.Last().Stage == JobStage.Ejecting &&
               result.Drives[0].Stages.Last().Description.Contains("veto", StringComparison.OrdinalIgnoreCase),
               "The veto reason must remain in the report");
    }

    private static Task ShellPolicySupportsReaders()
    {
        using var rig = new Rig();
        var target = rig.AddTarget("X");
        Assert(SafeEjectPolicy.UnsupportedReason(target with
            { DiskPnpId = @"USBSTOR\Disk&Ven_Example&Prod_USB\0001" }) is null,
            "A uniquely identified USB device should be a candidate for the Shell Eject verb");
        Assert(SafeEjectPolicy.UnsupportedReason(target with
            { DiskPnpId = @"SCSI\Disk&Ven_Realtek&Prod_SDHC" }) is null,
            "An internal SD reader can be eligible when Windows exposes Eject for its mounted volume");
        Assert(SafeEjectPolicy.UnsupportedReason(target with
            { DiskPnpId = @"PCI\VEN_10EC&DEV_522A" }) is null,
            "Do not infer Shell eject eligibility solely from storage-bus type");
        return Task.CompletedTask;
    }

    private static Task ShellPolicyRejectsWeakIdentity()
    {
        using var rig = new Rig();
        var target = rig.AddTarget("X");
        Assert(SafeEjectPolicy.UnsupportedReason(target with { DiskPnpId = "" }) is not null,
            "A disk without a physical PnP identifier must fail closed");
        Assert(SafeEjectPolicy.UnsupportedReason(target with { DiskIndex = -1 }) is not null,
            "A disk without a trustworthy disk index must fail closed");
        Assert(SafeEjectPolicy.UnsupportedReason(target with { PartitionBytes = 0 }) is not null,
            "A volume without partition identity must fail closed");
        return Task.CompletedTask;
    }

    private static Task EjectVerbRecognition()
    {
        Assert(SafeEjectPolicy.IsEjectVerb("Eject"), "Windows English Eject should be recognised");
        Assert(SafeEjectPolicy.IsEjectVerb("&Eject"), "Windows accelerator marks should be ignored");
        Assert(SafeEjectPolicy.IsEjectVerb("  Eject "), "Eject verb whitespace should be ignored");
        Assert(!SafeEjectPolicy.IsEjectVerb("Format..."), "A format command is NEVER an eject command");
        Assert(!SafeEjectPolicy.IsEjectVerb("Safely remove"), "A different command must not be guessed");
        Assert(!SafeEjectPolicy.IsEjectVerb(null), "Missing verb must fail closed");
        return Task.CompletedTask;
    }

    private static Task EjectObservationRequiresUnmount()
    {
        Assert(SafeEjectPolicy.IsRemovalObserved(stillMounted: false, stillReady: false),
            "Confirmed disappearance and unavailable volume should report success");
        Assert(!SafeEjectPolicy.IsRemovalObserved(stillMounted: true, stillReady: false),
            "A mounted volume with no media is not enough evidence");
        Assert(!SafeEjectPolicy.IsRemovalObserved(stillMounted: false, stillReady: true),
            "A still-ready letter might now be a different volume");
        Assert(!SafeEjectPolicy.IsRemovalObserved(stillMounted: true, stillReady: true),
            "A still-mounted drive is not ejected");
        return Task.CompletedTask;
    }

    private static async Task AllSelectedDrivesRunTogether()
    {
        using var rig = new Rig();
        // Twelve isolated virtual disks: a regression against the former 8-drive cap.
        var targets = Enumerable.Range('G', 12)
            .Select(code => rig.AddTarget(((char)code).ToString())).ToArray();
        rig.Storage.FormatDelayMs = 200;
        var result = await rig.Runner.RunAsync(Plan(targets, [], format: true));
        Assert(result.Succeeded == targets.Length, "Every selected drive must complete");
        Assert(rig.Storage.PeakFormats == targets.Length,
            "All 12 selected drives must have their stages in flight simultaneously");
        Assert(result.Configuration?.SelectedDriveCount == targets.Length,
            "Report must reflect the actual number of selected drives");
    }

    private static async Task DetailedOutcomes()
    {
        using var rig = new Rig();
        var drive = rig.AddTarget("X");
        var source = rig.WriteSource("alpha.bin", Encoding.UTF8.GetBytes("hello report"));
        var result = await rig.Runner.RunAsync(Plan([drive], [source], copy: true, verify: true));
        var d = result.Drives.Single();
        Assert(d.FilesCopied == 1 && d.FilesVerified == 1, "Per-file counts missing");
        Assert(d.BytesCopied == 12 && d.BytesVerified == 12, "Transfer byte totals incorrect");
        Assert(d.Files!.Count == 2 && d.Files.All(x => x.Sha256.Length == 64 && x.Success),
            "File outcome must record verified SHA-256 digest");
        Assert(d.Stages.All(x => x.DurationSeconds >= 0), "Stage duration invalid");
        Assert(result.Configuration?.SourceFileCount == 1 && result.Configuration.SelectedDriveCount == 1,
            "Batch configuration summary missing");
    }

    private static async Task CsvAndJsonReports()
    {
        using var rig = new Rig();
        var d = rig.AddTarget("X");
        var source = rig.WriteSource("=SUM(1,2).txt", Encoding.UTF8.GetBytes("abc"));
        var result = await rig.Runner.RunAsync(Plan([d], [source], copy: true, verify: true));
        var reports = JobReportWriter.Save(result, Path.Combine(rig.BasePath, "reports"));
        Assert(File.Exists(reports.JsonPath) && File.Exists(reports.StageCsvPath) &&
            File.Exists(reports.FileCsvPath), "All three report files should be written");
        var csv = File.ReadAllText(reports.FileCsvPath);
        Assert(csv.Contains("'=SUM(1,2).txt") && csv.Contains(result.Drives[0].Files![0].Sha256),
            "CSV must escape spreadsheet formulas and retain digests");
        var json = File.ReadAllText(reports.JsonPath);
        Assert(json.Contains("SourceFileCount") && json.Contains("BytesCopied"),
            "Detailed JSON report missing expected fields");
    }

    private static Task ThroughputMeter()
    {
        var progress = new RecordingProgress();
        var meter = new TransferMeter("X", JobStage.Copying, 1_000_000, 2, progress);
        Thread.Sleep(310); // The test uses no physical drive or USB operation.
        meter.Report(500_000, 1, "first.bin", force: true);
        var snapshot = progress.Items.Last();
        Assert(snapshot.StagePercent == 50 && snapshot.CompletedFiles == 1 &&
               snapshot.TotalFiles == 2 && snapshot.BytesPerSecond is > 0 &&
               snapshot.EstimatedRemaining is { TotalSeconds: > 0 },
               "Rate/ETA should be derived from completed bytes on the stage clock");
        meter.Report(1_000_000, 2, "Complete", force: true);
        Assert(progress.Items.Last().StagePercent == 100 &&
               progress.Items.Last().EstimatedRemaining is null,
               "Completed transfer must report 100% and no ETA");
        return Task.CompletedTask;
    }

    private static async Task CancelAllActiveDrives()
    {
        using var rig = new Rig();
        var drives = new[] { rig.AddTarget("X"), rig.AddTarget("Y"), rig.AddTarget("Z") };
        rig.Storage.FormatDelayMs = 150;
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(20);
        var result = await rig.Runner.RunAsync(Plan(drives, [], format: true), ct: cts.Token);
        Assert(result.Failed == drives.Length && result.Drives.All(d => d.Cancelled),
            "Cancellation must reach all independently active drives");
    }

    private static async Task DisconnectedDriveNeverEjected()
    {
        using var rig = new Rig();
        var target = rig.AddTarget("X");
        var source = rig.WriteSource("demo.bin", Encoding.UTF8.GetBytes("payload"));
        rig.Storage.OnRevalidate = (_, call) =>
        {
            if (call >= 4) throw new IOException("Simulated device disconnection");
        };
        var result = await rig.Runner.RunAsync(Plan([target], [source], copy: true) with { Eject = true });
        Assert(result.Failed == 1 && !result.Drives[0].Ejected && rig.Storage.Ejections == 0,
            "Disconnected media must never be reported as safely ejected");
    }

    private static async Task ShellActionsAreSerialized()
    {
        var gate = new SerializedShellOperations();
        var active = 0;
        var overlap = 0;
        var completed = 0;
        var workers = Enumerable.Range(0, 12).Select(_ => Task.Run(() =>
        {
            gate.Run(() =>
            {
                if (Interlocked.Increment(ref active) != 1)
                    Interlocked.Exchange(ref overlap, 1);
                try
                {
                    Thread.Sleep(12);
                    Interlocked.Increment(ref completed);
                }
                finally { Interlocked.Decrement(ref active); }
            });
        })).ToArray();
        await Task.WhenAll(workers);
        Assert(overlap == 0 && active == 0 && completed == 12,
            "Shell operations overlapped or one was dropped");
    }

    private sealed class RecordingProgress : IProgress<DriveProgress>
    {
        public List<DriveProgress> Items { get; } = [];
        public void Report(DriveProgress value) => Items.Add(value);
    }

    private static JobPlan Plan(IReadOnlyList<DriveSnapshot> drives, IReadOnlyList<string> sources,
        bool format = false, bool copy = false, bool verify = false, bool overwrite = false) =>
        new(drives, sources, format, copy, verify, Eject: false, FileSystem: "exFAT",
            VolumeLabel: "PROTEST", OverwriteExisting: overwrite);

    private static void Assert(bool condition, string error)
    {
        if (!condition) throw new Exception(error);
    }

    private static async Task ExpectThrows<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name} was not thrown");
    }

    private sealed class SkipException(string why) : Exception(why) { }

    private sealed class Rig : IDisposable
    {
        private readonly Dictionary<string, string> _roots = new(StringComparer.OrdinalIgnoreCase);
        public string BasePath { get; } = Path.Combine(Path.GetTempPath(), "MultiMatterPro-Tests-" + Guid.NewGuid().ToString("N"));
        public FakeStorage Storage { get; }
        public BatchJobRunner Runner { get; }

        public Rig()
        {
            Directory.CreateDirectory(BasePath);
            Storage = new FakeStorage(_roots);
            Runner = new BatchJobRunner(Storage, d => _roots[d.Letter]);
        }
        public DriveSnapshot AddTarget(string letter)
        {
            var root = Path.Combine(BasePath, "simulated-" + letter);
            Directory.CreateDirectory(root);
            _roots.Add(letter, root);
            return new DriveSnapshot(letter, letter + "-volume", 100_000_000_000, letter[0],
                4096, 100_000_000_000, letter + "-simulated", "Temporary test directory");
        }
        public string Root(DriveSnapshot drive) => _roots[drive.Letter];
        public string WriteSource(string name, byte[] bytes)
        {
            var folder = Path.Combine(BasePath, "source");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }
        public string AddSourceFolder(string name)
        {
            var folder = Path.Combine(BasePath, "source", name);
            Directory.CreateDirectory(folder);
            return folder;
        }
        public void Dispose()
        {
            try { Directory.Delete(BasePath, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private sealed class FakeStorage(Dictionary<string, string> roots) : IRemovableStorage
    {
        private readonly ConcurrentDictionary<string, int> _calls = new(StringComparer.OrdinalIgnoreCase);
        public Action<DriveSnapshot, int>? OnRevalidate;
        public int Formats;
        public int Ejections;
        public bool VetoEject;
        public int FormatDelayMs;
        public int ActiveFormats;
        public int PeakFormats;
        public Task<DriveSnapshot> RevalidateAsync(DriveSnapshot expected, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var call = _calls.AddOrUpdate(expected.Letter, 1, (_, current) => current + 1);
            OnRevalidate?.Invoke(expected, call);
            return Task.FromResult(expected);
        }
        public async Task<DriveSnapshot> FormatAsync(DriveSnapshot expected, string fileSystem, string label, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var active = Interlocked.Increment(ref ActiveFormats);
            try
            {
                while (true)
                {
                    int observed = Volatile.Read(ref PeakFormats);
                    if (active <= observed || Interlocked.CompareExchange(ref PeakFormats, active, observed) == observed) break;
                }
                if (FormatDelayMs > 0) await Task.Delay(FormatDelayMs, ct);
                ct.ThrowIfCancellationRequested();
                Interlocked.Increment(ref Formats);
                var root = roots[expected.Letter];
                foreach (var file in Directory.EnumerateFiles(root)) File.Delete(file);
                foreach (var folder in Directory.EnumerateDirectories(root)) Directory.Delete(folder, recursive: true);
                return expected;
            }
            finally { Interlocked.Decrement(ref ActiveFormats); }
        }
        public Task EjectAsync(DriveSnapshot expected, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Interlocked.Increment(ref Ejections);
            if (VetoEject) throw new IOException("Simulated PnP veto: device busy");
            return Task.CompletedTask;
        }
    }
}
