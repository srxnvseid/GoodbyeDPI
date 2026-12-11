# Builds "GoodbyeDPI ON-OFF.exe" with the C# compiler that ships with Windows (.NET Framework 4).
# Default output: the folder above launcher\ (the GoodbyeDPI release folder, next to x86\ and x86_64\).
param([string]$OutDir)

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $OutDir) { $OutDir = Split-Path -Parent $here }
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }

$iconArg = @()
$icon = Join-Path $here 'icon.ico'
if (Test-Path $icon) { $iconArg = @("/win32icon:$icon") }

& $csc /nologo /target:winexe /optimize+ `
    /reference:System.ServiceProcess.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
    @iconArg "/out:$OutDir\GoodbyeDPI ON-OFF.exe" (Join-Path $here 'GoodbyeDPI_Launcher.cs')
