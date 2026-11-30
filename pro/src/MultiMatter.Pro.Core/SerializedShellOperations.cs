namespace MultiMatter.Pro.Core;

/// <summary>
/// Serialises only Windows Shell operations (capability probes and safe eject).
/// The BatchJobRunner retains unlimited concurrent per-drive format/copy/verify
/// pipelines; Shell COM removal requests must not overlap within this process.
/// </summary>
public sealed class SerializedShellOperations
{
    private readonly object _gate = new();

    public T Run<T>(Func<T> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_gate) return operation();
    }

    public void Run(Action operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_gate) operation();
    }
}
