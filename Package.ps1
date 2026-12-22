# Prepares a release from the EXE that's in dist, after it has been signed. See "Releasing" in docs\DEVELOPING.md.
# Publishes nothing: it prints the command that does.
#   .\Package.ps1             checks the signature first
#   .\Package.ps1 -Unsigned   for trying this out
[CmdletBinding()]
param([switch]$Unsigned)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'dist\Kerosene-Installer.exe'
$out = Join-Path $PSScriptRoot 'dist\release'
if (!(Test-Path -LiteralPath $exe)) { throw 'Run .\Build.ps1 -Test first.' }
$source = Get-Content -LiteralPath "$PSScriptRoot\src\Window.cs" -Raw -Encoding UTF8
$version = [regex]::Match($source, 'SetupVersion = "(\d+\.\d+\.\d+)"').Groups[1].Value
$built = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
if (!$version -or $built -ne $version) { throw "The EXE is version $built and the source is $version. Build it again." }
$signature = Get-AuthenticodeSignature -LiteralPath $exe
if (!$Unsigned) {
    if ($signature.Status -ne 'Valid') { throw "Sign the EXE first. Its signature is: $($signature.Status)." }
    if (!$signature.TimeStamperCertificate) { throw 'Sign the EXE with a timestamp, or it stops being trusted when the certificate ends.' }
    "Signed by $($signature.SignerCertificate.GetNameInfo('SimpleName', $false))"
}
$changes = Get-Content -LiteralPath "$PSScriptRoot\CHANGELOG.md" -Raw -Encoding UTF8
$notes = [regex]::Match($changes, "(?ms)^## $([regex]::Escape($version))\r?\n(.*?)(?=^## |\z)").Groups[1].Value.Trim()
if (!$notes) { throw "CHANGELOG.md has nothing about $version." }
New-Item -ItemType Directory -Force -Path $out | Out-Null
Copy-Item -LiteralPath $exe -Destination $out -Force
$hash = (Get-FileHash -LiteralPath "$out\Kerosene-Installer.exe" -Algorithm SHA256).Hash.ToLowerInvariant()
$sums = "Kerosene-Installer-$version-SHA256SUMS.txt"
$text = New-Object Text.UTF8Encoding $false
[IO.File]::WriteAllText("$out\$sums", "$hash  Kerosene-Installer.exe`n", $text)
$notes += "`n`n## Download`n`nDownload ``Kerosene-Installer.exe`` and open it. It needs Windows 10 or 11 (x64) and works from any folder.`n`n" +
          "SHA-256, also in ``$sums``:`n`n``````text`n$hash  Kerosene-Installer.exe`n```````n"
[IO.File]::WriteAllText("$out\notes.md", $notes, $text)
"$hash  Kerosene-Installer.exe"
''
'Ready in dist\release. To make a draft on GitHub:'
"gh release create v$version dist/release/Kerosene-Installer.exe dist/release/$sums --repo ACDevkit/Kerosene-Installer --title `"Kerosene Installer $version`" --notes-file dist/release/notes.md --draft"
