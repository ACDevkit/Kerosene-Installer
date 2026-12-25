# Builds Kerosene Installer into dist\. See docs\DEVELOPING.md.
#   .\Build.ps1             Kerosene-Installer.exe and the HTML preview
#   .\Build.ps1 -Test       the same, then every check
[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'  # Windows PowerShell's progress bar makes downloads many times slower
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$packages = Join-Path $dist 'packages'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Use Windows x64 with .NET Framework 4.8.' }
if (!(Test-Path -LiteralPath "$root\node_modules\sharp")) { throw 'Run "npm ci" first.' }
New-Item -ItemType Directory -Force -Path $packages | Out-Null

# The Kerosene release that's built in, for installing offline. The same version and hashes are in src\Release.cs.
$kerosene = '0.15.0-alpha'
$digests = @{
    'larp'='480609eb6048bfa68319c38ed4b0310e8ff0346d68ae27d82520bc67fb3f90bc'
    'victory-darner'='81c969857d45c5081376b77d2fdc1965701e415bd3a9864126dd71951efe7224'
}
$embedded = @()
foreach ($family in $digests.Keys) {
    $name = "Kerosene-$kerosene-$family.zip"
    $file = Join-Path $packages $name
    if (!(Test-Path -LiteralPath $file)) {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri "https://github.com/ACDevkit/Kerosene/releases/download/v$kerosene/$name" -OutFile "$file.part"
        Move-Item -LiteralPath "$file.part" -Destination $file
    }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $digests[$family]) { throw "Package hash mismatch: $file" }
    $embedded += "/resource:`"$file`",$family.zip"
}

& node "$root\preview\package.cjs"
if ($LASTEXITCODE -ne 0) { throw 'Preview packaging failed.' }

$options = @('/nologo', '/platform:x64', '/optimize+', '/codepage:65001', '/warn:4', "/win32icon:`"$dist\app.ico`"",
             "/win32manifest:`"$root\src\app.manifest`"", "/resource:`"$dist\icon.png`",icon.png",
             "/resource:`"$root\art\logo.png`",logo.png", "/resource:`"$root\fonts\OFL.txt`",fonts-OFL.txt") + $embedded
# The rail's moving wall: panels of the menu, cut by preview\package.cjs (docs\DESIGN.md).
foreach ($panel in 'main', 'search', 'favorites', 'weapons', 'spawner', 'sports', 'car', 'duke', 'about') {
    $options += "/resource:`"$dist\panel-$panel.png`",panel-$panel.png"
}
# The brand fonts (static instances of kerosene.gg's, renamed): see docs\DESIGN.md.
foreach ($font in 'display-800', 'sans-400', 'sans-600', 'sans-wide-700', 'mono-400') {
    $options += "/resource:`"$root\fonts\$font.ttf`",font-$font.ttf"
}
foreach ($dep in 'System', 'System.Core', 'Microsoft.CSharp', 'System.Xaml', 'System.Web.Extensions', 'System.IO.Compression',
                 'System.Windows.Forms', 'WPF\WindowsBase', 'WPF\PresentationCore', 'WPF\PresentationFramework') {
    $options += "/reference:`"$framework\$dep.dll`""
}
$options += Get-ChildItem -LiteralPath "$root\src" -Filter '*.cs' | Sort-Object Name | ForEach-Object { "`"$($_.FullName)`"" }
Set-Content -LiteralPath "$dist\build.rsp" -Value $options -Encoding UTF8

# Runs programs side by side, shows what each said, and stops the build when one fails.
function Invoke-Together([hashtable[]]$jobs) {
    foreach ($job in $jobs) {
        $job.Log = Join-Path $dist ($job.Name + '.log')
        $job.Process = Start-Process -FilePath $job.File -ArgumentList $job.Arguments -NoNewWindow -PassThru -RedirectStandardOutput $job.Log -RedirectStandardError "$($job.Log).err"
        $null = $job.Process.Handle  # keeps its exit code readable
    }
    $failed = @()
    foreach ($job in $jobs) {
        $job.Process.WaitForExit()
        Get-Content -LiteralPath $job.Log, "$($job.Log).err" | Where-Object { $_ -notmatch '^PASS ' } | Out-Host
        if ($job.Process.ExitCode -ne 0) { $failed += $job.Name }
    }
    if ($failed) { throw "Failed: $($failed -join ', ')." }
}

$exe = "$dist\Kerosene-Installer.exe"
$builds = @(@{ Name = 'build'; File = $compiler; Arguments = "/noconfig /target:winexe /main:KeroseneSetup.Program `"/out:$exe`" `"@$dist\build.rsp`"" })
if ($Test) {
    $builds += @{ Name = 'build-tests'; File = $compiler; Arguments = "/noconfig /target:exe /main:KeroseneSetup.Tests `"/out:$dist\InstallerTests.exe`" `"$root\tests\Tests.cs`" `"$root\tests\Launchers.cs`" `"@$dist\build.rsp`"" }
    $builds += @{ Name = 'build-stub'; File = $compiler; Arguments = "/nologo /target:winexe `"/out:$dist\TestStub.exe`" `"$root\tests\Stub.cs`"" }
}
Invoke-Together $builds
if ($Test) {
    $checks = @(@{ Name = 'tests'; File = "$dist\InstallerTests.exe"; Arguments = '--main' },
                @{ Name = 'preview'; File = 'node'; Arguments = "`"$root\preview\check.cjs`"" })
    foreach ($part in 'nerr', 'lucia themes', 'darner', 'forks', 'shadder bogdy closing') {
        $checks += @{ Name = "tests-$($part -replace ' ', '-')"; File = "$dist\InstallerTests.exe"; Arguments = "--launchers $part" }
    }
    Invoke-Together $checks
}
Get-FileHash -LiteralPath $exe -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLowerInvariant() + '  Kerosene-Installer.exe' }
