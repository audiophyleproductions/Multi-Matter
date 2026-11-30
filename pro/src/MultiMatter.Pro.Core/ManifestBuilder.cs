using System.Security.Cryptography;

namespace MultiMatter.Pro.Core;

public static class ManifestBuilder
{
    public static async Task<SourceManifest> CreateAsync(
        IReadOnlyList<string> selectedPaths, CancellationToken ct,
        IProgress<string>? status = null, long? maxSingleFileBytes = null)
    {
        var entries = new List<(string Absolute, string Relative)>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in selectedPaths)
        {
            ct.ThrowIfCancellationRequested();
            var path = Path.GetFullPath(raw);
            if (File.Exists(path))
            {
                GuardNoReparse(path);
                Add(path, Path.GetFileName(path));
            }
            else if (Directory.Exists(path))
            {
                GuardNoReparse(path);
                var parent = Directory.GetParent(path);
                if (parent is null) throw new InvalidOperationException("Selecting a drive root as a source is not supported; choose its folders or files.");
                var folder = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
                foreach (var file in EnumerateOrdinaryFiles(path, ct))
                {
                    var relative = Path.Combine(folder, Path.GetRelativePath(path, file));
                    Add(file, relative);
                }
            }
            else throw new FileNotFoundException("A selected source no longer exists.", path);
        }
        if (entries.Count == 0) throw new InvalidOperationException("The selected sources do not contain any files.");

        // Check every file against any per-file limit before hashing a potentially
        // massive payload. Critical when FAT32 is selected for a combined job.
        if (maxSingleFileBytes.HasValue)
        {
            foreach (var (absolute, relative) in entries)
            {
                ct.ThrowIfCancellationRequested();
                var length = new FileInfo(absolute).Length;
                if (length > maxSingleFileBytes.Value)
                    throw new IOException($"Source file {relative} is too large for the selected destination file system ({length:N0} bytes; maximum {maxSingleFileBytes:N0}). No formatting was started.");
            }
        }

        var files = new List<SourceFile>(entries.Count);
        long total = 0;
        foreach (var (absolute, relative) in entries.OrderBy(x => x.Relative, StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            status?.Report("Hashing source: " + relative);
            var before = new FileInfo(absolute);
            var size = before.Length;
            if (maxSingleFileBytes.HasValue && size > maxSingleFileBytes.Value)
                throw new IOException($"Source file {relative} is too large for the selected destination file system ({size:N0} bytes; maximum {maxSingleFileBytes:N0}). No formatting was started.");
            var stamp = before.LastWriteTimeUtc;
            await using var stream = new FileStream(absolute, FileMode.Open, FileAccess.Read,
                FileShare.Read, 1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
            var after = new FileInfo(absolute);
            if (after.Length != size || after.LastWriteTimeUtc != stamp)
                throw new IOException("Source changed while being hashed: " + absolute);
            total = checked(total + size);
            files.Add(new SourceFile(absolute, relative, size, stamp, hash));
        }
        return new SourceManifest(files, total);

        void Add(string absolute, string relative)
        {
            if (Path.IsPathRooted(relative) || relative.Split(Path.DirectorySeparatorChar)
                .Any(s => s is "." or ".." or ""))
                throw new InvalidOperationException("Unsafe relative path: " + relative);
            if (!names.Add(relative))
                throw new InvalidOperationException("Two selected sources would overwrite the same destination: " + relative);
            entries.Add((absolute, relative));
        }
    }

    private static IEnumerable<string> EnumerateOrdinaryFiles(string folder, CancellationToken ct)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(folder).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            GuardNoReparse(entry);
            if (Directory.Exists(entry))
            {
                foreach (var child in EnumerateOrdinaryFiles(entry, ct)) yield return child;
            }
            else if (File.Exists(entry)) yield return entry;
        }
    }

    private static void GuardNoReparse(string path)
    {
        // A normal file located THROUGH a junction is just as dangerous as a
        // symlinked file. Check ancestors as well as the selected entry itself.
        var current = Path.GetFullPath(path);
        while (true)
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Links, junctions and reparse points are excluded for safety: " + current);
            var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(current));
            if (parent is null || parent.Equals(current, StringComparison.OrdinalIgnoreCase)) break;
            current = parent;
        }
    }
}
