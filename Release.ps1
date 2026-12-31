# Makes the draft release of the version in src\Window.cs, from the commit that's on main. It gets the signed EXE with
# tools\get_signed_installer.ps1. Publishing the draft is done by hand on GitHub. See "Releasing" in docs\DEVELOPING.md.
#   .\Release.ps1             the signed draft
#   .\Release.ps1 -Preview    only its notes, in dist\notes.md. Touches nothing on GitHub.
[CmdletBinding()]
param([switch]$Preview)
$ErrorActionPreference = 'Stop'
$repo = 'ACDevkit/Kerosene-Installer'
$name = 'Kerosene-Installer.exe'
$signed = Join-Path $PSScriptRoot 'dist\signed'
Set-Location -LiteralPath $PSScriptRoot
# Windows PowerShell turns a program's error output into a stopping error under Stop, so programs are judged by exit code.
function Invoke-Program([scriptblock]$run) { $ErrorActionPreference = 'Continue'; & $run }

$source = [IO.File]::ReadAllText("$PSScriptRoot\src\Window.cs")
$version = [regex]::Match($source, 'SetupVersion = "(\d{1,4}\.\d{1,4}\.\d{1,4})"').Groups[1].Value
if (!$version) { throw 'src\Window.cs has no SetupVersion.' }
$built = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\src\Release.cs"), 'Bundled = "([^"]+)"').Groups[1].Value
$short = $built -replace '-.*'
$news = ([IO.File]::ReadAllText("$PSScriptRoot\src\News.md") -split ' ')[0]
if ($news -ne $built) { throw "Kerosene $built is built in, but src\News.md is about $news. Run tools\bundle_kerosene.ps1." }
$changes = [IO.File]::ReadAllText("$PSScriptRoot\CHANGELOG.md")
$notes = [regex]::Match($changes, "(?ms)^## $([regex]::Escape($version))\r?\n(.*?)(?=^## |\z)").Groups[1].Value.Trim()
if (!$notes) { throw "CHANGELOG.md has nothing about $version." }

# The notes: the picture, what the changelog says, and the download.
# release.webp has its version in it, the one tools\release.cjs names. Other versions get the README's picture.
$picture = if ([IO.File]::ReadAllText("$PSScriptRoot\tools\release.cjs").Contains("'$version'")) { 'release' } else { 'header' }
function Get-Notes([string]$pictures, [string]$hash) {
    "<picture><source media=`"(prefers-reduced-motion: reduce)`" srcset=`"$pictures/$picture-still.webp`">" +
    "<img src=`"$pictures/$picture.webp`" width=`"100%`" alt=`"Kerosene Installer $version`"></picture>`n`n" + $notes +
    "`n`n## Download`n`nGet **$name** below and open it. That one file is the whole app, for Windows 10 and 11. Kerosene $short is built in, so it installs without a connection too.`n`n" +
    "It needs Microsoft Edge WebView2, which most PCs already have. If yours doesn't, the app says so and links to it.`n`n" +
    "<sub>SHA-256: <code>$hash</code></sub>`n"
}
if ($Preview) {
    New-Item -ItemType Directory -Force -Path "$PSScriptRoot\dist" | Out-Null
    [IO.File]::WriteAllText("$PSScriptRoot\dist\notes.md", (Get-Notes '../docs' ('0' * 64)))
    'Written: dist\notes.md'
    return
}

# What's signed is what's on GitHub's main, so this folder has to be exactly that.
if ("$(Invoke-Program { git rev-parse --abbrev-ref HEAD })" -ne 'main') { throw 'Switch to main first.' }
if (Invoke-Program { git status --porcelain }) { throw 'Commit your changes first.' }
Invoke-Program { git fetch --quiet origin main }
if ($LASTEXITCODE) { throw "Couldn't reach GitHub." }
$commit = "$(Invoke-Program { git rev-parse HEAD })"
if ($commit -ne "$(Invoke-Program { git rev-parse origin/main })") { throw "main here and on GitHub aren't the same commit. Push or pull first." }

$tags = @(Invoke-Program { gh api "repos/$repo/git/matching-refs/tags/v$version" --jq '.[].ref' })
if ($LASTEXITCODE) { throw "Couldn't read the tags on GitHub." }
if ($tags -contains "refs/tags/v$version") { throw "v$version is already released. Raise SetupVersion in src\Window.cs." }

# The signing side builds it again and checks what's in src\. The pages are only checked by the workflow, so that has to be done.
$run = Invoke-Program { gh run list -R $repo --workflow check.yml --commit $commit --limit 1 --json 'status,conclusion,url' }
if ($LASTEXITCODE) { throw "Couldn't read the checks on GitHub." }
$run = @(($run -join "`n") | ConvertFrom-Json)[0]
if (!$run -or $run.status -ne 'completed') { throw "GitHub is still checking this commit. Run this again when it's done: https://github.com/$repo/actions" }
if ($run.conclusion -ne 'success') { throw "GitHub's checks of this commit failed: $($run.url)" }
$latest = "$(Invoke-Program { gh api repos/ACDevkit/Kerosene/releases/latest --jq .tag_name })" -replace '^v', ''
if ($latest -ne $built) { Write-Warning "Kerosene $latest is out, and $built is built in. To change that: tools\bundle_kerosene.ps1" }

& "$PSScriptRoot\tools\get_signed_installer.ps1" -Commit $commit -Version $version -Out $signed
if ($LASTEXITCODE) { throw 'There is no signed EXE, so no draft was made.' }
$sums = "Kerosene-Installer-$version-SHA256SUMS.txt"
$hash = (Get-FileHash -LiteralPath "$signed\$name" -Algorithm SHA256).Hash.ToLowerInvariant()

# The picture comes from this commit, so the draft can show it and it never changes.
$pictures = "https://raw.githubusercontent.com/$repo/$commit/docs"
[IO.File]::WriteAllText("$signed\notes.md", (Get-Notes $pictures $hash))

# A draft from an earlier run is replaced. Published releases are never touched: their tag stopped this above.
$json = Invoke-Program { gh api "repos/$repo/releases?per_page=100" }
if ($LASTEXITCODE) { throw "Couldn't read the releases on GitHub." }
$releases = ($json -join "`n") | ConvertFrom-Json
foreach ($old in $releases) {
    if (!$old.draft -or $old.tag_name -ne "v$version") { continue }
    Invoke-Program { gh api -X DELETE "repos/$repo/releases/$($old.id)" }
    if ($LASTEXITCODE) { throw "Couldn't replace the earlier draft." }
}
$url = Invoke-Program { gh release create "v$version" "$signed\$name" "$signed\$sums" --repo $repo --draft --target $commit --title "Kerosene Installer $version" --notes-file "$signed\notes.md" }
if ($LASTEXITCODE) { throw "Couldn't make the draft. Run this again." }
"Draft: $url"
'Look at it on GitHub, then choose Publish release there.'
