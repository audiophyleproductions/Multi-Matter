namespace MultiMatter.Pro.Core;

/// <summary>
/// Shell eject works on a concrete Windows removable VOLUME (drive letter), not by
/// guessing the parent bus/controller. The Windows adapter must revalidate the
/// physical volume, ensure it is the disk's only partition, and check that the
/// Shell actually exposes its Eject command before asking Windows to remove it.
/// This is eligibility screening, not proof of a successful removal.
/// </summary>
public static class SafeEjectPolicy
{
    public static string? UnsupportedReason(DriveSnapshot device)
    {
        if (device.Letter.Length != 1 || device.Letter[0] is < 'A' or > 'Z')
            return "Not a valid uppercase drive letter.";
        if (device.DiskIndex < 0 || device.PartitionBytes == 0 ||
            string.IsNullOrWhiteSpace(device.Identity) ||
            string.IsNullOrWhiteSpace(device.DiskPnpId))
            return "Windows did not expose enough physical-media identity information to safely track this device.";
        return null;
    }

    /// <summary>Display names of Shell verbs may contain accelerator ampersands.</summary>
    public static bool IsEjectVerb(string? label) =>
        string.Equals(label?.Replace("&", "").Trim(), "Eject", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Only a formerly mounted target becoming inaccessible proves that an Eject
    /// request took effect. An empty COM return or changed drive letter is not proof.
    /// </summary>
    public static bool IsRemovalObserved(bool stillMounted, bool stillReady) =>
        !stillMounted && !stillReady;
}
