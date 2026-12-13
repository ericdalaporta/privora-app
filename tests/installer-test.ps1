<#
  Automated installer test in an isolated temp folder (no shortcuts, no registry, synthetic data only).
  Covers: silent install, file set, app launch, upgrade over existing install, refusal while app is running,
  uninstall removing only manifest files, optional data wipe limited to Privora files, temp uninstaller cleanup.
  With -Previous <setup antigo>, also checks a real upgrade from that version, keeping the user's data.
  With -Previous, the older version also writes a real synthetic data file that the new version must read.
  Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tests\installer-test.ps1 [-Setup dist\Privora-Setup-0.3.0.exe] [-Previous <Privora-Setup-0.2.0.exe>]
#>
param([string]$Setup = (Join-Path (Split-Path $PSScriptRoot) 'dist\Privora-Setup-0.3.0.exe'), [string]$Previous = '')
$ErrorActionPreference = 'Stop'
$script:pass = 0; $script:fail = 0
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { $script:pass++; Write-Host "PASS  $name" } else { $script:fail++; Write-Host "FAIL  $name $detail" }
}
function Run-Setup([string[]]$argList) {
    $p = Start-Process -FilePath $Setup -ArgumentList $argList -PassThru -Wait -WindowStyle Hidden
    return $p.ExitCode
}
function Wait-Until([scriptblock]$cond, [int]$ms = 20000) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $ms) { if (& $cond) { return $true }; Start-Sleep -Milliseconds 250 }
    return $false
}

$T = Join-Path ([IO.Path]::GetTempPath()) ('privora-setup-test-' + [Guid]::NewGuid().ToString('N'))
$dir = Join-Path $T 'Programas de Ação\Privora' # spaces and accents in the install path
$data = Join-Path $T 'data'
New-Item -ItemType Directory -Force $T | Out-Null
$env:PRIVORA_DATA_DIR = $data
$env:PRIVORA_TEST_MODE = '1'
$tempBefore = @(Get-ChildItem ([IO.Path]::GetTempPath()) -Filter 'privora-uninstall-*.exe' -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
$app = $null
try {
    Check 'Instalador existe' (Test-Path $Setup)
    $sizeKb = [int]((Get-Item $Setup).Length / 1KB)
    Write-Host "      tamanho do instalador: $sizeKb KB"

    $code = Run-Setup @('/silent', "`"/dir:$dir`"", '/noshortcuts', '/noregistry')
    Check 'Instalação silenciosa retorna 0' ($code -eq 0) "(código $code)"
    $expected = 'Privora.exe', 'Privora.exe.config', 'Privora.Core.dll', 'LICENSE.txt', 'THIRD_PARTY_NOTICES.txt', 'Uninstall.exe', 'install.manifest'
    $missing = @($expected | Where-Object { -not (Test-Path (Join-Path $dir $_)) })
    Check 'Todos os arquivos instalados' ($missing.Count -eq 0) ("faltando: " + ($missing -join ', '))
    $extra = @(Get-ChildItem $dir -File | Where-Object { $expected -notcontains $_.Name } | ForEach-Object { $_.Name })
    Check 'Nada além do previsto (auxiliar com rede fora do instalador)' ($extra.Count -eq 0 -and -not (Test-Path (Join-Path $dir 'Privora.VisionHelper.exe'))) ("extras: " + ($extra -join ', '))

    $app = Start-Process -FilePath (Join-Path $dir 'Privora.exe') -PassThru
    $started = Wait-Until { $app.Refresh(); $app.MainWindowHandle -ne [IntPtr]::Zero } 15000
    Check 'Aplicativo instalado abre janela' ($started -and -not $app.HasExited)

    $code = Run-Setup @('/silent', "`"/dir:$dir`"", '/noshortcuts', '/noregistry')
    Check 'Instalação recusada com o app aberto (código 3)' ($code -eq 3) "(código $code)"
    Check 'Recusa não removeu arquivos' (Test-Path (Join-Path $dir 'Privora.exe'))
    $u = Start-Process -FilePath (Join-Path $dir 'Uninstall.exe') -ArgumentList @('/uninstall', '/silent', '/noshortcuts', '/noregistry') -PassThru -Wait -WindowStyle Hidden
    Check 'Desinstalação silenciosa com app aberto retorna 3' ($u.ExitCode -eq 3) "(código $($u.ExitCode))"
    Check 'Nada removido com app aberto' ((Test-Path (Join-Path $dir 'Privora.exe')) -and (Test-Path (Join-Path $dir 'Uninstall.exe')))
    $app.Kill(); $app.WaitForExit(5000) | Out-Null; $app = $null

    # rollback: a locked file makes the upgrade fail; the previous installation must stay intact
    $coreDll = Join-Path $dir 'Privora.Core.dll'
    $hashBefore = (Get-FileHash $coreDll).Hash
    $lock = [IO.File]::Open($coreDll, 'Open', 'Read', 'None')
    try { $code = Run-Setup @('/silent', "`"/dir:$dir`"", '/noshortcuts', '/noregistry') } finally { $lock.Dispose() }
    Check 'Atualização com arquivo travado falha' ($code -ne 0) "(código $code)"
    $intact = ($missing = @($expected | Where-Object { -not (Test-Path (Join-Path $dir $_)) })).Count -eq 0
    Check 'Rollback preserva a instalação anterior' ($intact -and (Get-FileHash $coreDll).Hash -eq $hashBefore) ("faltando: " + ($missing -join ', '))
    Check 'Sem pasta de backup residual' (@(Get-ChildItem $dir -Directory -Force -Filter '.privora-backup-*').Count -eq 0)

    $code = Run-Setup @('/silent', "`"/dir:$dir`"", '/noshortcuts', '/noregistry')
    Check 'Atualização sobre instalação existente retorna 0' ($code -eq 0) "(código $code)"

    # user file in install dir must survive; Privora data must be wiped; unrelated file in data dir must survive
    Set-Content (Join-Path $dir 'nota-usuario.txt') 'arquivo do usuario' -Encoding utf8
    New-Item -ItemType Directory -Force (Join-Path $data 'logs') | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $data 'privora.dat'), [byte[]](1..64))
    (Get-Item (Join-Path $data 'privora.dat')).IsReadOnly = $true   # read-only must still be wiped
    [IO.File]::WriteAllBytes((Join-Path $data 'privora.dat.ilegivel-20261211-000000'), [byte[]](1..16))
    [IO.File]::WriteAllBytes((Join-Path $data 'privora.dat.senha-esquecida-20261212-000000'), [byte[]](1..16)) # ADR-0015 parked file
    Set-Content (Join-Path $data 'logs\privora.log') 'x' -Encoding ascii
New-Item -ItemType Directory -Force (Join-Path $data 'ponte') | Out-Null
[IO.File]::WriteAllBytes((Join-Path $data 'ponte\resultados.bin'), [byte[]](1..16)) # ADR-0014 hand-off (synthetic bytes)
    Set-Content (Join-Path $data 'outro-arquivo.txt') 'nao apagar' -Encoding ascii

    $p = Start-Process -FilePath (Join-Path $dir 'Uninstall.exe') -ArgumentList @('/uninstall', '/silent', '/noshortcuts', '/noregistry', '/removedata') -PassThru -Wait -WindowStyle Hidden
    Check 'Desinstalador inicial retorna 0' ($p.ExitCode -eq 0) "(código $($p.ExitCode))"
    $gone = Wait-Until { -not (Test-Path (Join-Path $dir 'Privora.exe')) -and -not (Test-Path (Join-Path $dir 'Uninstall.exe')) }
    Check 'Arquivos do programa removidos' $gone
    Check 'Arquivo do usuário na pasta preservado' (Test-Path (Join-Path $dir 'nota-usuario.txt'))
    Check 'Manifesto removido' (-not (Test-Path (Join-Path $dir 'install.manifest')))
    Check 'Dados do Privora apagados (inclui somente leitura, quarentena e senha esquecida)' (-not (Test-Path (Join-Path $data 'privora.dat')) -and -not (Test-Path (Join-Path $data 'logs')) -and -not (Test-Path (Join-Path $data 'ponte')) -and @(Get-ChildItem $data -Filter 'privora.dat*').Count -eq 0)
    Check 'Arquivo alheio na pasta de dados preservado' (Test-Path (Join-Path $data 'outro-arquivo.txt'))

    # clean reinstall + uninstall keeping data: folder fully removed
    Remove-Item (Join-Path $dir 'nota-usuario.txt')
    [IO.File]::WriteAllBytes((Join-Path $data 'privora.dat'), [byte[]](1..64))
    $code = Run-Setup @('/silent', "`"/dir:$dir`"", '/noshortcuts', '/noregistry')
    Check 'Reinstalação retorna 0' ($code -eq 0)
    Start-Process -FilePath (Join-Path $dir 'Uninstall.exe') -ArgumentList @('/uninstall', '/silent', '/noshortcuts', '/noregistry') -Wait -WindowStyle Hidden | Out-Null
    Check 'Pasta de instalação removida por completo' (Wait-Until { -not (Test-Path $dir) })
    Check 'Dados mantidos quando não solicitado apagar' (Test-Path (Join-Path $data 'privora.dat'))

    if ($Previous) {
        # real upgrade from an older release: version changes, the user's data file is untouched
        $code = Start-Process -FilePath $Previous -ArgumentList @('/silent', "`"/dir:$dir`"", '/noshortcuts', '/noregistry') -PassThru -Wait -WindowStyle Hidden
        Check 'Versão anterior instala' ($code.ExitCode -eq 0) "(código $($code.ExitCode))"
        $oldVer = (Get-Item (Join-Path $dir 'Privora.exe')).VersionInfo.ProductVersion
        # the older version writes a real data file (synthetic case) with its own Privora.Core.dll, in a separate process
        Remove-Item (Join-Path $data 'privora.dat') -Force
        $core = Join-Path $dir 'Privora.Core.dll'
        $mk = "Add-Type -Path '$core'; `$d = New-Object Privora.Core.AppData; `$d.Settings.OnboardingCompleted = `$true; `$i = New-Object Privora.Core.Incident; `$i.Title = 'Caso sintetico UPG7'; `$d.Incidents.Add(`$i); (New-Object Privora.Core.SecureStore '$data').Save(`$d)"
        powershell -NoProfile -Command $mk
        Check "Versão $oldVer grava dados sintéticos reais" (Test-Path (Join-Path $data 'privora.dat'))
        $dataHash = (Get-FileHash (Join-Path $data 'privora.dat')).Hash
        $code = Run-Setup @('/silent', "`"/dir:$dir`"", '/noshortcuts', '/noregistry')
        $newVer = (Get-Item (Join-Path $dir 'Privora.exe')).VersionInfo.ProductVersion
        Check "Atualização $oldVer -> $newVer retorna 0" ($code -eq 0 -and $oldVer -ne $newVer) "(código $code)"
        Check 'Dados preservados na atualização de versão' ((Get-FileHash (Join-Path $data 'privora.dat')).Hash -eq $dataHash)
        $rd = "Add-Type -Path '$core'; (New-Object Privora.Core.SecureStore '$data').Load().Incidents[0].Title"
        $title = (powershell -NoProfile -Command $rd | Select-Object -Last 1)
        Check "Versão $newVer lê os dados da $oldVer" ($title -eq 'Caso sintetico UPG7') "(lido: $title)"
        $app = Start-Process -FilePath (Join-Path $dir 'Privora.exe') -PassThru
        $started = Wait-Until { $app.Refresh(); $app.MainWindowHandle -ne [IntPtr]::Zero } 15000
        Check 'Versão nova abre com os dados antigos' ($started -and -not $app.HasExited)
        $app.Kill(); $app.WaitForExit(5000) | Out-Null; $app = $null
        Start-Process -FilePath (Join-Path $dir 'Uninstall.exe') -ArgumentList @('/uninstall', '/silent', '/noshortcuts', '/noregistry') -Wait -WindowStyle Hidden | Out-Null
        Check 'Desinstalação após atualização remove a pasta' (Wait-Until { -not (Test-Path $dir) })
    }

    $cleaned = Wait-Until {
        $now = @(Get-ChildItem ([IO.Path]::GetTempPath()) -Filter 'privora-uninstall-*.exe' -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName } | Where-Object { $tempBefore -notcontains $_ })
        $now.Count -eq 0
    } 15000
    Check 'Cópia temporária do desinstalador removida' $cleaned
}
finally {
    if ($app -and -not $app.HasExited) { $app.Kill() }
    Remove-Item Env:\PRIVORA_DATA_DIR, Env:\PRIVORA_TEST_MODE -ErrorAction SilentlyContinue
    Remove-Item $T -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host ""
Write-Host "Instalador: $script:pass passaram, $script:fail falharam"
exit $script:fail
