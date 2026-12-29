<#
  Rebuilds LGS510.msi from Logitech's original installer. Nothing gets installed.

  -Installer  Logitech's lgs510_x64.exe (default: original\lgs510_x64.exe; not included, it is Logitech's)
  -SevenZip   7z.exe, needed to open the installer
  -Out        folder for the result (default: build, next to this script); must not exist yet
#>
param(
    [string]$Installer,
    [string]$SevenZip = "$env:ProgramFiles\7-Zip\7z.exe",
    [string]$Out
)
$ErrorActionPreference = 'Stop'
if (-not $Installer) { $Installer = Join-Path $PSScriptRoot 'original\lgs510_x64.exe' }
if (-not $Out) { $Out = Join-Path $PSScriptRoot 'build' }
$source = Join-Path $PSScriptRoot 'helper-source'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path -LiteralPath $Installer)) { throw "$Installer not found. Put Logitech's lgs510_x64.exe there or pass -Installer." }
if (-not (Test-Path -LiteralPath $SevenZip)) { throw "7-Zip not found at $SevenZip. Install it or pass -SevenZip." }
$expected = 'E07A278EAB65DF9FA50B3C454627C7169BEB41824015839D2A0368CAF284CA76'
if ((Get-FileHash -LiteralPath $Installer -Algorithm SHA256).Hash -ne $expected) { throw 'This is not the lgs510_x64.exe this script was written for.' }
if (Test-Path -LiteralPath $Out) { throw "$Out already exists. Remove it or pass another -Out." }

$Out = (New-Item -ItemType Directory $Out).FullName
$work = (New-Item -ItemType Directory (Join-Path $Out 'work')).FullName

# 1. The installer is an NSIS wrapper around Logitech's setup, which carries the files in a cabinet.
& $SevenZip x -y "-o$work\outer" $Installer | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not unpack the installer.' }
$cabOffset = 296299; $cabSize = 16973582
$setup = [IO.File]::ReadAllBytes("$work\outer\`$_32_\lgs510_x64.exe")
$cab = New-Object byte[] $cabSize
[Array]::Copy($setup, $cabOffset, $cab, 0, $cabSize)
[IO.File]::WriteAllBytes("$work\payload.cab", $cab)
& $SevenZip x -y "-o$work\payload" "$work\payload.cab" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not unpack the cabinet.' }

# 2. Put Logitech's force feedback DLLs where the MSI expects them, and compile the two helpers.
$layout = Join-Path $work 'payload\2b-LGS-x64'
$program = Join-Path $layout 'Program Files 64\Logitech\Gaming Software'
$drivers = Join-Path $layout 'Common64\Logitech\WMDrivers'
New-Item -ItemType Directory "$layout\System64", "$layout\System32" | Out-Null
Copy-Item -LiteralPath "$drivers\wmjoyfrc.dll" "$layout\System64\WmJoyFrc.dll"
Copy-Item -LiteralPath "$drivers\wmjoyf32.dll" "$layout\System32\WmJoyF32.dll"
& $csc /nologo /target:winexe /platform:x64 /optimize+ /unsafe "/win32manifest:$source\app.manifest" "/out:$program\DfgtHelper.exe" "$source\DfgtHelper.cs"
if ($LASTEXITCODE -ne 0) { throw 'DfgtHelper.cs did not compile.' }
& $csc /nologo /target:library /platform:x64 /optimize+ "/out:$program\DfgtProfilerBridge.dll" "$source\DfgtProfilerBridge.cs"
if ($LASTEXITCODE -ne 0) { throw 'DfgtProfilerBridge.cs did not compile.' }

# 3. Build the MSI.
& "$source\build-msi.ps1" -Original "$layout\LGSInst.msi" -Layout $layout -WheelJson "$source\dfgt-ffb.json" -Out "$Out\LGS510.msi" -Work $work
"wrote $Out\LGS510.msi"
