using System.IO;
using MultiMatter.Pro.Core;
using USBFormatter;

namespace MultiMatter.Pro.App;

/// <summary>
/// Adapter around the proven Free V1.0.1 WMI detection and formatting implementation.
/// Deliberately preserves Windows DriveType=2 and partition identity checks.
/// </summary>
public sealed class WindowsStorageAdapter : IRemovableStorage
{
    public static Task<IReadOnlyList<DriveSnapshot>> DiscoverAsync()
        => Task.Run<IReadOnlyList<DriveSnapshot>>(() => Storage.Find().Select(Map).ToArray());

    public Task<DriveSnapshot> RevalidateAsync(DriveSnapshot expected, CancellationToken ct)
        => Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            var match = Storage.Find().SingleOrDefault(x => x.Letter == expected.Letter
                && x.Identity == expected.Identity && x.Bytes == expected.CapacityBytes);
            if (match is null) throw new IOException(
                $"{expected.Letter}: device changed or disappeared. Refresh and reselect before retrying.");
            return Map(match);
        }, ct);

    public Task<DriveSnapshot> FormatAsync(DriveSnapshot expected, string fileSystem, string label, CancellationToken ct)
        => Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            var current = Storage.Find().SingleOrDefault(x => x.Letter == expected.Letter
                && x.Identity == expected.Identity && x.Bytes == expected.CapacityBytes);
            if (current is null) throw new IOException("Selected removable drive changed before formatting.");
            Storage.Format(current, fileSystem, label);
            // Formatting can change the Windows volume device ID/identity; refresh it.
            // Accept only the SAME disk, PNP device and partition offset. Do not
            // silently attach a different disk just because Windows reused the letter.
            var matches = Storage.Find().Where(x => x.Letter == expected.Letter
                && x.DiskIndex == expected.DiskIndex
                && x.DiskPnpId == expected.DiskPnpId
                && x.PartitionOffset == expected.PartitionOffset
                && x.PartitionBytes == expected.PartitionBytes).ToArray();
            if (matches.Length != 1) throw new IOException(
                "Format returned, but the same removable volume could not be uniquely reacquired. Copy was stopped.");
            return Map(matches[0]);
        }, ct);

    public Task EjectAsync(DriveSnapshot expected, CancellationToken ct)
        => Task.Run(() => WindowsSafeEject.Eject(expected, ct), ct);

    private static DriveSnapshot Map(UsbVolume x) => new(
        x.Letter, x.Identity, x.Bytes, x.DiskIndex, x.PartitionOffset, x.PartitionBytes, x.DiskPnpId, x.Description);
}
