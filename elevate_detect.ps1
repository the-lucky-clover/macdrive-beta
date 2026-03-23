param(
    [string]$OutPath
)
Set-StrictMode -Version Latest
Set-Location -LiteralPath (Split-Path -Path $MyInvocation.MyCommand.Path -Parent)
. .\MacDisk.ps1
$mac = Get-MacDisks
if ($mac -and $mac.Count -gt 0) {
    $json = $mac | Select-Object DeviceID,Model,SizeGB,FileSystem,DevicePath,PartitionName,PartitionOffset,SerialNumber,InterfaceType | ConvertTo-Json -Depth 4
    Set-Content -Path $OutPath -Value $json -Encoding UTF8
} else {
    Set-Content -Path $OutPath -Value "NO_MAC_DISKS_FOUND" -Encoding UTF8
}
