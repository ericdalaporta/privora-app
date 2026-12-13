# Compiles and runs the Phase 03 proof of concept with the in-box .NET Framework compiler.
$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $fw 'WPF'
$out = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
& (Join-Path $fw 'csc.exe') /nologo /target:exe /platform:anycpu /optimize+ `
    "/out:$out\Poc.exe" `
    "/r:$wpf\PresentationCore.dll" "/r:$wpf\PresentationFramework.dll" "/r:$wpf\WindowsBase.dll" `
    "/r:$fw\System.Xaml.dll" "/r:$fw\System.Security.dll" `
    (Join-Path $PSScriptRoot 'Poc.cs')
if ($LASTEXITCODE -ne 0) { throw "csc falhou ($LASTEXITCODE)" }
& "$out\Poc.exe"
exit $LASTEXITCODE
