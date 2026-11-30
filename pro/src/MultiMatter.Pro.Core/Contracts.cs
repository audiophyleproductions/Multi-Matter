namespace MultiMatter.Pro.Core;

public enum JobStage { Queued, Preflight, Formatting, Copying, Verifying, Ejecting, Completed, Failed, Cancelled }

/// <summary>The volume identity is captured before a job. Never rely on a drive letter alone.</summary>
public sealed record DriveSnapshot(
    string Letter, string Identity, ulong CapacityBytes, int DiskIndex,
    ulong PartitionOffset, ulong PartitionBytes, string DiskPnpId, string Description)
{
    public string Root => Letter + @":\";
}

public sealed record JobPlan(
    IReadOnlyList<DriveSnapshot> Targets,
    IReadOnlyList<string> SourcePaths,
    bool Format, bool Copy, bool Verify, bool Eject,
    string FileSystem = "exFAT", string VolumeLabel = "",
    bool OverwriteExisting = false)
{
    public void Validate()
    {
        if (Targets.Count == 0) throw new ArgumentException("Select at least one target drive.");
        if (!Format && !Copy && !Verify && !Eject)
            throw new ArgumentException("Select at least one operation.");
        if (Eject && !Format && !Copy && !Verify)
            throw new ArgumentException("Eject-only is not enabled in Phase 1.");
        if ((Copy || Verify) && SourcePaths.Count == 0)
            throw new ArgumentException("Choose source files or folders for copying/verification.");
        if (Format && Verify && !Copy)
            throw new ArgumentException("You cannot verify files immediately after erasing a drive without copying them.");
        if (Targets.Select(t => t.Identity).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Targets.Count)
            throw new ArgumentException("Duplicate removable volume selections are not allowed.");
        if (Targets.GroupBy(t => t.DiskIndex).Any(group => group.Count() > 1))
            throw new ArgumentException("Multiple partitions on the same physical disk cannot be processed in a single batch.");
        if (Targets.Any(t => t.Letter.Length != 1 || !char.IsLetter(t.Letter[0])))
            throw new ArgumentException("Invalid target drive letter.");
        if (Format && FileSystem is not ("exFAT" or "FAT32" or "NTFS"))
            throw new ArgumentException("Choose a supported file system.");
        if (Format && (VolumeLabel.Length > (FileSystem == "FAT32" ? 11 : FileSystem == "exFAT" ? 15 : 32)
            || VolumeLabel.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0
            || VolumeLabel.Any(char.IsControl)
            || VolumeLabel.EndsWith('.')))
            throw new ArgumentException("Invalid volume label.");
    }
}

public sealed record SourceFile(string SourcePath, string RelativePath, long Length,
    DateTime LastWriteUtc, string Sha256);

public sealed record SourceManifest(IReadOnlyList<SourceFile> Files, long TotalBytes);

public sealed record DriveProgress(string DriveLetter, JobStage Stage,
    double? StagePercent, long CompletedBytes, long TotalBytes, string Detail,
    double? BytesPerSecond = null, TimeSpan? EstimatedRemaining = null,
    int CompletedFiles = 0, int TotalFiles = 0);

public sealed record StageOutcome(JobStage Stage, bool Success, string Description,
    long BytesProcessed = 0, int FilesProcessed = 0, double DurationSeconds = 0);

/// <summary>One file finished in one transfer or verification stage. Paths are relative to the media root.</summary>
public sealed record FileOutcome(string RelativePath, JobStage Stage, long Bytes,
    string Sha256, bool Success, string Detail);

public sealed record DriveResult(string DriveLetter, bool Success, bool Ejected,
    IReadOnlyList<StageOutcome> Stages, string? Error, DateTimeOffset Started,
    DateTimeOffset Finished, IReadOnlyList<FileOutcome>? Files = null)
{
    public int FilesCopied => Files?.Count(x => x.Success && x.Stage == JobStage.Copying) ?? 0;
    public int FilesVerified => Files?.Count(x => x.Success && x.Stage == JobStage.Verifying) ?? 0;
    public long BytesCopied => Files?.Where(x => x.Success && x.Stage == JobStage.Copying).Sum(x => x.Bytes) ?? 0;
    public long BytesVerified => Files?.Where(x => x.Success && x.Stage == JobStage.Verifying).Sum(x => x.Bytes) ?? 0;
    public bool Cancelled => Stages.Any(x => x.Stage == JobStage.Cancelled);
}

public sealed record JobSummary(bool Format, bool Copy, bool Verify, bool Eject,
    string FileSystem, string VolumeLabel, bool OverwriteExisting,
    int SelectedDriveCount, int SourceFileCount, long SourceBytes);

public sealed record BatchResult(Guid JobId, DateTimeOffset Started,
    DateTimeOffset Finished, IReadOnlyList<DriveResult> Drives,
    JobSummary? Configuration = null)
{
    public int Succeeded => Drives.Count(x => x.Success);
    public int Failed => Drives.Count - Succeeded;
}

public interface IRemovableStorage
{
    /// <summary>Revalidate against disk/partition/volume identity; throw when changed.</summary>
    Task<DriveSnapshot> RevalidateAsync(DriveSnapshot expected, CancellationToken ct);
    /// <summary>Perform the existing Windows formatting operation; reacquire a post-format snapshot.</summary>
    Task<DriveSnapshot> FormatAsync(DriveSnapshot expected, string fileSystem, string label, CancellationToken ct);
    /// <summary>Only returns when Windows confirms safe removal; otherwise throw.</summary>
    Task EjectAsync(DriveSnapshot expected, CancellationToken ct);
}
