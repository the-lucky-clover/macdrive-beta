# Helper: detect_mac_disks.ps1
Set-StrictMode -Version Latest
Set-Location -LiteralPath (Split-Path -Path $MyInvocation.MyCommand.Path -Parent)
. .\MacDisk.ps1
$mac = Get-MacDisks
if ($mac -and $mac.Count -gt 0) {
    $mac | Select-Object DeviceID,Model,SizeGB,FileSystem,DevicePath,PartitionName,PartitionOffset,SerialNumber,InterfaceType | ConvertTo-Json -Depth 4
} else {
    Write-Output "NO_MAC_DISKS_FOUND"
}
