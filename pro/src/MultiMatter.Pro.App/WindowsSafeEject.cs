using System.IO;
using System.Management;
using MultiMatter.Pro.Core;
using USBFormatter;

namespace MultiMatter.Pro.App;

/// <summary>
/// PREVIEW: invokes the exact "Eject" context-menu verb exposed by Windows for a
/// selected removable DRIVE LETTER. This is the same action available from File
/// Explorer for USB and supported internal SD/microSD readers. No parent device,
/// controller or USB hub is ever targeted directly.
///
/// COM InvokeVerb/DoIt has no completion result. Success is recorded ONLY when the
/// original volume is no longer mounted and no longer ready. Otherwise the stage
/// fails with an explicit unconfirmed-removal status, never a false success.
/// </summary>
internal static class WindowsSafeEject
{
    private const int EjectConfirmMilliseconds = 10000;
    private const int PollIntervalMilliseconds = 400;

    // Shell COM objects/RCWs can be shared by the runtime. All Shell verb probes
    // and removals are exclusive; media transfers remain fully concurrent.
    private static readonly SerializedShellOperations ShellOperations = new();

    /// <summary>Read-only capability probe. Does not invoke eject or touch drive data.</summary>
    public static string? UnsupportedReason(DriveSnapshot expected)
    {
        var reason = SafeEjectPolicy.UnsupportedReason(expected);
        if (reason is not null) return reason;
        try
        {
            return ShellOperations.Run(() => RunSta(() => GetExactEjectVerb(expected.Letter, invoke: false)));
        }
        catch (Exception ex)
        {
            return "Could not inspect Windows Eject command: " + ex.Message;
        }
    }

    public static void Eject(DriveSnapshot expected, CancellationToken ct)
        => ShellOperations.Run(() => EjectExclusively(expected, ct));

    // Invoked under the same exclusive gate as UnsupportedReason. Only ONE
    // Shell eject sequence is active at a time, including Windows confirmation.
    private static void EjectExclusively(DriveSnapshot expected, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var reason = SafeEjectPolicy.UnsupportedReason(expected);
        if (reason is not null) throw new NotSupportedException(reason);

        // Match BOTH partition and device identities. Never eject a reused letter.
        ValidateOriginalVolume(expected);
        EnsureSinglePartition(expected);
        ct.ThrowIfCancellationRequested();

        // Probe again, AFTER identity checks but before invoking the verb. COM must
        // run in an STA thread, because background batch tasks run in MTA.
        var availability = RunSta(() => GetExactEjectVerb(expected.Letter, invoke: false));
        if (availability is not null) throw new NotSupportedException(availability);

        ValidateOriginalVolume(expected);
        EnsureSinglePartition(expected);
        ct.ThrowIfCancellationRequested();
        var invokeResult = RunSta(() => GetExactEjectVerb(expected.Letter, invoke: true));
        if (invokeResult is not null) throw new IOException(invokeResult);

        // COM returns void, even if another application vetoes eject. Observe the
        // drive after the Shell operation; do not infer success merely from DoIt().
        // Once the request is dispatched, cancellation must not hide its outcome.
        var deadline = DateTime.UtcNow.AddMilliseconds(EjectConfirmMilliseconds);
        do
        {
            if (OriginalVolumeIsGone(expected)) return;
            Thread.Sleep(PollIntervalMilliseconds);
        } while (DateTime.UtcNow < deadline);

        throw new IOException(
            $"Windows Eject was requested for {expected.Letter}:, but the volume is still accessible " +
            "or its removal could not be confirmed. Windows may have refused it because a file is open. " +
            "Close programs using the device and use File Explorer Eject if necessary. Do not remove it yet.");
    }

    private static void ValidateOriginalVolume(DriveSnapshot expected)
    {
        var matches = Storage.Find().Where(x =>
            x.Letter.Equals(expected.Letter, StringComparison.OrdinalIgnoreCase) &&
            x.Identity == expected.Identity && x.Bytes == expected.CapacityBytes &&
            x.DiskIndex == expected.DiskIndex && x.DiskPnpId == expected.DiskPnpId &&
            x.PartitionOffset == expected.PartitionOffset && x.PartitionBytes == expected.PartitionBytes).ToArray();
        if (matches.Length != 1)
            throw new IOException($"Drive {expected.Letter}: changed or disappeared before eject. No eject was requested.");
    }

    private static void EnsureSinglePartition(DriveSnapshot expected)
    {
        var partitions = new List<(ulong Offset, ulong Size)>();
        using var query = new ManagementObjectSearcher(@"\\.\root\Microsoft\Windows\Storage",
            "SELECT DiskNumber, Offset, Size FROM MSFT_Partition");
        using var result = query.Get();
        foreach (ManagementObject partition in result)
        {
            using (partition)
            {
                if (Convert.ToInt32(partition["DiskNumber"]) == expected.DiskIndex)
                    partitions.Add((Convert.ToUInt64(partition["Offset"]), Convert.ToUInt64(partition["Size"])));
            }
        }
        if (partitions.Count != 1 || partitions[0].Offset != expected.PartitionOffset ||
            partitions[0].Size != expected.PartitionBytes)
            throw new IOException("Windows Eject blocked: multiple or changed partitions exist on this disk. " +
                "Ejecting might affect another unselected volume.");
    }

    private static bool OriginalVolumeIsGone(DriveSnapshot expected)
    {
        bool ready;
        try { ready = new DriveInfo(expected.Root).IsReady; }
        catch (IOException) { ready = false; }
        catch (UnauthorizedAccessException) { return false; }

        bool stillMounted;
        try
        {
            var drives = Storage.Find();
            // Another volume appearing under the same letter is ambiguous, not
            // evidence of a successful eject of the original selected volume.
            if (drives.Any(x => x.Letter.Equals(expected.Letter, StringComparison.OrdinalIgnoreCase) &&
                x.Identity != expected.Identity)) return false;
            stillMounted = drives.Any(x => x.Letter.Equals(expected.Letter, StringComparison.OrdinalIgnoreCase)
                && x.Identity == expected.Identity);
        }
        catch (Exception) { return false; } // WMI failure cannot confirm eject.
        return SafeEjectPolicy.IsRemovalObserved(stillMounted, ready);
    }

    /// <summary>
    /// Returns null when Eject exists (probe), or when the action was requested
    /// (invoke). A successful return from invoking does NOT confirm ejection.
    /// </summary>
    private static string? GetExactEjectVerb(string letter, bool invoke)
    {
        // Keep all local COM references alive for the complete method and let
        // normal CLR ownership release RCWs later. Explicit ReleaseComObject is
        // unsafe here: Shell objects can share RCWs with other callers and the
        // Shell Eject verb may still be running when DoIt() returns.
        var shellType = Type.GetTypeFromProgID("Shell.Application")
            ?? throw new InvalidOperationException("Windows Shell.Application is unavailable.");
        object shell = Activator.CreateInstance(shellType)
            ?? throw new InvalidOperationException("Could not create the Windows Shell object.");
        object? folder = ((dynamic)shell).NameSpace(17); // ssfDRIVES / This PC
        if (folder is null) return "Windows This PC shell folder is unavailable.";
        object? item = ((dynamic)folder).ParseName(letter + ":");
        if (item is null) return $"Drive {letter}: cannot be found in File Explorer.";
        object? verbs = ((dynamic)item).Verbs();
        if (verbs is null) return "Windows did not expose any drive actions.";

        var count = Convert.ToInt32(((dynamic)verbs).Count);
        for (int i = 0; i < count; i++)
        {
            object? verb = ((dynamic)verbs).Item(i);
            if (verb is null) continue;
            var name = Convert.ToString(((dynamic)verb).Name);
            if (!SafeEjectPolicy.IsEjectVerb(name)) continue;
            if (invoke) ((dynamic)verb).DoIt();
            return null;
        }
        return $"Windows does not currently expose an Eject action for {letter}: (may be in use or unsupported).";
    }

    private static T RunSta<T>(Func<T> action)
    {
        T? value = default;
        Exception? error = null;
        using var completed = new ManualResetEventSlim();
        var worker = new Thread(() =>
        {
            try { value = action(); }
            catch (Exception ex) { error = ex; }
            finally { completed.Set(); }
        }) { Name = "Multi-Matter Pro Windows Shell Eject", IsBackground = true };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        completed.Wait();
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        return value!;
    }

}
