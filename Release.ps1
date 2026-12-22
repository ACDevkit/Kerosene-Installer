# Makes the draft release of the version in src\Window.cs, from the commit that's on main. It gets the signed EXE with
# tools\get_signed_installer.ps1. Publishing the draft is done by hand on GitHub. See "Releasing" in docs\DEVELOPING.md.
#   .\Release.ps1
$ErrorActionPreference = 'Stop'
$repo = 'ACDevkit/Kerosene-Installer'
$name = 'Kerosene-Installer.exe'
$signed = Join-Path $PSScriptRoot 'dist\signed'
Set-Location -LiteralPath $PSScriptRoot
# Windows PowerShell turns a program's error output into a stopping error under Stop, so programs are judged by exit code.
function Invoke-Program([scriptblock]$run) { $ErrorActionPreference = 'Continue'; & $run }

# What's signed is what's on GitHub's main, so this folder has to be exactly that.
if ("$(Invoke-Program { git rev-parse --abbrev-ref HEAD })" -ne 'main') { throw 'Switch to main first.' }
if (Invoke-Program { git status --porcelain }) { throw 'Commit your changes first.' }
Invoke-Program { git fetch --quiet origin main }
if ($LASTEXITCODE) { throw "Couldn't reach GitHub." }
$commit = "$(Invoke-Program { git rev-parse HEAD })"
if ($commit -ne "$(Invoke-Program { git rev-parse origin/main })") { throw "main here and on GitHub aren't the same commit. Push or pull first." }

$source = [IO.File]::ReadAllText("$PSScriptRoot\src\Window.cs")
$version = [regex]::Match($source, 'SetupVersion = "(\d{1,4}\.\d{1,4}\.\d{1,4})"').Groups[1].Value
if (!$version) { throw 'src\Window.cs has no SetupVersion.' }
$changes = [IO.File]::ReadAllText("$PSScriptRoot\CHANGELOG.md")
$notes = [regex]::Match($changes, "(?ms)^## $([regex]::Escape($version))\r?\n(.*?)(?=^## |\z)").Groups[1].Value.Trim()
if (!$notes) { throw "CHANGELOG.md has nothing about $version." }
$tags = @(Invoke-Program { gh api "repos/$repo/git/matching-refs/tags/v$version" --jq '.[].ref' })
if ($LASTEXITCODE) { throw "Couldn't read the tags on GitHub." }
if ($tags -contains "refs/tags/v$version") { throw "v$version is already released. Raise SetupVersion in src\Window.cs." }

& "$PSScriptRoot\tools\get_signed_installer.ps1" -Commit $commit -Version $version -Out $signed
if ($LASTEXITCODE) { throw 'There is no signed EXE, so no draft was made.' }
$sums = "Kerosene-Installer-$version-SHA256SUMS.txt"
$hash = (Get-FileHash -LiteralPath "$signed\$name" -Algorithm SHA256).Hash.ToLowerInvariant()

# The picture comes from this commit, so the draft can show it and it never changes.
$picture = "https://raw.githubusercontent.com/$repo/$commit/docs/header.webp"
$notes = "<img src=`"$picture`" width=`"100%`" alt=`"Kerosene Installer. Installed in a few clicks.`">`n`n" + $notes +
         "`n`n## Download`n`nGet **$name** below and open it. For Windows 10 and 11.`n`n" +
         "<sub>SHA-256: <code>$hash</code></sub>`n"
[IO.File]::WriteAllText("$signed\notes.md", $notes)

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
