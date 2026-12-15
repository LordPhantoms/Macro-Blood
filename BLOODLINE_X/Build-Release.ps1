$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'BLOODLINE_X\BLOODLINE_X.csproj'
$output = Join-Path $PSScriptRoot 'publish'

dotnet restore (Join-Path $PSScriptRoot 'BLOODLINE_X.sln')
dotnet publish $project -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o $output

Write-Host "Published: $output\ItzCyrus Macro.exe" -ForegroundColor Green
