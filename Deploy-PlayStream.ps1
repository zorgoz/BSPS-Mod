[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$GameDir
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$gamePath = [System.IO.Path]::GetFullPath($GameDir)
$versionFile = Join-Path $gamePath 'BeatSaberVersion.txt'
$pluginPath = Join-Path $gamePath 'Plugins\PlayStream.dll'
$loaderPath = Join-Path $gamePath 'IPA\Data\Managed\IPA.Loader.dll'

if (-not (Test-Path -LiteralPath (Join-Path $gamePath 'Beat Saber.exe') -PathType Leaf)) {
    throw "Beat Saber.exe was not found in '$gamePath'."
}
if (-not (Test-Path -LiteralPath $versionFile -PathType Leaf)) {
    throw "BeatSaberVersion.txt was not found in '$gamePath'."
}
$gameVersion = (Get-Content -LiteralPath $versionFile -Raw).Trim()
if ($gameVersion -notmatch '^1\.46\.0(?:_|$)') {
    throw "Expected Beat Saber 1.46.0, but found '$gameVersion'."
}
if (-not (Test-Path -LiteralPath $loaderPath -PathType Leaf)) {
    throw 'BSIPA is not installed. Run Initialize-Modding.ps1 first.'
}
if (Get-Process -Name 'Beat Saber' -ErrorAction SilentlyContinue) {
    throw 'Beat Saber is running. Close it before deploying PlayStream.'
}

$projectPath = Join-Path $PSScriptRoot 'PlayStream.csproj'
$buildOutput = @(& dotnet build $projectPath --configuration Release --nologo `
    "-p:BeatSaberDir=$gamePath" 2>&1)
if ($LASTEXITCODE -ne 0) {
    $buildOutput | ForEach-Object { Write-Output ([string]$_) }
    throw "PlayStream Release build failed with exit code $LASTEXITCODE."
}

$sourcePath = Join-Path $PSScriptRoot 'bin\Release\net472\PlayStream.dll'
if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
    throw "The build did not produce '$sourcePath'."
}

if (Test-Path -LiteralPath $pluginPath -PathType Leaf) {
    $stream = $null
    try {
        $stream = [System.IO.File]::Open(
            $pluginPath,
            [System.IO.FileMode]::Open,
            [System.IO.FileAccess]::ReadWrite,
            [System.IO.FileShare]::None
        )
    } catch {
        throw "The existing plugin is locked or not writable: $($_.Exception.Message)"
    } finally {
        if ($null -ne $stream) {
            $stream.Dispose()
        }
    }
}

if (-not $PSCmdlet.ShouldProcess($pluginPath, 'Deploy PlayStream')) {
    Write-Output "Would copy $sourcePath to $pluginPath."
    return
}

Copy-Item -LiteralPath $sourcePath -Destination $pluginPath -Force
$sourceHash = (Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash
$targetHash = (Get-FileHash -LiteralPath $pluginPath -Algorithm SHA256).Hash
if ($sourceHash -ne $targetHash) {
    throw 'The deployed PlayStream.dll failed SHA-256 verification.'
}
Write-Output "Deployed PlayStream.dll (SHA-256 $targetHash)."
