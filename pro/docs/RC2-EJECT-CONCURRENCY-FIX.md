# RC2 fix: COM RCW errors under concurrent safe eject

Observed in installed RC1 on 16 Nov 2026: all six drives copied and verified;
three Windows Shell eject stages failed with InvalidComObjectException / RPC_E_DISCONNECTED.

Root-cause hypothesis supported by source review: Shell.Application and related
objects can be shared/managed via RCWs; explicit Marshal.ReleaseComObject while
other callers use COM wrappers is unsafe (Microsoft documents this issue).

Code change: serialized all in-process Shell probes and eject/confirmation
sequences using SerializedShellOperations; remove explicit RCW releases. Existing
STA invocation and strict drive identity checks retained. Concurrent data
operations remain uncapped; only the final Windows Shell operation is exclusive.

Regression: 27th simulated test verifies serialization of 12 operations. This
is not a Windows COM hardware test. Must install and test signed MSIX again.

https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.marshal.releasecomobject
