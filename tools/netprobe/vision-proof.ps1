<#
.SYNOPSIS
  Prova real do Cloud Vision Web Detection com os controles PÚBLICOS fixados por SHA-1 em controles-vision.tsv
  (7 positivos de origem conhecida e 1 negativo sintético). Não depende do contato da Wikimedia e nunca usa imagens pessoais.
.DESCRIPTION
  Ordem, sempre, toda feita pelo Privora.NetProbe:
   1. (opcional, -From) copia para -Controls só os arquivos cujos bytes batem com o manifesto (sem rede).
   2. Integridade: cada controle é localizado pelo SHA-1; faltando ou alterado, PARA (código 1). Nada é enviado.
   3. Sem -Send: simulação (código 4). Com -Send e sem a credencial "Privora/GoogleVision": PARA (código 6) antes da
      rede; isso não é "sem correspondências".
   4. Com -Send e credencial: uma consulta por controle (8 unidades da cota grátis). Resultados em resultados.tsv e
      urls.tsv, com URL de página separada de URL de arquivo e "não pesquisado" separado de "sem correspondências".
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\netprobe\vision-proof.ps1 -Out .\docs\engine\results\vision-real -Send
#>
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Controls,
    [string]$From,
    [switch]$Send
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$np = Join-Path $root 'out\netprobe\Privora.NetProbe.exe'
$manifest = Join-Path $PSScriptRoot 'controles-vision.tsv'
if (-not (Test-Path $np)) { throw "Compile antes: build.ps1 -Target netprobe" }
if (-not $Controls) { $Controls = Join-Path $root 'out\controles-publicos' }
New-Item -ItemType Directory -Force $Out | Out-Null

if ($From) {
    & $np vision-controls --manifest $manifest --from $From --to $Controls --out (Join-Path $Out 'controles')
    if ($LASTEXITCODE -ne 0) { Write-Host 'PARADO: controles de origem incompletos ou alterados. Nada foi enviado.'; exit 1 }
}

$sendArg = @(); if ($Send) { $sendArg = @('--send') }
& $np vision-batch --manifest $manifest --controls $Controls --out $Out @sendArg
$rc = $LASTEXITCODE
Write-Host ''
Write-Host 'Códigos: 0 = todos os controles como esperado; 2 = pesquisa feita, algum controle fora do esperado; 1 = controles ausentes ou alterados (nada enviado); 4 = simulação (nada enviado); 6 = bloqueado sem credencial (nada enviado); 5 = não foi possível pesquisar; 3 = falha de rede.'
Write-Host ("vision-batch: rc={0}" -f $rc)
exit $rc
