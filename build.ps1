$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = Join-Path $PSScriptRoot "RamCleaner.cs"
$out = Join-Path $PSScriptRoot "FreeUpRamSpace.exe"
$icon = Join-Path $PSScriptRoot "bern.ico"
if (!(Test-Path $csc)) { throw "csc.exe not found at $csc" }
if (!(Test-Path $icon)) { & (Join-Path $PSScriptRoot "make-icon.ps1") }
& $csc /nologo /target:winexe /platform:anycpu /optimize+ `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
  /win32icon:$icon /resource:$icon,FreeUpRamSpace.bern.ico `
  /out:$out $src
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }
Write-Host "Built: $out"
