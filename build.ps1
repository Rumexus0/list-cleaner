$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $scriptDir "src"
$outExe = Join-Path $scriptDir "List Cleaner.exe"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"

$sources = @(
    (Join-Path $srcDir "Loc.cs"),
    (Join-Path $srcDir "NativeMethods.cs"),
    (Join-Path $srcDir "AppConfig.cs"),
    (Join-Path $srcDir "MonitoringEngine.cs"),
    (Join-Path $srcDir "ExclusionWindow.cs"),
    (Join-Path $srcDir "MainWindow.cs"),
    (Join-Path $srcDir "Program.cs")
)

$refs = @(
    "System.dll",
    "System.Core.dll",
    "System.Drawing.dll",
    "System.Windows.Forms.dll",
    "System.Web.Extensions.dll",
    "System.Xaml.dll",
    "Microsoft.CSharp.dll",
    (Join-Path $wpfDir "PresentationFramework.dll"),
    (Join-Path $wpfDir "PresentationCore.dll"),
    (Join-Path $wpfDir "WindowsBase.dll")
)

$argsList = @(
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/out:`"$outExe`"",
    "/win32manifest:`"$(Join-Path $srcDir 'app.manifest')`"",
    "/win32icon:`"$(Join-Path $srcDir 'app.ico')`""
)

foreach ($r in $refs) { $argsList += "/reference:`"$r`"" }
foreach ($s in $sources) { $argsList += "`"$s`"" }

Write-Host "Building List Cleaner.exe..."
& $csc $argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

Write-Host "Build succeeded: $outExe"
