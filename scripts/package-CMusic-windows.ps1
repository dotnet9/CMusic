# Build the CMusic Windows x64 installer and portable ZIP.
# Output: artifacts/release/ (installer, portable archive and SHA-256 files).
[CmdletBinding()]
param(
    [string] $Version = "",
    [string] $OutputDirectory = "",
    [string] $InnoSetupCompiler = ""
)

$ErrorActionPreference = "Stop"
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) { throw "CMusic win-x64 packages must be built on Windows." }

$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml] $props = Get-Content -LiteralPath (Join-Path $repositoryRoot "Directory.Build.props") -Raw
    $Version = [string] $props.Project.PropertyGroup.Version
}
if ($Version -notmatch '^\d+\.\d+\.\d+(?:\.\d+)?$') {
    throw "Version must contain three or four numeric components: $Version"
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repositoryRoot "artifacts/release"
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$publishRoot = [IO.Path]::GetFullPath((Join-Path $repositoryRoot "artifacts/publish/win-x64/CMusic"))

# Resolve Inno Setup before the relatively expensive .NET publish.
if ([string]::IsNullOrWhiteSpace($InnoSetupCompiler)) {
    $command = Get-Command ISCC.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) {
        $InnoSetupCompiler = $command.Source
    } else {
        $candidates = @(
            if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6/ISCC.exe" }
            if ($env:ProgramFiles) { Join-Path $env:ProgramFiles "Inno Setup 6/ISCC.exe" }
        )
        $InnoSetupCompiler = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
}
if ([string]::IsNullOrWhiteSpace($InnoSetupCompiler) -or -not (Test-Path -LiteralPath $InnoSetupCompiler -PathType Leaf)) {
    throw "Inno Setup 6 is required. Install it or pass -InnoSetupCompiler <path to ISCC.exe>."
}
$InnoSetupCompiler = (Resolve-Path -LiteralPath $InnoSetupCompiler).Path
if (-not (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue)) {
    throw "The .NET 11 SDK is required (see global.json)."
}

[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
& (Join-Path $PSScriptRoot "publish-CMusic.ps1") -RuntimeIdentifier win-x64 -Version $Version
if ($LASTEXITCODE -ne 0) { throw "CMusic publish failed." }

$executable = Join-Path $publishRoot "CMusic.exe"
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "Publish output does not contain CMusic.exe."
}

$installerName = "CMusic-v$Version-win-x64-setup.exe"
$installerPath = Join-Path $OutputDirectory $installerName
$portableName = "CMusic-v$Version-win-x64-portable.zip"
$portablePath = Join-Path $OutputDirectory $portableName

# Compile the graphical installer from the same verified publish directory used by the ZIP.
& $InnoSetupCompiler "/Q" (Join-Path $PSScriptRoot "CMusic.iss") "/DAppVersion=$Version" "/DSourceDir=$publishRoot" "/DOutputDir=$OutputDirectory"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed with exit code $LASTEXITCODE" }
if (-not (Test-Path -LiteralPath $installerPath -PathType Leaf) -or (Get-Item -LiteralPath $installerPath).Length -eq 0) {
    throw "The Windows installer was not generated: $installerPath"
}

# Portable ZIP contains the application files at the archive root (not an extra wrapper folder).
if (Test-Path -LiteralPath $portablePath) { Remove-Item -LiteralPath $portablePath -Force }
Compress-Archive -Path (Join-Path $publishRoot "*") -DestinationPath $portablePath -CompressionLevel Optimal
if (-not (Test-Path -LiteralPath $portablePath -PathType Leaf) -or (Get-Item -LiteralPath $portablePath).Length -eq 0) {
    throw "The portable ZIP was not generated: $portablePath"
}

foreach ($artifact in @($installerPath, $portablePath)) {
    $hash = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($artifact))" | Set-Content -LiteralPath "$artifact.sha256" -Encoding ascii
    Write-Host "SHA-256 $([IO.Path]::GetFileName($artifact)): $hash"
}

Write-Host ""
Write-Host "[OK] CMusic Windows release packages created:"
Write-Host "Installer : $installerPath"
Write-Host "Portable  : $portablePath"
Write-Host "Checksums : $OutputDirectory"
