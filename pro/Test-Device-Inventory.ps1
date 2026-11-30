# READ-ONLY hardware inventory for Phase 1 validation. Does NOT eject or format.
$ErrorActionPreference = 'Stop'
Write-Host 'Multi-Matter Pro — read-only removable-media and Eject inventory' -ForegroundColor Cyan
$shell = New-Object -ComObject Shell.Application
$root = $shell.Namespace(17)
foreach ($drive in Get-CimInstance Win32_LogicalDisk | Where-Object DriveType -eq 2) {
    $item = $root.ParseName($drive.DeviceID)
    $verbs = if ($null -ne $item) { @($item.Verbs() | ForEach-Object { $_.Name -replace '&', '' }) } else { @() }
    $eject = @($verbs | Where-Object { $_.Trim() -eq 'Eject' }).Count -gt 0
    Write-Host ("{0} | {1} | {2:N1} GB | Eject verb: {3}" -f $drive.DeviceID, $drive.VolumeName, ($drive.Size / 1GB), $eject)
}
Write-Host 'No changes were made to any device.' -ForegroundColor Green
