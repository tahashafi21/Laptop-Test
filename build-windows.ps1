$ErrorActionPreference = "Stop"
# Trigger automated GitHub Actions build for the portable Windows release.

Write-Host "Checking .NET SDK..." -ForegroundColor Cyan
dotnet --info

Write-Host "Restoring packages..." -ForegroundColor Cyan
dotnet restore .\LaptopInspector.csproj

Write-Host "Publishing portable Windows x64 executable..." -ForegroundColor Cyan
dotnet publish .\LaptopInspector.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o .\publish

if (-not (Test-Path .\publish\LaptopInspector.exe)) {
  throw "Publish completed but LaptopInspector.exe was not found."
}

Write-Host "Build complete: .\publish\LaptopInspector.exe" -ForegroundColor Green
