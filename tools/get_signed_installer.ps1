<#
  Kerosene Installer: get a signed Kerosene-Installer.exe for one commit.

    powershell -NoProfile -ExecutionPolicy Bypass -File tools\get_signed_installer.ps1 -Commit <full commit ID> -Version 1.5.0

  It opens an issue on github.com/0x000NULL/kerosene-signing. A workflow there builds the installer from that commit of
  github.com/ACDevkit/Kerosene-Installer (npm ci, Build.ps1 -Test), looks inside it, signs it and closes the issue. This waits for
  that, downloads the EXE and its SHA256SUMS file, checks both and puts them in -Out. The commit has to be on main on GitHub.
  Nobody has to approve anything. Your gh login must be ACDevkit: requests from other accounts are ignored.

  The signature's publisher is Ethan Aldrich (the certificate's owner). The version info stays the installer's own.

  Exit codes: 0 done; 1 no signed file (the reason is printed).
#>
param(
  [Parameter(Mandatory = $true)][string]$Commit,
  [Parameter(Mandatory = $true)][string]$Version,
  [string]$Out = 'dist\signed',
  [string]$Repo = '0x000NULL/kerosene-signing',
  [int]$Minutes = 30
)
$ErrorActionPreference = 'Stop'
function Fail([string]$m) { Write-Host " $m" -ForegroundColor Red; exit 1 }
# Windows PowerShell 5.1 turns a program's error output into a stopping error under Stop: judge gh by its exit code.
function Run([scriptblock]$b) { $ErrorActionPreference = 'Continue'; & $b }

if ($Commit -cnotmatch '^[0-9a-f]{40}$') { Fail "-Commit needs the full 40-character commit ID, not '$Commit'." }
$name = 'Kerosene-Installer.exe'; $sums = "Kerosene-Installer-$Version-SHA256SUMS.txt"
foreach ($x in $name, $sums) { if (Test-Path -LiteralPath "$Out\$x") { Remove-Item -LiteralPath "$Out\$x" -Force } }

$url = "$(Run { & gh issue create -R $Repo --title "sign-installer $Commit" --body "Kerosene Installer $Version" })".Trim()
if ($LASTEXITCODE -or $url -notmatch '/issues/(\d+)$') { Fail "Couldn't ask for a signature on github.com/$Repo (above)." }
$n = $Matches[1]
Write-Host " Asked for a signed installer: $url"

$until = (Get-Date).AddMinutes($Minutes)
do {
  if ((Get-Date) -gt $until) { Fail "No answer after $Minutes minutes: $url" }
  Start-Sleep -Seconds 15
  $i = $null
  $json = Run { & gh issue view $n -R $Repo --json 'state,comments' 2>$null }
  if ($LASTEXITCODE -eq 0) { $i = ($json -join "`n") | ConvertFrom-Json }   # a lost connection: asked again
} until ($i -and $i.state -eq 'CLOSED')
$said = @($i.comments | Where-Object { $_.author.login -like 'github-actions*' } | ForEach-Object { $_.body }) -join "`n"
if ($said -notmatch 'gh run download (\d+)') { Fail "It wasn't signed. $said" }
$id = $Matches[1]

$tmp = Join-Path ([IO.Path]::GetTempPath()) "kerosene-installer-signed-$PID"
if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
try {
  Run { & gh run download $id -R $Repo -n signed -D $tmp } | Out-Host
  if ($LASTEXITCODE) { Fail "Downloading the signed file failed (above). By hand: gh run download $id -R $Repo -n signed" }
  $f = Join-Path $tmp $name
  $s = Get-AuthenticodeSignature -LiteralPath $f
  if ($s.Status -ne 'Valid') { Fail "The file that came back isn't signed: $($s.Status) $($s.StatusMessage)" }
  if ($s.SignerCertificate.Subject -notlike 'CN=Ethan Aldrich,*') { Fail "The file that came back is signed by $($s.SignerCertificate.Subject)." }
  $v = (Get-Item -LiteralPath $f).VersionInfo
  if ($v.ProductName -ne 'Kerosene Installer' -or $v.ProductVersion -ne $Version) { Fail "The file that came back is $($v.ProductName) $($v.ProductVersion), not Kerosene Installer $Version." }
  $h = (Get-FileHash -Algorithm SHA256 -LiteralPath $f).Hash.ToLower()
  if ([IO.File]::ReadAllText((Join-Path $tmp $sums)) -cne "$h  $name`n") { Fail "The checksum that came back isn't this file's." }
  New-Item -ItemType Directory -Force $Out | Out-Null
  foreach ($x in $name, $sums) { Copy-Item -LiteralPath (Join-Path $tmp $x) -Destination "$Out\$x" -Force }
} finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force } }
Write-Host " Signed: $Out\$name ($h)"
exit 0
