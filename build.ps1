#requires -version 5.1
<#
    Builds ISO Toolkit (net48 WinForms) with the Roslyn C# compiler that ships
    with Visual Studio Build Tools. No NuGet restore and no .NET SDK required.

    Usage:
        powershell -ExecutionPolicy Bypass -File build.ps1            # build app + tests, run tests
        powershell -ExecutionPolicy Bypass -File build.ps1 -SkipTests # build app only
#>
param(
    [switch]$SkipTests,
    [switch]$TestsOnly
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

function Find-Csc {
    $candidates = @(
        'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
    )
    foreach ($c in $candidates) { if (Test-Path $c) { return $c } }
    $vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $inst = & $vswhere -all -products * -property installationPath 2>$null | Select-Object -First 1
        if ($inst) {
            $p = Join-Path $inst 'MSBuild\Current\Bin\Roslyn\csc.exe'
            if (Test-Path $p) { return $p }
        }
    }
    throw 'Roslyn csc.exe was not found. Install Visual Studio Build Tools 2019/2022 (MSBuild + Roslyn) or Visual Studio.'
}

$csc = Find-Csc
Write-Host "Compiler: $csc"

$fx = @('C:\Windows\Microsoft.NET\Framework64\v4.0.30319', 'C:\Windows\Microsoft.NET\Framework\v4.0.30319') |
    Where-Object { Test-Path (Join-Path $_ 'mscorlib.dll') } | Select-Object -First 1
if (-not $fx) { throw '.NET Framework 4.x runtime directory not found.' }
Write-Host "Framework: $fx"

function Ref([string]$name) { "/r:$(Join-Path $fx $name)" }

$binDir = Join-Path $root 'bin'
$coreFiles = Get-ChildItem (Join-Path $root 'src\IsoToolkit\Core') -Recurse -Filter *.cs | ForEach-Object { $_.FullName }

if (-not $TestsOnly) {
    New-Item -ItemType Directory -Force -Path $binDir | Out-Null
    $appFiles = Get-ChildItem (Join-Path $root 'src\IsoToolkit') -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
    $outExe = Join-Path $binDir 'IsoToolkit.exe'
    $args = @(
        '/nologo', '/noconfig', '/nostdlib+', '/target:winexe', '/platform:anycpu', '/langversion:latest',
        '/optimize+', '/debug-', '/warn:4', '/deterministic',
        "/win32manifest:$(Join-Path $root 'src\IsoToolkit\app.manifest')",
        "/out:$outExe",
        (Ref 'mscorlib.dll'), (Ref 'System.dll'), (Ref 'System.Core.dll'),
        (Ref 'System.Drawing.dll'), (Ref 'System.Windows.Forms.dll'),
        (Ref 'System.Web.Extensions.dll'), (Ref 'System.Xml.dll'), (Ref 'System.Xml.Linq.dll')
    ) + $appFiles
    Write-Host "Building IsoToolkit.exe ..."
    & $csc @args
    if ($LASTEXITCODE -ne 0) { throw "Application build failed (csc exit $LASTEXITCODE)." }
    Copy-Item (Join-Path $root 'src\IsoToolkit\App.config') (Join-Path $binDir 'IsoToolkit.exe.config') -Force
    Write-Host "Built: $outExe ($([math]::Round((Get-Item $outExe).Length/1KB,1)) KB)"
}

if (-not $SkipTests) {
    $testDir = Join-Path $root 'tests\IsoToolkit.Tests'
    $testBin = Join-Path $testDir 'bin'
    New-Item -ItemType Directory -Force -Path $testBin | Out-Null
    $testFiles = Get-ChildItem $testDir -Filter *.cs | ForEach-Object { $_.FullName }
    $outTest = Join-Path $testBin 'IsoToolkit.Tests.exe'
    $args = @(
        '/nologo', '/noconfig', '/nostdlib+', '/target:exe', '/platform:anycpu', '/langversion:latest',
        '/optimize+', '/debug-', '/warn:4',
        "/out:$outTest",
        (Ref 'mscorlib.dll'), (Ref 'System.dll'), (Ref 'System.Core.dll'),
        (Ref 'System.Web.Extensions.dll'), (Ref 'System.Xml.dll'), (Ref 'System.Xml.Linq.dll')
    ) + $coreFiles + $testFiles
    Write-Host "Building tests ..."
    & $csc @args
    if ($LASTEXITCODE -ne 0) { throw "Test build failed (csc exit $LASTEXITCODE)." }
    Write-Host "Running tests ..."
    & $outTest
    if ($LASTEXITCODE -ne 0) { throw "Tests failed (exit $LASTEXITCODE)." }
}

exit 0
