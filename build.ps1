#requires -Version 3.0
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    $framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
    $csc = Join-Path $framework "csc.exe"
    if (-not (Test-Path $csc)) {
        $framework = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319"
        $csc = Join-Path $framework "csc.exe"
    }
    if (-not (Test-Path $csc)) {
        throw "csc.exe (.NET Framework 4.x) was not found."
    }

    $sources = @(Get-ChildItem (Join-Path $root "src") -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName })
    if ($sources.Count -eq 0) {
        throw "No C# source files found in the src folder."
    }

    $references = @(
        "System.dll",
        "System.Core.dll",
        "System.Drawing.dll",
        "System.Windows.Forms.dll",
        "System.Data.dll",
        "System.Web.dll",
        "System.Web.Extensions.dll",
        "System.Net.Http.dll"
    ) | ForEach-Object { Join-Path $framework $_ }

    foreach ($reference in $references) {
        if (-not (Test-Path $reference)) {
            throw "Missing framework assembly: $reference"
        }
    }

    $icon = Join-Path $root "assets\icon.ico"
    $output = Join-Path $root "MosBondScreener.exe"

    $arguments = @(
        "/nologo",
        "/target:winexe",
        "/platform:anycpu",
        "/langversion:5",
        "/codepage:65001",
        "/optimize+",
        "/out:$output"
    )

    if (Test-Path $icon) {
        $arguments += "/win32icon:$icon"
    }

    foreach ($reference in $references) {
        $arguments += "/reference:$reference"
    }
    foreach ($source in $sources) {
        $arguments += $source
    }

    Write-Host "Compiling $($sources.Count) source files with $csc"
    & $csc $arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed with exit code $LASTEXITCODE."
    }

    $info = Get-Item $output
    Write-Host ("Build OK: {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)
}
finally {
    Pop-Location
}
