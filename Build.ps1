# Builds Kerosene Installer into dist\. See docs\DEVELOPING.md.
#   .\Build.ps1             Kerosene-Installer.exe
#   .\Build.ps1 -Test       the same, then every check of what's in src\
#   .\Build.ps1 -Folder x   puts the EXE in another folder, for when the one in dist\ is open
[CmdletBinding()]
param([switch]$Test, [string]$Folder)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'  # Windows PowerShell's progress bar makes downloads many times slower
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$packages = Join-Path $dist 'packages'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Use Windows x64 with .NET Framework 4.8.' }
if (!(Test-Path -LiteralPath "$root\node_modules\sharp")) { throw 'Run "npm ci" first.' }
if (!$Folder) { $Folder = $dist }
New-Item -ItemType Directory -Force -Path $packages, $Folder | Out-Null
$Folder = (Resolve-Path -LiteralPath $Folder).Path

# Downloads a file once, and only takes the one with this hash.
function Get-Pinned([string]$url, [string]$name, [string]$hash) {
    $file = Join-Path $packages $name
    if (!(Test-Path -LiteralPath $file)) {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$file.part"
        Move-Item -LiteralPath "$file.part" -Destination $file
    }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $hash) { throw "Package hash mismatch: $file" }
    $file
}

# The Kerosene release that's built in, for installing offline. Its version and hashes are in src\Release.cs.
$release = [IO.File]::ReadAllText("$root\src\Release.cs")
$kerosene = [regex]::Match($release, 'Bundled = "([^"]+)"').Groups[1].Value
$embedded = foreach ($family in 'larp', 'victory-darner') {
    $hash = [regex]::Match($release, "hashes\.Add\(`"$family`", `"([0-9a-f]{64})`"\)").Groups[1].Value
    if (!$kerosene -or !$hash) { throw "src\Release.cs doesn't say which Kerosene is built in." }
    $name = "Kerosene-$kerosene-$family.zip"
    "/resource:`"$(Get-Pinned "https://github.com/ACDevkit/Kerosene/releases/download/v$kerosene/$name" $name $hash)`",$family.zip"
}

# Microsoft's WebView2 package, and the two files of it that are carried. A new version has other files: their hashes have to
# be added on the signing side first.
$webview = '1.0.4370.26'
$package = Get-Pinned "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$webview/microsoft.web.webview2.$webview.nupkg" "microsoft.web.webview2.$webview.nupkg" '1c0dacac84b70109b3fd42f90c53a0ba942abc3a87590d7a4e0ccd86e4a06cf4'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$carried = "$dist\webview2.zip"
Remove-Item -LiteralPath $carried -ErrorAction SilentlyContinue
$from = [IO.Compression.ZipFile]::OpenRead($package)
$to = [IO.Compression.ZipFile]::Open($carried, 'Create')
try {
    foreach ($name in 'lib/net462/Microsoft.Web.WebView2.Core.dll', 'runtimes/win-x64/native/WebView2Loader.dll') {
        $file = Join-Path $packages (Split-Path $name -Leaf)
        [IO.Compression.ZipFileExtensions]::ExtractToFile($from.GetEntry($name), $file, $true)
        $sig = Get-AuthenticodeSignature -LiteralPath $file
        if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notlike 'CN=Microsoft Corporation,*') { throw "Not signed by Microsoft: $file" }
        $entry = $to.CreateEntry((Split-Path $name -Leaf), 'Optimal')
        $entry.LastWriteTime = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)  # the same input makes the same ZIP
        $s = $entry.Open(); $bytes = [IO.File]::ReadAllBytes($file); $s.Write($bytes, 0, $bytes.Length); $s.Dispose()
    }
    $terms = foreach ($name in 'LICENSE.txt', 'NOTICE.txt') {  # Microsoft asks for both to come along
        $r = New-Object IO.StreamReader($from.GetEntry($name).Open()); $r.ReadToEnd().Trim(); $r.Dispose()
    }
    [IO.File]::WriteAllText("$dist\webview2-LICENSE.txt", ($terms -join "`n`n`n"))
} finally { $from.Dispose(); $to.Dispose() }

& node "$root\tools\icon.cjs"
if ($LASTEXITCODE -ne 0) { throw 'Making the icon failed.' }

$options = @('/nologo', '/platform:x64', '/optimize+', '/codepage:65001', '/warn:4', "/win32icon:`"$dist\app.ico`"",
             "/win32manifest:`"$root\src\app.manifest`"", "/resource:`"$dist\icon.png`",icon.png",
             "/resource:`"$root\art\logo.png`",logo.png", "/resource:`"$root\art\kofi.png`",kofi.png", "/resource:`"$carried`",webview2.zip",
             "/resource:`"$root\fonts\OFL.txt`",fonts-OFL.txt", "/resource:`"$dist\webview2-LICENSE.txt`",webview2-LICENSE.txt",
             "/resource:`"$root\licenses\Lucide-LICENSE.txt`",lucide-LICENSE.txt") + $embedded
# The page, without its sample data, and the brand fonts (static instances of kerosene.gg's, renamed).
foreach ($page in 'index.html', 'app.css', 'core.js', 'flame.js', 'pages.js', 'app.js') { $options += "/resource:`"$root\ui\$page`",ui-$page" }
foreach ($font in 'display-800', 'sans-400', 'sans-600', 'sans-wide-700', 'mono-400') { $options += "/resource:`"$root\fonts\$font.woff2`",ui-$font.woff2" }
foreach ($dep in 'System', 'System.Core', 'Microsoft.CSharp', 'System.Drawing', 'System.Web.Extensions', 'System.IO.Compression', 'System.Windows.Forms') {
    $options += "/reference:`"$framework\$dep.dll`""
}
$options += "/reference:`"$packages\Microsoft.Web.WebView2.Core.dll`""
$options += "/resource:`"$root\src\News.md`",News.md"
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

$exe = "$Folder\Kerosene-Installer.exe"
$builds = @(@{ Name = 'build'; File = $compiler; Arguments = "/noconfig /target:winexe /main:KeroseneSetup.App `"/out:$exe`" `"@$dist\build.rsp`"" })
if ($Test) {
    $builds += @{ Name = 'build-engine'; File = $compiler; Arguments = "/noconfig /target:exe /main:KeroseneSetup.Tests `"/out:$dist\EngineTests.exe`" `"$root\tests\Tests.cs`" `"$root\tests\Launchers.cs`" `"$root\tests\Homes.cs`" `"$root\tests\Newest.cs`" `"@$dist\build.rsp`"" }
    $builds += @{ Name = 'build-app'; File = $compiler; Arguments = "/noconfig /target:exe /main:KeroseneSetup.BridgeTests `"/out:$dist\AppTests.exe`" `"$root\tests\app\*.cs`" `"@$dist\build.rsp`"" }
    $builds += @{ Name = 'build-stub'; File = $compiler; Arguments = "/nologo /target:winexe `"/out:$dist\TestStub.exe`" `"$root\tests\Stub.cs`"" }
    $builds += @{ Name = 'build-vicerpf-stub'; File = $compiler; Arguments = "/nologo /target:exe `"/out:$dist\VicerpfStub.exe`" `"/reference:$framework\System.Web.Extensions.dll`" `"/reference:$framework\System.IO.Compression.dll`" `"$root\tests\VicerpfStub.cs`"" }
}
Invoke-Together $builds
if ($Test) {
    $checks = @(@{ Name = 'tests-app'; File = "$dist\AppTests.exe"; Arguments = 'all' }, @{ Name = 'tests-engine'; File = "$dist\EngineTests.exe"; Arguments = '--main' })
    foreach ($part in 'nerr', 'lucia themes', 'darner', 'forks', 'shadder bogdy closing', 'coroq homes', 'more', 'hooked cnf', 'moved') {
        $checks += @{ Name = "tests-$($part -replace ' ', '-')"; File = "$dist\EngineTests.exe"; Arguments = "--launchers $part" }
    }
    Invoke-Together $checks
}
Get-FileHash -LiteralPath $exe -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLowerInvariant() + '  Kerosene-Installer.exe' }
