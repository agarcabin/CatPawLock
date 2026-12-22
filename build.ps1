param(
    [switch]$Test,
    [switch]$ScreenshotDemo
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$Root = $PSScriptRoot
$NetDir = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$Csc = Join-Path $NetDir "csc.exe"
$WpfDir = Join-Path $NetDir "WPF"

if (-not (Test-Path $Csc)) {
    throw "Windows inbox C# compiler not found: $Csc"
}

$DistDir = Join-Path $Root "dist"
$ObjDir = Join-Path $Root "obj"
New-Item -ItemType Directory -Force -Path $DistDir, $ObjDir | Out-Null

# 1. Generate multi-resolution app icon
$IconPath = Join-Path $Root "assets\CatPawLock.ico"
& (Join-Path $Root "assets\generate-icon.ps1") -OutputPath $IconPath

# 2. Compile single-file CatPawLock.exe (zero external dependencies)
$OutExe = Join-Path $DistDir "CatPawLock.exe"
$ManifestPath = Join-Path $Root "assets\app.manifest"
$Sources = Get-ChildItem -Path (Join-Path $Root "src") -Recurse -Filter "*.cs" | ForEach-Object { $_.FullName }

$CscArgs = @(
    "/nologo",
    "/utf8output",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/out:$OutExe",
    "/win32icon:$IconPath",
    "/win32manifest:$ManifestPath",
    "/reference:$WpfDir\PresentationFramework.dll",
    "/reference:$WpfDir\PresentationCore.dll",
    "/reference:$WpfDir\WindowsBase.dll",
    "/reference:$NetDir\System.Xaml.dll",
    "/reference:$NetDir\System.Drawing.dll",
    "/reference:$NetDir\System.Windows.Forms.dll",
    "/reference:$NetDir\System.Web.Extensions.dll",
    "/reference:$NetDir\System.Core.dll"
) + $Sources

Write-Host "Building CatPawLock.exe ..."
& $Csc @CscArgs
if ($LASTEXITCODE -ne 0) {
    throw "CatPawLock.exe build failed (exit=$LASTEXITCODE)"
}

$ExeInfo = Get-Item $OutExe
$SizeKb = [Math]::Round($ExeInfo.Length / 1KB, 1)
Write-Host ("Built successfully: {0} ({1} KB)" -f $OutExe, $SizeKb)
$signature = Get-AuthenticodeSignature -FilePath $OutExe
Write-Host ("Authenticode status: {0} (no certificate is bundled by this local build)" -f $signature.Status)

# 3. Optional: compile and run automated unit tests
if ($Test) {
    Write-Host ""
    Write-Host "Compiling and running unit tests ..."
    $TestExe = Join-Path $ObjDir "CatPawLock.Tests.exe"
    $CoreSources = Get-ChildItem -Path (Join-Path $Root "src\Core") -Filter "*.cs" | ForEach-Object { $_.FullName }
    $TestSources = @(Join-Path $Root "tests\CatPawLock.Tests.cs") + $CoreSources

    $TestArgs = @(
        "/nologo",
        "/utf8output",
        "/target:exe",
        "/platform:anycpu",
        "/optimize+",
        "/out:$TestExe",
        "/reference:$NetDir\System.Web.Extensions.dll",
        "/reference:$NetDir\System.Core.dll"
    ) + $TestSources

    & $Csc @TestArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Unit tests build failed (exit=$LASTEXITCODE)"
    }

    $previousTemp = $env:CATPAW_TEST_TEMP
    try {
        $env:CATPAW_TEST_TEMP = $ObjDir
        & $TestExe
    } finally {
        $env:CATPAW_TEST_TEMP = $previousTemp
    }
    if ($LASTEXITCODE -ne 0) {
        throw "Unit tests failed (exit=$LASTEXITCODE)"
    }
}

# 4. Optional: render UI demo screenshots & run geometry audit without touching global hooks
if ($ScreenshotDemo) {
    Write-Host ""
    Write-Host "Running UI screenshot demo & geometry audit ..."
    $ShotDir = Join-Path $Root "docs\screenshots"
    New-Item -ItemType Directory -Force -Path $ShotDir | Out-Null
    & $OutExe --screenshot-demo $ShotDir | Out-Null
    $demoExit = $LASTEXITCODE
    $AuditFile = Join-Path $ShotDir "layout-audit.txt"
    if (Test-Path $AuditFile) {
        Get-Content $AuditFile -Encoding UTF8 | ForEach-Object { Write-Host "  $_" }
    }
    if ($demoExit -ne 0) {
        throw "UI screenshot demo / geometry audit failed (exit=$($demoExit))"
    }
}
