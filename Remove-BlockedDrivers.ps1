<#
  Removes the Logitech Gaming Software 5.10 kernel drivers that Memory Integrity blocks.
  Everything removed is copied to .\removed-drivers first.
  Touches only: driver packages wmjoyhid.inf, wmvirhid.inf, wmbenum.inf from Logitech, and
  "Logitech Virtual Bus Enumerator" devices created from wmbenum.inf.
  Run with -DryRun to only list what would be removed.
#>
param([switch]$DryRun, [string]$Backup = (Join-Path $PSScriptRoot 'removed-drivers'))
$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'cleanup.log'
function Say($text) { Write-Host $text; if (-not $DryRun) { Add-Content -Path $log -Value ("{0:HH:mm:ss}  {1}" -f (Get-Date), $text) -Encoding UTF8 } }

# Package names (oemNN.inf) differ per PC, so look them up by their original name.
$packages = foreach ($block in ((pnputil.exe /enum-drivers) -join "`n") -split "`n\s*`n") {
    if ($block -match '\b(oem\d+\.inf)\b' ) { $oem = $Matches[1]
        if ($block -match '\b(wmjoyhid|wmvirhid|wmbenum)\.inf\b') { $name = $Matches[1]
            if ($block -match 'Logitech') { [pscustomobject]@{ Oem = $oem; Name = $name } } } }
}
$bus = @(Get-PnpDevice -InstanceId 'ROOT\SYSTEM\*' -ErrorAction SilentlyContinue | Where-Object {
    (Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName 'DEVPKEY_Device_HardwareIds').Data -contains 'root\LogiVirtualBus' })

Say "Blocked driver packages: $(if ($packages) { ($packages | ForEach-Object { "$($_.Name).inf ($($_.Oem))" }) -join ', ' } else { 'none' })"
Say "Broken virtual bus devices: $(if ($bus) { ($bus | ForEach-Object { "$($_.FriendlyName) ($($_.InstanceId))" }) -join ', ' } else { 'none' })"
if ($DryRun) { return }
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole('Administrators')) { throw 'Run this as administrator.' }

New-Item -ItemType Directory -Force $Backup | Out-Null
foreach ($p in $packages) {
    $dir = Join-Path $Backup $p.Name
    if (-not (Test-Path (Join-Path $dir "$($p.Name).inf"))) {
        New-Item -ItemType Directory -Force $dir | Out-Null
        pnputil.exe /export-driver $p.Oem $dir | Out-Null
    }
    if (-not (Test-Path (Join-Path $dir "$($p.Name).inf")) -or -not (Get-ChildItem $dir -Filter *.sys)) { throw "Backup of $($p.Name).inf failed; nothing was removed." }
    Say "Backed up $($p.Name).inf"
}
foreach ($key in 'WmBEnum', 'WmXlCore', 'WmFilter', 'WmHidLo') {
    if (Test-Path "HKLM:\SYSTEM\CurrentControlSet\Services\$key") { reg.exe export "HKLM\SYSTEM\CurrentControlSet\Services\$key" (Join-Path $Backup "service-$key.reg") /y | Out-Null }
}

$restart = $false
foreach ($d in $bus) {
    $out = (pnputil.exe /remove-device $d.InstanceId) -join ' '; if ($LASTEXITCODE -eq 3010) { $restart = $true }
    Say "Remove device $($d.InstanceId): exit $LASTEXITCODE"
}
foreach ($p in $packages) {
    $out = (pnputil.exe /delete-driver $p.Oem /uninstall) -join ' '; if ($LASTEXITCODE -eq 3010) { $restart = $true }
    Say "Remove $($p.Name).inf: exit $LASTEXITCODE $(if ($LASTEXITCODE -notin 0, 3010) { $out })"
}
pnputil.exe /scan-devices | Out-Null
Say "Done.$(if ($restart) { ' Windows asks for a restart to finish.' })"
