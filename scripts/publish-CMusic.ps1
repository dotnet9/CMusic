# CMusic unified desktop publish entry point.
# Usage: pwsh scripts/publish-CMusic.ps1 [-RuntimeIdentifier win-x64] [-Version 0.0.1]
# Output: artifacts/publish/<rid>/CMusic/
[CmdletBinding()]
param(
    [string] $RuntimeIdentifier = "win-x64",
    [string] $Version = "",
    [string] $PublishRoot = ""
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..")).Path
$project = Join-Path $repositoryRoot "src/CMusic.App/CMusic.App.csproj"

if (-not (Test-Path -LiteralPath $project -PathType Leaf)) {
    throw "CMusic project not found: $project"
}
if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml] $props = Get-Content -LiteralPath (Join-Path $repositoryRoot "Directory.Build.props") -Raw
    $Version = [string] $props.Project.PropertyGroup.Version
}
if ($Version -notmatch '^\d+\.\d+\.\d+(?:\.\d+)?$') {
    throw "Version must contain three or four numeric components: $Version"
}
if ([string]::IsNullOrWhiteSpace($RuntimeIdentifier) -or $RuntimeIdentifier -notmatch '^[a-z0-9-]+$') {
    throw "Invalid runtime identifier: $RuntimeIdentifier"
}
if ([string]::IsNullOrWhiteSpace($PublishRoot)) {
    $PublishRoot = Join-Path $repositoryRoot "artifacts/publish/$RuntimeIdentifier/CMusic"
}
$PublishRoot = [IO.Path]::GetFullPath($PublishRoot)
$expectedRoot = [IO.Path]::GetFullPath((Join-Path $repositoryRoot "artifacts/publish/$RuntimeIdentifier/CMusic"))
if ($PublishRoot -ne $expectedRoot) {
    throw "PublishRoot must be the product's standard output directory: $expectedRoot"
}

$dotnet = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue
if (-not $dotnet) { throw "The .NET 11 SDK is required (see global.json)." }

# Remove only this product/RID output so a release cannot accidentally include stale files.
if (Test-Path -LiteralPath $PublishRoot) {
    $resolved = (Resolve-Path -LiteralPath $PublishRoot).Path
    if ($resolved -ne $expectedRoot) { throw "Refusing to clean unexpected publish directory: $resolved" }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
[IO.Directory]::CreateDirectory($PublishRoot) | Out-Null

Write-Host "Publishing CMusic $Version for $RuntimeIdentifier..."
& dotnet publish $project -c Release -f net11.0 -r $RuntimeIdentifier --self-contained true `
    -p:PublishSingleFile=false -p:DebugSymbols=false -p:DebugType=None -p:Version=$Version -o $PublishRoot
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$executableName = if ($RuntimeIdentifier.StartsWith("win-", [StringComparison]::OrdinalIgnoreCase)) { "CMusic.exe" } else { "CMusic" }
$executable = Join-Path $PublishRoot $executableName
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "Publish output is missing the expected executable: $executable"
}

Write-Host ""
Write-Host "[OK] CMusic publish completed."
Write-Host "Runtime : $RuntimeIdentifier"
Write-Host "Version : $Version"
Write-Host "Output  : $PublishRoot"
