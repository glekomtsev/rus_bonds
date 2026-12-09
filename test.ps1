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
        throw "csc.exe (.NET Framework 4.x) not found."
    }

    $references = @(
        "System.dll",
        "System.Core.dll",
        "System.Drawing.dll",
        "System.Windows.Forms.dll",
        "System.Web.dll",
        "System.Web.Extensions.dll",
        "System.Net.Http.dll"
    ) | ForEach-Object { Join-Path $framework $_ }

    $src = Join-Path $root "src"
    $tests = Join-Path $root "tests"

    $commonSources = @(
        "Models.cs", "Theme.cs", "RatingScale.cs", "IssClient.cs",
        "BondAnalyzer.cs", "CouponPlanner.cs"
    ) | ForEach-Object { Join-Path $src $_ }

    $apps = @(
        @{ Name = "SmokeTest"; Source = (Join-Path $tests "SmokeTest.cs"); Extra = @("BondGridPanel.cs", "BondDataGridView.cs", "Controls.cs", "DarkScrollBar.cs", "RatingRangeSlider.cs"); MainClass = $null },
        @{ Name = "CouponTest"; Source = (Join-Path $tests "CouponTest.cs"); Extra = @(); MainClass = $null },
        @{ Name = "LayoutTest"; Source = (Join-Path $tests "LayoutTest.cs"); Extra = @("Program.cs", "CouponPlannerPanel.cs", "BondGridPanel.cs", "BondDataGridView.cs", "Controls.cs", "DarkScrollBar.cs", "RatingRangeSlider.cs", "BondDetailsPanel.cs", "MainForm.cs"); MainClass = "LayoutTest" }
    )

    foreach ($app in $apps) {
        if (-not (Test-Path $app.Source)) {
            Write-Warning ("Skipping missing test: " + $app.Source)
            continue
        }

        $output = Join-Path $tests ($app.Name + ".exe")
        $arguments = @(
            "/nologo", "/target:exe", "/langversion:5", "/codepage:65001",
            "/out:$output"
        )
        if ($app.MainClass) {
            $arguments += "/main:$($app.MainClass)"
        }
        foreach ($reference in $references) {
            $arguments += "/reference:$reference"
        }
        foreach ($source in $commonSources) {
            $arguments += $source
        }
        foreach ($extra in $app.Extra) {
            $arguments += (Join-Path $src $extra)
        }
        $arguments += $app.Source

        Write-Host ("Compiling " + $app.Name + "...")
        & $csc $arguments
        if ($LASTEXITCODE -ne 0) {
            throw ("Compilation failed for " + $app.Name)
        }

        Write-Host ("Running " + $app.Name + ":")
        & $output
        if ($LASTEXITCODE -ne 0) {
            throw ($app.Name + " failed with exit code " + $LASTEXITCODE)
        }
    }
}
finally {
    Pop-Location
}
