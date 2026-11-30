using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;

namespace MultiMatter.Pro.Core;

/// <summary>
/// Independently runs format, copy, verify and eject stages.
/// One drive's failure does not cancel other drives. Device operations remain hardware-test gated.
/// </summary>
public sealed class BatchJobRunner
{
    private const int BufferSize = 1024 * 1024;
    private const long Fat32MaximumFileBytes = uint.MaxValue;
    private readonly IRemovableStorage _storage;
    private readonly Func<DriveSnapshot, string> _rootResolver;

    public BatchJobRunner(IRemovableStorage storage) : this(storage, d => d.Root) { }

    // Testing hook: only the test assembly can map simulated drives to temporary directories.
    // Production always uses the real drive root from WindowsStorageAdapter.
    internal BatchJobRunner(IRemovableStorage storage, Func<DriveSnapshot, string> rootResolver)
    {
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _rootResolver = rootResolver ?? throw new ArgumentNullException(nameof(rootResolver));
    }

    private string RootOf(DriveSnapshot drive)
    {
        var root = Path.GetFullPath(_rootResolver(drive));
        return Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
    }

    public async Task<BatchResult> RunAsync(JobPlan plan,
        IProgress<DriveProgress>? progress = null, CancellationToken ct = default)
    {
        plan.Validate();
        var jobId = Guid.NewGuid();
        var started = DateTimeOffset.UtcNow;
        SourceManifest? manifest = null;

        // Refuse sources on target media BEFORE hashing any sources or formatting.
        // This applies to both selected individual files and selected folders.
        if (plan.Copy || plan.Verify)
        {
            foreach (var target in plan.Targets)
            {
                var root = RootOf(target);
                if (plan.SourcePaths.Any(source => Path.GetFullPath(source).StartsWith(
                    root, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException($"A source resides on selected target {target.Letter}:. Move sources off the destination first.");
            }
            manifest = await ManifestBuilder.CreateAsync(plan.SourcePaths, ct,
                status: new Progress<string>(message => progress?.Report(new DriveProgress(
                    "*", JobStage.Preflight, null, 0, 0, message))),
                maxSingleFileBytes: plan.Format && plan.FileSystem == "FAT32"
                    ? Fat32MaximumFileBytes : null);
            foreach (var target in plan.Targets)
            {
                var root = RootOf(target);
                if (manifest.Files.Any(file => Path.GetFullPath(file.SourcePath).StartsWith(
                    root, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException($"A selected source resides on target {target.Letter}:.");
            }

            if (plan.Format && plan.FileSystem == "FAT32" &&
                manifest.Files.Any(f => f.Length > Fat32MaximumFileBytes))
                throw new InvalidOperationException(
                    "The source contains a file larger than FAT32's maximum of 4,294,967,295 bytes. Choose exFAT or NTFS. No formatting was started.");
        }

        foreach (var target in plan.Targets)
            await _storage.RevalidateAsync(target, ct);

        // Start an independent asynchronous pipeline for every selected volume.
        // There is intentionally NO application-imposed concurrency cap or queue.
        // The OS, controllers, hubs and physical bandwidth determine throughput.
        // Each drive still has its own error boundary, cancellation and result.
        var tasks = plan.Targets
            .Select(drive => ExecuteDriveAsync(drive, plan, manifest, progress, ct))
            .ToArray();

        var completed = await Task.WhenAll(tasks);
        return new BatchResult(jobId, started, DateTimeOffset.UtcNow, completed,
            new JobSummary(plan.Format, plan.Copy, plan.Verify, plan.Eject,
                plan.FileSystem, plan.VolumeLabel, plan.OverwriteExisting,
                plan.Targets.Count, manifest?.Files.Count ?? 0, manifest?.TotalBytes ?? 0));
    }

    private async Task<DriveResult> ExecuteDriveAsync(DriveSnapshot original, JobPlan plan,
        SourceManifest? manifest, IProgress<DriveProgress>? progress, CancellationToken ct)
    {
        var began = DateTimeOffset.UtcNow;
        var stages = new List<StageOutcome>();
        var files = new List<FileOutcome>();
        DriveSnapshot active = original;
        bool ejected = false;
        JobStage current = JobStage.Preflight;
        try
        {
            ct.ThrowIfCancellationRequested();
            Report(JobStage.Preflight, null, 0, 0, "Rechecking target identity");
            active = await _storage.RevalidateAsync(active, ct);
            if (plan.Format)
            {
                // A target that cannot hold the payload must NEVER be erased first.
                if (manifest is not null && (ulong)manifest.TotalBytes > active.PartitionBytes)
                    throw new IOException($"{active.Letter}: source payload exceeds partition capacity. Drive was not formatted.");
                if (plan.FileSystem == "FAT32" && active.PartitionBytes > 32UL * 1024 * 1024 * 1024)
                    throw new IOException($"{active.Letter}: Windows FAT32 formatting is not supported on this >32 GiB partition. Drive was not formatted.");
                current = JobStage.Formatting;
                var formatTimer = Stopwatch.StartNew();
                Report(current, null, 0, 0, "Formatting with Windows storage provider");
                // Platform storage provider does not expose trustworthy byte-level
                // formatting progress; UI must display an indeterminate indicator.
                active = await _storage.FormatAsync(active, plan.FileSystem, plan.VolumeLabel, ct);
                ct.ThrowIfCancellationRequested();
                stages.Add(new StageOutcome(current, true, "Format completed", DurationSeconds: formatTimer.Elapsed.TotalSeconds));
            }
            if (plan.Copy)
            {
                current = JobStage.Copying;
                var copyTimer = Stopwatch.StartNew();
                active = await _storage.RevalidateAsync(active, ct);
                await PreflightDestinationAsync(active, manifest!, plan.OverwriteExisting, ct);
                var count = await CopyFilesAsync(active, manifest!, plan.OverwriteExisting, files, progress, ct);
                stages.Add(new StageOutcome(current, true, "Files copied", count,
                    manifest!.Files.Count, copyTimer.Elapsed.TotalSeconds));
            }
            if (plan.Verify)
            {
                current = JobStage.Verifying;
                var verifyTimer = Stopwatch.StartNew();
                active = await _storage.RevalidateAsync(active, ct);
                var count = await VerifyFilesAsync(active, manifest!, files, progress, ct);
                stages.Add(new StageOutcome(current, true, "SHA-256 matched for every file", count,
                    manifest!.Files.Count, verifyTimer.Elapsed.TotalSeconds));
            }
            if (plan.Eject)
            {
                current = JobStage.Ejecting;
                var ejectTimer = Stopwatch.StartNew();
                active = await _storage.RevalidateAsync(active, ct);
                Report(current, null, 0, 0, "Requesting safe removal from Windows");
                await _storage.EjectAsync(active, ct);
                ejected = true;
                stages.Add(new StageOutcome(current, true, "Windows confirmed removal", DurationSeconds: ejectTimer.Elapsed.TotalSeconds));
            }
            Report(JobStage.Completed, 100, 0, 0, "All requested stages completed");
            return new DriveResult(original.Letter, true, ejected, stages, null, began, DateTimeOffset.UtcNow, files);
        }
        catch (OperationCanceledException)
        {
            stages.Add(new StageOutcome(JobStage.Cancelled, false, $"Cancelled during {current}"));
            Report(JobStage.Cancelled, null, 0, 0, "Cancelled; partial copy is cleaned up when possible");
            return new DriveResult(original.Letter, false, false, stages, "Cancelled", began, DateTimeOffset.UtcNow, files);
        }
        catch (Exception ex)
        {
            stages.Add(new StageOutcome(current, false, ex.Message));
            Report(JobStage.Failed, null, 0, 0, ex.Message);
            return new DriveResult(original.Letter, false, false, stages, ex.ToString(), began, DateTimeOffset.UtcNow, files);
        }

        void Report(JobStage stage, double? pct, long done, long total, string detail)
            => progress?.Report(new DriveProgress(original.Letter, stage, pct, done, total, detail));
    }

    private Task PreflightDestinationAsync(DriveSnapshot drive,
        SourceManifest manifest, bool overwrite, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var root = RootOf(drive);
        var info = new DriveInfo(root);
        if (!info.IsReady) throw new IOException($"{drive.Letter}: is not ready.");
        if (string.Equals(info.DriveFormat, "FAT32", StringComparison.OrdinalIgnoreCase) &&
            manifest.Files.Any(f => f.Length > Fat32MaximumFileBytes))
            throw new IOException($"{drive.Letter}: FAT32 cannot hold files larger than 4 GiB minus one byte.");
        // Existing files cannot simply be subtracted: the old version must remain
        // intact while the new file is written to a temporary file on the same volume.
        // This conservative calculation avoids destructive partial overwrites.
        if (info.AvailableFreeSpace < manifest.TotalBytes)
            throw new IOException($"{drive.Letter}: insufficient temporary free space. Need {manifest.TotalBytes:N0} bytes, have {info.AvailableFreeSpace:N0} bytes.");
        foreach (var file in manifest.Files)
        {
            ct.ThrowIfCancellationRequested();
            var output = DestinationPath(drive, file.RelativePath);
            if (Directory.Exists(output))
                throw new IOException("Destination path is a directory: " + output);
            if (!overwrite && File.Exists(output))
                throw new IOException("Existing destination file would be overwritten: " + output);
            GuardExistingDestinationAncestors(drive, output);
            GuardDestinationFile(output);
        }
        return Task.CompletedTask;
    }

    private async Task<long> CopyFilesAsync(DriveSnapshot drive,
        SourceManifest manifest, bool overwrite, List<FileOutcome> files,
        IProgress<DriveProgress>? progress, CancellationToken ct)
    {
        long completed = 0;
        var total = manifest.TotalBytes;
        var meter = new TransferMeter(drive.Letter, JobStage.Copying, total, manifest.Files.Count, progress);
        var completedFiles = 0;
        foreach (var file in manifest.Files)
        {
            ct.ThrowIfCancellationRequested();
            await _storage.RevalidateAsync(drive, ct);
            EnsureSourceUnchanged(file);
            var destination = DestinationPath(drive, file.RelativePath);
            var folder = Path.GetDirectoryName(destination)!;
            // Guard BEFORE Directory.CreateDirectory, otherwise an existing junction
            // could redirect directory creation outside the selected removable volume.
            GuardExistingDestinationAncestors(drive, destination);
            GuardDestinationFile(destination);
            Directory.CreateDirectory(folder);
            GuardExistingDestinationAncestors(drive, destination);
            var temporary = Path.Combine(folder, ".mmpro-" + Guid.NewGuid().ToString("N") + ".partial");
            try
            {
                await using (var input = new FileStream(file.SourcePath, FileMode.Open, FileAccess.Read,
                    FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
                await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
                    using var actualHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    long bytesReadForFile = 0;
                    try
                    {
                        int read;
                        while ((read = await input.ReadAsync(buffer.AsMemory(0, BufferSize), ct)) != 0)
                        {
                            await output.WriteAsync(buffer.AsMemory(0, read), ct);
                            actualHash.AppendData(buffer, 0, read);
                            bytesReadForFile = checked(bytesReadForFile + read);
                            completed = checked(completed + read);
                            meter.Report(completed, completedFiles, file.RelativePath);
                        }
                        if (bytesReadForFile != file.Length ||
                            !Convert.ToHexString(actualHash.GetHashAndReset()).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("Source content changed during copying: " + file.RelativePath);
                        await output.FlushAsync(ct);
                        output.Flush(flushToDisk: true);
                    }
                    finally { ArrayPool<byte>.Shared.Return(buffer); }
                }
                EnsureSourceUnchanged(file);
                // The temporary file is in the same directory/volume, so rename is
                // atomic at the directory level. It is never a substitute for SHA-256.
                GuardExistingDestinationAncestors(drive, destination);
                GuardDestinationFile(destination);
                // Revalidate immediately before publication: never rename a temp file
                // onto a replaced/remapped destination volume after a disconnect.
                ct.ThrowIfCancellationRequested();
                await _storage.RevalidateAsync(drive, ct);
                GuardExistingDestinationAncestors(drive, destination);
                GuardDestinationFile(destination);
                ct.ThrowIfCancellationRequested();
                File.Move(temporary, destination, overwrite);
                files.Add(new FileOutcome(file.RelativePath, JobStage.Copying, file.Length,
                    file.Sha256, true, "Copied and source stream hash matched"));
                completedFiles++;
                meter.Report(completed, completedFiles, file.RelativePath, force: true);
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); } catch { }
            }
        }
        meter.Report(completed, completedFiles, "Copy completed", force: true);
        return completed;
    }

    private async Task<long> VerifyFilesAsync(DriveSnapshot drive,
        SourceManifest manifest, List<FileOutcome> files,
        IProgress<DriveProgress>? progress, CancellationToken ct)
    {
        long done = 0;
        int completedFiles = 0;
        var meter = new TransferMeter(drive.Letter, JobStage.Verifying,
            manifest.TotalBytes, manifest.Files.Count, progress);
        foreach (var file in manifest.Files)
        {
            ct.ThrowIfCancellationRequested();
            await _storage.RevalidateAsync(drive, ct);
            EnsureSourceUnchanged(file);
            var destination = DestinationPath(drive, file.RelativePath);
            GuardExistingDestinationAncestors(drive, destination);
            GuardDestinationFile(destination);
            var size = new FileInfo(destination).Length;
            if (size != file.Length)
                throw new IOException($"Size mismatch: {file.RelativePath} (expected {file.Length}, found {size}).");
            await using var stream = new FileStream(destination, FileMode.Open, FileAccess.Read,
                FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            try
            {
                int read;
                while ((read = await stream.ReadAsync(buffer.AsMemory(0, BufferSize), ct)) != 0)
                {
                    hash.AppendData(buffer, 0, read);
                    done = checked(done + read);
                    meter.Report(done, completedFiles, file.RelativePath);
                }
                var actual = Convert.ToHexString(hash.GetHashAndReset());
                if (!actual.Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new IOException($"SHA-256 mismatch: {file.RelativePath}. Expected {file.Sha256}, got {actual}.");
                ct.ThrowIfCancellationRequested();
                files.Add(new FileOutcome(file.RelativePath, JobStage.Verifying, file.Length,
                    actual, true, "SHA-256 match"));
                completedFiles++;
                meter.Report(done, completedFiles, file.RelativePath, force: true);
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
        }
        await _storage.RevalidateAsync(drive, ct);
        meter.Report(done, completedFiles, "All hashes matched", force: true);
        return done;
    }

    private static void EnsureSourceUnchanged(SourceFile file)
    {
        var current = new FileInfo(file.SourcePath);
        if (!current.Exists || current.Length != file.Length || current.LastWriteTimeUtc != file.LastWriteUtc)
            throw new IOException("Source changed after manifest creation: " + file.SourcePath);
    }

    private string DestinationPath(DriveSnapshot drive, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) ||
            relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.None)
                .Any(s => s is "" or "." or ".."))
            throw new InvalidOperationException("Unsafe relative destination path: " + relative);
        var root = RootOf(drive);
        var path = Path.GetFullPath(Path.Combine(root, relative));
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unsafe destination path outside selected drive.");
        return path;
    }

    private void GuardExistingDestinationAncestors(DriveSnapshot drive, string file)
    {
        var root = RootOf(drive);
        var parent = Path.GetDirectoryName(file);
        while (parent != null && parent.Length >= root.TrimEnd(Path.DirectorySeparatorChar).Length)
        {
            if (Directory.Exists(parent) &&
                (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Destination contains a link or junction: " + parent);
            if (File.Exists(parent))
                throw new IOException("Destination directory component is a file: " + parent);
            if (parent.TrimEnd(Path.DirectorySeparatorChar).Equals(root.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase)) break;
            parent = Path.GetDirectoryName(parent);
        }
    }

    private static void GuardDestinationFile(string destination)
    {
        if ((File.Exists(destination) || Directory.Exists(destination)) &&
            (File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Destination is a symlink/junction: " + destination);
    }

}
