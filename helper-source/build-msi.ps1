<#
  Builds the driver-free LGS 5.10 installer from Logitech's own LGSInst.msi.

  -Original  LGSInst.msi, unpacked from lgs510_x64.exe
  -Layout    folder with the files to install, in the layout the MSI expects ("Program Files 64\...", "System64\...")
  -WheelJson Logitech's force feedback registration for the wheel, taken from wmjoyhid.inf
  -Out       the MSI to write
#>
param([string]$Original, [string]$Layout, [string]$WheelJson, [string]$Out, [string]$Work)
$ErrorActionPreference = 'Stop'
Copy-Item -LiteralPath $Original -Destination $Out -Force
Set-ItemProperty -LiteralPath $Out -Name IsReadOnly -Value $false

$installer = New-Object -ComObject WindowsInstaller.Installer
function Call($object, $member, $kind, $arguments) {
    if ($null -ne $arguments) {      # COM rejects the wrappers PowerShell puts around values
        $plain = New-Object object[] $arguments.Count
        for ($i = 0; $i -lt $plain.Length; $i++) { $plain[$i] = if ($null -ne $arguments[$i]) { $arguments[$i].PSObject.BaseObject } }
    }
    $object.GetType().InvokeMember($member, $kind, $null, $object, $plain)
}
$db = Call $installer 'OpenDatabase' 'InvokeMethod' @($Out, 1)

function Invoke-Sql([string]$sql, [object[]]$values) {
    $view = Call $db 'OpenView' 'InvokeMethod' @($sql)
    if ($values) {
        $record = Call $installer 'CreateRecord' 'InvokeMethod' @($values.Count)
        for ($i = 0; $i -lt $values.Count; $i++) {
            if ($values[$i] -is [int]) { [void](Call $record 'IntegerData' 'SetProperty' @(($i + 1), $values[$i])) }
            elseif ($null -ne $values[$i]) { [void](Call $record 'StringData' 'SetProperty' @(($i + 1), [string]$values[$i])) }
        }
        [void](Call $view 'Execute' 'InvokeMethod' @($record))
    } else { [void](Call $view 'Execute' 'InvokeMethod' $null) }
    [void](Call $view 'Close' 'InvokeMethod' $null)
}
function Get-Rows([string]$sql, [int]$columns) {
    $view = Call $db 'OpenView' 'InvokeMethod' @($sql); [void](Call $view 'Execute' 'InvokeMethod' $null)
    while ($record = Call $view 'Fetch' 'InvokeMethod' $null) { , @(1..$columns | ForEach-Object { Call $record 'StringData' 'GetProperty' @($_) }) }
    [void](Call $view 'Close' 'InvokeMethod' $null)
}

# --- 1. W2kDAPI.dll is a user-mode library the Profiler needs; it only happens to ship in the driver feature.
Invoke-Sql "DELETE FROM ``FeatureComponents`` WHERE ``Component_``='W2kDAPI_dll_uninst_sr'"
Invoke-Sql "INSERT INTO ``FeatureComponents`` (``Feature_``,``Component_``) VALUES ('Core','W2kDAPI_dll_uninst_sr')"

# --- 2. Leave out the kernel drivers, the wizard that installs them, and the 2010 auto-updater.
$removedFeatures = 'Driver', 'Inf', 'x64', 'x86', 'LU'
$components = @(Get-Rows 'SELECT `Feature_`,`Component_` FROM `FeatureComponents`' 2 | Where-Object { $_[0] -in $removedFeatures } | ForEach-Object { $_[1] })
$files = @(Get-Rows 'SELECT `File`,`Component_` FROM `File`' 2 | Where-Object { $_[1] -in $components } | ForEach-Object { $_[0] })
foreach ($f in $files) { Invoke-Sql "DELETE FROM ``MsiFileHash`` WHERE ``File_``='$f'" }
foreach ($c in $components) {
    foreach ($t in 'File', 'Registry', 'RemoveFile', 'FeatureComponents') { Invoke-Sql "DELETE FROM ``$t`` WHERE ``Component_``='$c'" }
    Invoke-Sql "DELETE FROM ``Component`` WHERE ``Component``='$c'"
}
foreach ($f in $removedFeatures) { Invoke-Sql "DELETE FROM ``Feature`` WHERE ``Feature``='$f'" }
# The W2kDAPI actions go too: they would register the original DLL over the bridge added below.
foreach ($a in 'Launch_WmDrvWiz', 'Register_WmJoyF32', 'Register_WmJoyFrc', 'UnRegister_WmJoyF32', 'UnRegister_WmJoyFrc', 'Register_W2kDAPI', 'UnRegister_W2kDAPI') {
    Invoke-Sql "DELETE FROM ``InstallExecuteSequence`` WHERE ``Action``='$a'"
    Invoke-Sql "DELETE FROM ``CustomAction`` WHERE ``Action``='$a'"
}
"left out $($components.Count) components, $($files.Count) files"

# --- 3. Add what replaces them.
function Add-Component($id, $guid, $directory, [int]$attributes, $keyPath) {
    Invoke-Sql 'INSERT INTO `Component` (`Component`,`ComponentId`,`Directory_`,`Attributes`,`KeyPath`) VALUES (?,?,?,?,?)' @($id, $guid, $directory, $attributes, $keyPath)
    Invoke-Sql "INSERT INTO ``FeatureComponents`` (``Feature_``,``Component_``) VALUES ('Core','$id')"
}
$script:sequence = 10000
function Add-File($key, $component, $name, $path) {
    $item = Get-Item -LiteralPath $path; $v = $item.VersionInfo
    $version = '{0}.{1}.{2}.{3}' -f $v.FileMajorPart, $v.FileMinorPart, $v.FileBuildPart, $v.FilePrivatePart
    $script:sequence++
    Invoke-Sql 'INSERT INTO `File` (`File`,`Component_`,`FileName`,`FileSize`,`Version`,`Language`,`Attributes`,`Sequence`) VALUES (?,?,?,?,?,?,?,?)' @($key, $component, $name, [int]$item.Length, $version, '0', [int]0, [int]$script:sequence)
    "added $($item.Name) $version"
}
$script:registryId = 0
function Add-Registry($key, $name, $value, $component) {      # always HKEY_LOCAL_MACHINE
    $script:registryId++
    Invoke-Sql 'INSERT INTO `Registry` (`Registry`,`Root`,`Key`,`Name`,`Value`,`Component_`) VALUES (?,?,?,?,?,?)' @("mi_reg_$($script:registryId)", [int]2, $key, $name, $value, $component)
}
$x64 = 256; $registryKeyPath = 4
$program = Join-Path $Layout 'Program Files 64\Logitech\Gaming Software'

# Logitech's force feedback DLLs, 64-bit and 32-bit
Add-Component 'MI_FfbDll64' '{7C0E5B0A-53B1-4C57-9B0E-6D7B0F3E9A11}' 'System64Folder' $x64 'mi_wmjoyfrc.dll'
Add-File 'mi_wmjoyfrc.dll' 'MI_FfbDll64' 'WmJoyFrc.dll' (Join-Path $Layout 'System64\WmJoyFrc.dll')
Add-Component 'MI_FfbDll32' '{7C0E5B0A-53B1-4C57-9B0E-6D7B0F3E9A12}' 'SystemFolder' 0 'mi_wmjoyf32.dll'
Add-File 'mi_wmjoyf32.dll' 'MI_FfbDll32' 'WmJoyF32.dll' (Join-Path $Layout 'System32\WmJoyF32.dll')

# Native mode and rotation
Add-Component 'MI_Helper' '{7C0E5B0A-53B1-4C57-9B0E-6D7B0F3E9A13}' 'INSTALLDIR' $x64 'mi_dfgthelper.exe'
Add-File 'mi_dfgthelper.exe' 'MI_Helper' 'DFGTHE~1.EXE|DfgtHelper.exe' (Join-Path $program 'DfgtHelper.exe')
Add-Registry 'SOFTWARE\Microsoft\Windows\CurrentVersion\Run' 'Driving Force GT helper' '"[INSTALLDIR]DfgtHelper.exe"' 'MI_Helper'

# The Profiler's link to the wheel
Add-Component 'MI_ProfilerBridge' '{7C0E5B0A-53B1-4C57-9B0E-6D7B0F3E9A15}' 'INSTALLDIR' $x64 'mi_dfgtbridge.dll'
Add-File 'mi_dfgtbridge.dll' 'MI_ProfilerBridge' 'DFGTPR~1.DLL|DfgtProfilerBridge.dll' (Join-Path $program 'DfgtProfilerBridge.dll')
$class = 'SOFTWARE\Classes\CLSID\{60150900-C4AE-11D1-B59B-00A0C9971EFC}'
Add-Registry $class $null 'Driving Force GT bridge for Logitech Profiler' 'MI_ProfilerBridge'
$server = [ordered]@{ '' = 'mscoree.dll'; ThreadingModel = 'Both'; Class = 'DriverAccess'; RuntimeVersion = 'v4.0.30319'
    Assembly = 'DfgtProfilerBridge, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'; CodeBase = 'file:///[INSTALLDIR]DfgtProfilerBridge.dll' }
foreach ($name in $server.Keys) { Add-Registry "$class\InProcServer32" $(if ($name) { $name }) $server[$name] 'MI_ProfilerBridge' }

# Logitech's force feedback registration for the wheel, normally written by its driver package. One correction:
# it describes the axes the way Logitech's filter driver rearranged them (axis 1 = brake, axis 2 = accelerator).
# The wheel itself sends the brake as HID usage Z (0x32) and the accelerator as Y (0x31), so the axis entries have
# to say so. Without that, games see the two pedals swapped.
$rows = @(Get-Content -LiteralPath $WheelJson -Raw | ConvertFrom-Json | ForEach-Object { $_ })
$first = $rows | Where-Object { $_.name -eq 'OEMName' } | Select-Object -First 1
$rows = @($rows | Where-Object { -not ($_.key -match '\\Axes\\[12]$' -and $_.name -in $null, 'Attributes') })
foreach ($axis in @('1', 'Brake', '0181000001003200'), @('2', 'Accelerator', '0001000001003100')) {   # flags, usage page 1, usage
    $rows += [pscustomobject]@{ key = "$($first.key)\Axes\$($axis[0])"; name = $null; type = 'sz'; data = $axis[1] }
    $rows += [pscustomobject]@{ key = "$($first.key)\Axes\$($axis[0])"; name = 'Attributes'; type = 'bin'; data = $axis[2] }
}
Add-Component 'MI_WheelRegistration' '{7C0E5B0A-53B1-4C57-9B0E-6D7B0F3E9A14}' 'INSTALLDIR' ($x64 + $registryKeyPath) "mi_reg_$($script:registryId + 1)"
foreach ($row in @($first) + @($rows | Where-Object { $_ -ne $first })) {
    Add-Registry $row.key $row.name $(if ($row.type -eq 'bin') { "#x$($row.data)" } else { $row.data }) 'MI_WheelRegistration'
}
"added $(@($rows).Count) registry values for the wheel"

# Stop the helper before repair or removal, start it after installation (as the signed-in user, not elevated).
Invoke-Sql 'INSERT INTO `CustomAction` (`Action`,`Type`,`Source`,`Target`) VALUES (?,?,?,?)' @('MI_StopHelper', [int]98, 'INSTALLDIR', '"[INSTALLDIR]DfgtHelper.exe" --quit')
Invoke-Sql 'INSERT INTO `CustomAction` (`Action`,`Type`,`Source`,`Target`) VALUES (?,?,?,?)' @('MI_StartHelper', [int]226, 'INSTALLDIR', '"[INSTALLDIR]DfgtHelper.exe"')
Invoke-Sql 'INSERT INTO `InstallExecuteSequence` (`Action`,`Condition`,`Sequence`) VALUES (?,?,?)' @('MI_StopHelper', 'Installed', [int]1390)
Invoke-Sql 'INSERT INTO `InstallExecuteSequence` (`Action`,`Condition`,`Sequence`) VALUES (?,?,?)' @('MI_StartHelper', 'NOT Installed', [int]6690)

# --- 4. Its own identity, and a plain progress window instead of the InstallShield pages.
$productCode = '{' + [guid]::NewGuid().ToString().ToUpper() + '}'
Invoke-Sql "UPDATE ``Property`` SET ``Value``='$productCode' WHERE ``Property``='ProductCode'"
Invoke-Sql "UPDATE ``Property`` SET ``Value``='Logitech Gaming Software 5.10 (Memory Integrity)' WHERE ``Property``='ProductName'"
Invoke-Sql 'INSERT INTO `Property` (`Property`,`Value`) VALUES (?,?)' @('ARPCOMMENTS', 'Unofficial repackage: Logitech 5.10 without its 2010 kernel drivers, plus a helper for the Driving Force GT.')
Invoke-Sql 'INSERT INTO `Property` (`Property`,`Value`) VALUES (?,?)' @('LIMITUI', '1')

# --- 5. Pack every file into the MSI.
$directories = @{}; foreach ($d in Get-Rows 'SELECT `Directory`,`Directory_Parent`,`DefaultDir` FROM `Directory`' 3) { $directories[$d[0]] = $d }
function Get-SourcePath($directory) {
    $d = $directories[$directory]; if (-not $d[1]) { return $Layout }
    $name = ($d[2] -split ':')[-1]; $name = ($name -split '\|')[-1]
    $parent = Get-SourcePath $d[1]; if ($name -eq '.') { $parent } else { Join-Path $parent $name }
}
$directoryOf = @{}; foreach ($c in Get-Rows 'SELECT `Component`,`Directory_` FROM `Component`' 2) { $directoryOf[$c[0]] = $c[1] }
$ddf = '.OPTION EXPLICIT', '.Set CabinetNameTemplate=files.cab', ".Set DiskDirectoryTemplate=`"$Work`"", '.Set CompressionType=LZX', '.Set CompressionMemory=21',
       '.Set Cabinet=on', '.Set Compress=on', '.Set MaxDiskSize=0', '.Set RptFileName=nul', '.Set InfFileName=nul'
$n = 0
foreach ($f in @(Get-Rows 'SELECT `File`,`Component_`,`FileName`,`Attributes`,`Sequence` FROM `File`' 5 | Sort-Object { [int]$_[4] })) {
    $n++; $path = Join-Path (Get-SourcePath $directoryOf[$f[1]]) (($f[2] -split '\|')[-1])
    if (-not (Test-Path -LiteralPath $path)) { throw "missing: $path" }
    $attributes = [int]$f[3] -band (-bnot 8192)                 # 8192 = "not compressed"
    Invoke-Sql "UPDATE ``File`` SET ``Sequence``=$n, ``Attributes``=$attributes WHERE ``File``='$($f[0])'"
    $ddf += '"{0}" "{1}"' -f $path.Substring($Layout.TrimEnd('\').Length + 1), $f[0]
}
Set-Content -LiteralPath (Join-Path $Work 'files.ddf') -Value $ddf -Encoding ASCII
Push-Location $Layout; $report = makecab.exe /F (Join-Path $Work 'files.ddf'); $code = $LASTEXITCODE; Pop-Location
if ($code -ne 0) { throw "makecab failed: $($report -join ' ')" }
Invoke-Sql "UPDATE ``Media`` SET ``LastSequence``=$n, ``Cabinet``='#files.cab'"

$summary = Call $db 'SummaryInformation' 'GetProperty' @(5)
[void](Call $summary 'Property' 'SetProperty' @(3, 'Logitech Gaming Software 5.10 (Memory Integrity)'))
[void](Call $summary 'Property' 'SetProperty' @(6, 'Unofficial repackage without kernel drivers'))
[void](Call $summary 'Property' 'SetProperty' @(9, ('{' + [guid]::NewGuid().ToString().ToUpper() + '}')))
[void](Call $summary 'Property' 'SetProperty' @(15, 2))         # long file names, compressed
[void](Call $summary 'Persist' 'InvokeMethod' $null)

$view = Call $db 'OpenView' 'InvokeMethod' @('SELECT `Name`,`Data` FROM `_Streams`'); [void](Call $view 'Execute' 'InvokeMethod' $null)
while ($record = Call $view 'Fetch' 'InvokeMethod' $null) {     # Logitech's signature no longer applies to the changed file
    if ((Call $record 'StringData' 'GetProperty' @(1)) -like '*DigitalSignature*') { [void](Call $view 'Modify' 'InvokeMethod' @(6, $record)) }
}
$record = Call $installer 'CreateRecord' 'InvokeMethod' @(2)
[void](Call $record 'StringData' 'SetProperty' @(1, 'files.cab')); [void](Call $record 'SetStream' 'InvokeMethod' @(2, (Join-Path $Work 'files.cab')))
[void](Call $view 'Modify' 'InvokeMethod' @(3, $record)); [void](Call $view 'Close' 'InvokeMethod' $null)

[void](Call $db 'Commit' 'InvokeMethod' $null)
"packed $n files; product $productCode"
