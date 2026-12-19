#requires -Version 5
# Build GPW2 Battery with the in-box .NET Framework C# compiler (no SDK needed).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }

$sources = @(Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName })
$common = @('-nologo', '-codepage:65001', '-optimize+', '-platform:anycpu')

$guiArgs = @()
$guiArgs += $common
$guiArgs += @('-target:winexe', '-main:GPW2Battery.Program')
$guiArgs += ('-out:' + (Join-Path $root 'GPW2Battery.exe'))
$guiArgs += @('-r:System.dll', '-r:System.Drawing.dll', '-r:System.Windows.Forms.dll')
if (Test-Path (Join-Path $root 'app.ico')) { $guiArgs += ('-win32icon:' + (Join-Path $root 'app.ico')) }
if (Test-Path (Join-Path $root 'src\app.manifest')) { $guiArgs += ('-win32manifest:' + (Join-Path $root 'src\app.manifest')) }
$guiArgs += $sources

Write-Host 'Compiling GPW2Battery.exe ...'
& $csc @guiArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed for GPW2Battery.exe ($LASTEXITCODE)" }

$cliArgs = @()
$cliArgs += $common
$cliArgs += @('-target:exe', '-main:GPW2Battery.CliProgram')
$cliArgs += ('-out:' + (Join-Path $root 'gpw2-battery-cli.exe'))
$cliArgs += $sources

Write-Host 'Compiling gpw2-battery-cli.exe ...'
& $csc @cliArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed for gpw2-battery-cli.exe ($LASTEXITCODE)" }

Get-ChildItem $root -Filter '*.exe' | ForEach-Object { Write-Host ("Built: {0} ({1} bytes)" -f $_.Name, $_.Length) }
