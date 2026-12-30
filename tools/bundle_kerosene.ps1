# Builds another Kerosene release into the app: checks the published files, then changes the version and both hashes in
# src\Release.cs, and its notes in src\News.md, where What's new in the app comes from. It changes nothing on GitHub. Run Build.ps1 -Test afterwards.
#   tools\bundle_kerosene.ps1                          the latest release
#   tools\bundle_kerosene.ps1 -Version 0.15.0-alpha    this one
param([string]$Version)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = Split-Path $PSScriptRoot
$packages = Join-Path $root 'dist\packages'
New-Item -ItemType Directory -Force -Path $packages | Out-Null
$which = if ($Version) { "tags/v$Version" } else { 'latest' }
$release = Invoke-RestMethod -UseBasicParsing "https://api.github.com/repos/ACDevkit/Kerosene/releases/$which"
$Version = $release.tag_name -replace '^v', ''
if ($Version -cnotmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}(-[a-z]+)?$') { throw "Unexpected version: $Version" }
$get = { param($name) $a = @($release.assets | Where-Object { $_.name -ceq $name }); if ($a.Count -ne 1) { throw "Kerosene $Version has no $name." }; $a[0] }
$sums = "Kerosene-$Version-SHA256SUMS.txt"
$listed = Join-Path $packages $sums
Invoke-WebRequest -UseBasicParsing -Uri (& $get $sums).browser_download_url -OutFile $listed
$listed = [IO.File]::ReadAllText($listed)

$file = "$root\src\Release.cs"
$code = [IO.File]::ReadAllText($file)
$before = [regex]::Match($code, 'Bundled = "([^"]+)"').Groups[1].Value
$code = [regex]::Replace($code, '(?<=Bundled = ")[^"]+', $Version)
foreach ($family in 'larp', 'victory-darner') {
    $name = "Kerosene-$Version-$family.zip"
    $asset = & $get $name
    $zip = Join-Path $packages $name
    Invoke-WebRequest -UseBasicParsing -Uri $asset.browser_download_url -OutFile $zip
    # The file itself, GitHub's own record and the release's list have to say the same.
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($asset.digest -cne "sha256:$hash" -or $listed -cnotmatch "(?m)^$hash  $([regex]::Escape($name))\r?$") {
        Remove-Item -LiteralPath $zip
        throw "$name isn't what the release says it is."
    }
    $code = [regex]::Replace($code, "(?<=hashes\.Add\(`"$family`", `")[0-9a-f]{64}", $hash)
    "$hash  $name"
}
[IO.File]::WriteAllText($file, $code)
"Built in: $before before, $Version now."
$day = ([DateTime]$release.published_at).ToUniversalTime().ToString('yyyy-MM-dd')
[IO.File]::WriteAllText("$root\src\News.md", "$Version $day`n" + ($release.body -replace "`r") + "`n")
