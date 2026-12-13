<#
.SYNOPSIS
  Reproducible build of Privora using only the in-box .NET Framework 4.8.1 toolchain (ADR-0001).
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Target all
  Targets: core, test, app, uitest, setup, engine, netprobe, vision, all (default: all = build + unit tests + package; netprobe and vision are never built by all)
#>
param(
    [ValidateSet('core', 'test', 'app', 'uitest', 'setup', 'engine', 'netprobe', 'vision', 'all')]
    [string]$Target = 'all',
    [switch]$SkipTests,
    [string]$PreviewDir = 'out\preview-vision'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

$Root = $PSScriptRoot
$Version = '0.3.0'
$Fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$Wpf = Join-Path $Fw 'WPF'
$Csc = Join-Path $Fw 'csc.exe'
$Out = Join-Path $Root 'out\bin'
$Dist = Join-Path $Root 'dist'
if (-not (Test-Path $Csc)) { throw "csc.exe do .NET Framework 4.x não encontrado em $Fw" }

$Common = @('/nologo', '/optimize+', '/warn:4', '/warnaserror+', '/platform:anycpu', '/langversion:5', '/utf8output')
$RefsCore = @(
    "/r:$Wpf\PresentationCore.dll", "/r:$Wpf\WindowsBase.dll",
    "/r:$Fw\System.Xaml.dll", "/r:$Fw\System.Security.dll", "/r:$Fw\System.Runtime.Serialization.dll",
    "/r:$Fw\System.Core.dll", "/r:$Fw\System.Xml.dll"
)
$RefsUi = $RefsCore + @("/r:$Wpf\PresentationFramework.dll", "/r:$Fw\System.Windows.Forms.dll")

function Get-Sources([string]$dir) {
    Get-ChildItem -Path (Join-Path $Root $dir) -Recurse -Filter *.cs | Sort-Object FullName | ForEach-Object { $_.FullName }
}

function Invoke-Csc([string[]]$argList) {
    & $Csc @argList
    if ($LASTEXITCODE -ne 0) { throw "Falha de compilação (csc saiu com $LASTEXITCODE)" }
}

function Assert-NoNetworkApis {
    # CA11 / ADR-0004: the shipped code must not contain network client APIs.
    $pattern = '\b(WebClient|HttpClient|HttpWebRequest|WebRequest|TcpClient|UdpClient|Socket|Dns\.|FtpWebRequest|SmtpClient|ServicePointManager)\b'
    $hits = Get-ChildItem (Join-Path $Root 'src') -Recurse -Filter *.cs | Select-String -Pattern $pattern
    if ($hits) { $hits | ForEach-Object { Write-Host $_ }; throw 'APIs de rede encontradas no código distribuído (proibido pela ADR-0004).' }
    Write-Host 'Verificação estática: nenhuma API de rede em src/.'
}

function Assert-NoNetworkInBinaries([string[]]$files) {
    # CA11 on the compiled output: referenced type names live in the metadata #Strings heap (UTF-8).
    $names = 'WebClient', 'HttpClient', 'HttpWebRequest', 'WebRequest', 'TcpClient', 'UdpClient', 'System.Net.Sockets', 'FtpWebRequest', 'SmtpClient', 'Dns'
    foreach ($f in $files) {
        $text = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($f))
        foreach ($n in $names) {
            if ($text -match ('\x00' + [regex]::Escape($n) + '\x00')) { throw "Binário $f referencia '$n' (proibido pela ADR-0004)." }
        }
    }
    Write-Host ('Verificação de binários: nenhuma referência de rede em ' + (($files | ForEach-Object { Split-Path $_ -Leaf }) -join ', ') + '.')
}

function Build-Core {
    New-Item -ItemType Directory -Force $Out | Out-Null
    Assert-NoNetworkApis
    Invoke-Csc ($Common + $RefsCore + @('/target:library', "/out:$Out\Privora.Core.dll") + (Get-Sources 'src\Privora.Core'))
    Write-Host 'OK  Privora.Core.dll'
}

function Build-Tests {
    Invoke-Csc ($Common + $RefsCore + @('/target:exe', "/r:$Out\Privora.Core.dll", "/out:$Out\Privora.Tests.exe") + (Get-Sources 'tests\Privora.Tests'))
    Write-Host 'OK  Privora.Tests.exe'
}

function Invoke-UnitTests {
    $env:PRIVORA_DATA_DIR = Join-Path ([IO.Path]::GetTempPath()) ('privora-unit-' + [Guid]::NewGuid().ToString('N'))
    $env:PRIVORA_TEST_MODE = '1'
    try {
        & "$Out\Privora.Tests.exe"
        if ($LASTEXITCODE -ne 0) { throw "Testes unitários/integração falharam ($LASTEXITCODE)" }
    }
    finally { Remove-Item Env:\PRIVORA_DATA_DIR, Env:\PRIVORA_TEST_MODE -ErrorAction SilentlyContinue }
}

function Build-App {
    $icon = Join-Path $Root 'assets\privora.ico'
    if (-not (Test-Path $icon)) { & (Join-Path $Root 'tools\make-icon.ps1') -OutFile $icon }
    Invoke-Csc ($Common + $RefsUi + @('/target:winexe', "/win32icon:$icon", "/r:$Out\Privora.Core.dll", "/out:$Out\Privora.exe") + (Get-Sources 'src\Privora.App'))
    Copy-Item (Join-Path $Root 'src\Privora.App\App.config') "$Out\Privora.exe.config" -Force
    foreach ($f in 'LICENSE.txt', 'THIRD_PARTY_NOTICES.txt') { Copy-Item (Join-Path $Root $f) $Out -Force } # same layout as the installed app
    Write-Host 'OK  Privora.exe'
}

function Build-UiTests {
    $uia = @("/r:$Wpf\UIAutomationClient.dll", "/r:$Wpf\UIAutomationTypes.dll")
    Invoke-Csc ($Common + $RefsCore + $uia + @('/target:exe', "/r:$Out\Privora.Core.dll", "/out:$Out\Privora.UiTests.exe") + (Get-Sources 'tests\Privora.UiTests')) # Core: synthetic ADR-0014 hand-off
    Write-Host 'OK  Privora.UiTests.exe'
}

function Build-Engine {
    # Command-line engine and benchmark (ADR-0009). Not part of the installer; same no-network rule.
    Invoke-Csc ($Common + $RefsCore + @('/target:exe', "/r:$Out\Privora.Core.dll", "/out:$Out\Privora.Engine.exe") + (Get-Sources 'src\Privora.Engine'))
    Assert-NoNetworkInBinaries @("$Out\Privora.Core.dll", "$Out\Privora.Engine.exe")
    Write-Host 'OK  Privora.Engine.exe'
}

function Build-NetProbe([string]$dir = (Join-Path $Root 'out\netprobe')) {
    # ADR-0011: isolated network test tool, outside src/ (the no-network checks of src/ and of the shipped binaries still apply).
    # Never part of 'all' or of the installer.
    New-Item -ItemType Directory -Force $dir | Out-Null
    if ((Resolve-Path $Out).Path -ne (Resolve-Path $dir).Path) { Copy-Item "$Out\Privora.Core.dll" $dir -Force }
    Invoke-Csc ($Common + $RefsCore + @("/r:$Fw\System.Web.Extensions.dll", '/target:exe', "/r:$dir\Privora.Core.dll", "/out:$dir\Privora.NetProbe.exe") + (Get-Sources 'tools\netprobe'))
    Write-Host "OK  $dir\Privora.NetProbe.exe (ferramenta isolada com rede; fora do instalador)"
}

function Build-VisionPreview {
    # ADR-0013: separate helper "Buscar na internet" + portable preview. Never part of 'all' or of the installer.
    $np = $Out
    $dir = Join-Path $Root $PreviewDir
    New-Item -ItemType Directory -Force $dir | Out-Null
    Invoke-Csc ($Common + $RefsCore + @("/r:$Fw\System.Windows.Forms.dll", "/r:$Fw\System.Drawing.dll", "/r:$Fw\System.Web.Extensions.dll",
        '/target:winexe', "/r:$np\Privora.Core.dll", "/r:$np\Privora.NetProbe.exe", "/out:$dir\Privora.VisionHelper.exe") + (Get-Sources 'tools\vision-helper'))
    foreach ($f in 'Privora.exe', 'Privora.exe.config', 'Privora.Core.dll') { Copy-Item "$Out\$f" $dir -Force }
    Copy-Item "$np\Privora.NetProbe.exe" $dir -Force
    Copy-Item (Join-Path $Root 'tools\netprobe\controles-vision.tsv') $dir -Force
    $ctl = Join-Path $Root 'out\controles-publicos'
    if (Test-Path $ctl) { Copy-Item $ctl $dir -Recurse -Force }
    Copy-Item (Join-Path $Root 'tools\vision-helper\fixtures') $dir -Recurse -Force
    Assert-NoNetworkInBinaries @("$dir\Privora.Core.dll", "$dir\Privora.exe")
    Write-Host "OK  $dir (prévia portátil: Privora.exe + auxiliar Privora.VisionHelper.exe; fora do instalador)"
}

function Build-Setup {
    $stage = Join-Path $Root 'out\stage'
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Force $stage | Out-Null
    foreach ($f in 'Privora.exe', 'Privora.exe.config', 'Privora.Core.dll') { Copy-Item "$Out\$f" $stage }
    foreach ($f in 'LICENSE.txt', 'THIRD_PARTY_NOTICES.txt') { Copy-Item (Join-Path $Root $f) $stage }
    $zip = Join-Path $Root 'out\payload.zip'
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

    New-Item -ItemType Directory -Force $Dist | Out-Null
    $setupExe = Join-Path $Dist "Privora-Setup-$Version.exe"
    $icon = Join-Path $Root 'assets\privora.ico'
    $refs = $RefsUi + @("/r:$Fw\System.IO.Compression.dll", "/r:$Fw\System.IO.Compression.FileSystem.dll")
    Invoke-Csc ($Common + $refs + @('/target:winexe', "/win32icon:$icon", "/win32manifest:$Root\src\Privora.Setup\app.manifest",
        "/resource:$zip,Privora.Payload.zip", "/out:$setupExe") + (Get-Sources 'src\Privora.Setup'))
    Assert-NoNetworkInBinaries @("$Out\Privora.Core.dll", "$Out\Privora.exe", $setupExe)
    $hash = (Get-FileHash $setupExe -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  Privora-Setup-$Version.exe" | Out-File (Join-Path $Dist 'SHA256SUMS.txt') -Encoding ascii
    Write-Host "OK  $setupExe"
    Write-Host "SHA-256 $hash"
}

switch ($Target) {
    'core'   { Build-Core }
    'test'   { Build-Core; Build-Tests; Invoke-UnitTests }
    'app'    { Build-Core; Build-App }
    'uitest' { Build-Core; Build-App; Build-UiTests }
    'setup'  { Build-Core; Build-App; Build-Setup }
    'engine' { Build-Core; Build-Engine }
    'netprobe' { Build-Core; Build-NetProbe }
    'vision'   { $script:Out = Join-Path $Root ($PreviewDir + '-bin'); Build-Core; Build-App; Build-NetProbe $Out; Build-VisionPreview }
    'all'    {
        Build-Core; Build-Tests
        if (-not $SkipTests) { Invoke-UnitTests }
        Build-App; Build-UiTests; Build-Engine; Build-Setup
    }
}
