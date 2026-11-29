[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$GameDir
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$bsipaVersion = '4.3.7'
$minimumVersion = [version]'4.3.7.0'
$maximumVersion = [version]'5.0.0.0'
$releaseUrl = 'https://github.com/nike4613/BeatSaber-IPA-Reloaded/releases/download/4.3.7/BSIPA-net472-x64.zip'
$expectedSha256 = '899b8a1dda91935bd5c19a211fa48e44e32f7be9ab82b6fc796709c753b7b2bc'
$gamePath = [System.IO.Path]::GetFullPath($GameDir)

if (-not [Environment]::Is64BitOperatingSystem) {
    throw 'This initializer requires 64-bit Windows.'
}
if (Get-Process -Name 'Beat Saber' -ErrorAction SilentlyContinue) {
    throw 'Beat Saber is running. Close it before installing BSIPA.'
}

$versionFile = Join-Path $gamePath 'BeatSaberVersion.txt'
if (-not (Test-Path -LiteralPath $versionFile -PathType Leaf)) {
    throw "BeatSaberVersion.txt was not found in '$gamePath'."
}
$gameVersion = (Get-Content -LiteralPath $versionFile -Raw).Trim()
if ($gameVersion -notmatch '^1\.46\.0(?:_|$)') {
    throw "Expected Beat Saber 1.46.0, but found '$gameVersion'."
}

$installer = Join-Path $gamePath 'IPA.exe'
$loader = Join-Path $gamePath 'IPA\Data\Managed\IPA.Loader.dll'
$doorstop = Join-Path $gamePath 'winhttp.dll'
$markers = @($installer, (Join-Path $gamePath 'IPA'), $loader, $doorstop) |
    Where-Object { Test-Path -LiteralPath $_ }
$install = $markers.Count -eq 0

if ($markers.Count -gt 0) {
    if ($markers.Count -ne 4) {
        throw 'A partial BSIPA installation was detected. No files were changed.'
    }
    Push-Location $gamePath
    try {
        $versionOutput = & $installer -v 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) {
            throw "Could not read the installed BSIPA version.`n$versionOutput"
        }
    } finally {
        Pop-Location
    }
    if ($versionOutput -notmatch '(?m)^Installed version:\s*(\d+\.\d+\.\d+(?:\.\d+)?)\s*$') {
        throw "Could not determine the installed BSIPA version.`n$versionOutput"
    }
    $versionText = $Matches[1]
    if ($versionText.Split('.').Length -eq 3) {
        $versionText += '.0'
    }
    $installedVersion = [version]$versionText
    if ($installedVersion -ge $maximumVersion) {
        throw "Installed BSIPA $installedVersion is outside PlayStream's compatible 4.x range."
    }
    $install = $installedVersion -lt $minimumVersion
}

if (-not $install) {
    Write-Output "Compatible BSIPA $bsipaVersion-or-newer is already installed."
    return
}

$workDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ('BSIPA-' + [guid]::NewGuid().ToString('N'))
$archive = Join-Path $workDirectory 'BSIPA-net472-x64.zip'
$extracted = Join-Path $workDirectory 'extracted'
New-Item -ItemType Directory -Path $workDirectory | Out-Null
try {
    Invoke-WebRequest -Uri $releaseUrl -OutFile $archive -UseBasicParsing
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $expectedSha256) {
        throw "BSIPA archive SHA-256 mismatch. Expected $expectedSha256, received $hash."
    }
    Expand-Archive -LiteralPath $archive -DestinationPath $extracted -Force
    if (-not (Test-Path -LiteralPath (Join-Path $extracted 'IPA.exe') -PathType Leaf)) {
        throw 'The BSIPA archive did not contain IPA.exe at its root.'
    }
    Get-ChildItem -LiteralPath $extracted -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $gamePath -Recurse -Force
    }
    Push-Location $gamePath
    try {
        & $installer -n
        if ($LASTEXITCODE -ne 0) {
            throw "IPA.exe preparation failed with exit code $LASTEXITCODE."
        }
    } finally {
        Pop-Location
    }
    foreach ($required in @(
        $installer,
        $loader,
        $doorstop,
        (Join-Path $gamePath 'Beat Saber_Data\Managed\IPA.Loader.dll'),
        (Join-Path $gamePath 'Libs\0Harmony.dll')
    )) {
        if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
            throw "BSIPA installation did not produce '$required'."
        }
    }
    Write-Output "Installed standalone BSIPA $bsipaVersion."
} finally {
    if (Test-Path -LiteralPath $workDirectory) {
        Remove-Item -LiteralPath $workDirectory -Recurse -Force
    }
}
