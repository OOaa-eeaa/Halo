param(
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$projectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) { "dotnet" } else { "C:\Program Files\dotnet\dotnet.exe" }

$mode = if ($SelfContained) { "self-contained" } else { "framework-dependent" }
$outDir = Join-Path $projectDir "publish\win-x64-$mode"

Write-Host "Publishing Halo ($mode single-file exe) -> $outDir" -ForegroundColor Cyan

$publishArgs = @(
    "publish",
    (Join-Path $projectDir "Halo.csproj"),
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained:$SelfContained",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-o", $outDir
)
if ($SelfContained) {
    $publishArgs += "-p:EnableCompressionInSingleFile=true"
}

& $dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$exePath = Join-Path $outDir "Halo.exe"
if (Test-Path $exePath) {
    $sizeMB = [math]::Round((Get-Item $exePath).Length / 1MB, 2)
    Write-Host "Published successfully: $exePath ($sizeMB MB)" -ForegroundColor Green
}
