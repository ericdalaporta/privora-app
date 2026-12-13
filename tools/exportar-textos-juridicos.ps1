<#
  Exporta, com um caso SINTÉTICO, os textos do Privora que dependem de revisão jurídica:
  modelos de notificação, checklist de remoção, referências legais do dossiê, canais de ajuda e um dossiê de exemplo.
  Não lê dados do app, não usa rede e não envia nada. Requer `build.ps1 -Target core` (usa out\bin\Privora.Core.dll).
  Uso: powershell -NoProfile -ExecutionPolicy Bypass -File tools\exportar-textos-juridicos.ps1 [-OutDir docs\revisao-juridica]
#>
param([string]$OutDir = (Join-Path (Split-Path $PSScriptRoot) 'docs\revisao-juridica'))
$ErrorActionPreference = 'Stop'
$dll = Join-Path (Split-Path $PSScriptRoot) 'out\bin\Privora.Core.dll'
if (-not (Test-Path $dll)) { throw "Compile antes: build.ps1 -Target core" }
Add-Type -Path $dll
New-Item -ItemType Directory -Force $OutDir | Out-Null

$today = [DateTime]::new(2026, 12, 12)
$inc = New-Object Privora.Core.Incident
$inc.Title = 'Caso sintético de exemplo'
$inc.Type = [Privora.Core.IncidentType]::IntimateImageNonConsensual
$inc.Platform = 'Rede Exemplo'
$inc.Description = 'Descrição sintética: uma foto íntima foi publicada sem consentimento em um perfil falso.'
$inc.Links.Add('https://exemplo.invalid/post/123')
$inputs = New-Object Privora.Core.NoticeInputs
$inputs.RequesterName = '[NOME DA PESSOA]'; $inputs.ContactEmail = '[E-MAIL]'; $inputs.Recipient = '[PROVEDOR]'

$sb = New-Object Text.StringBuilder
function Add([string]$t) { [void]$sb.AppendLine($t) }
Add '# Textos do Privora para revisão jurídica'
Add ''
Add ('Gerado em ' + (Get-Date -Format 'yyyy-MM-dd') + ' a partir do Privora ' + [Privora.Core.AppInfo]::Version + ', com um caso **sintético** (nomes entre colchetes são campos que a pessoa preenche).')
Add ''
Add '## 1. Modelos de notificação'
foreach ($t in [Privora.Core.NoticeTemplates]::All) {
    $r = [Privora.Core.NoticeTemplates]::Render($t.Id, $inc, $inputs, $today)
    Add ''; Add ('### ' + $t.Name); Add ''; Add ('Quando usar: ' + $t.WhenToUse); Add ''
    Add ('**Assunto:** ' + $r.Subject); Add ''; Add '```text'; Add $r.Body; Add '```'
    if ($r.Warnings.Count -gt 0) { Add ''; Add 'Avisos mostrados à pessoa:'; foreach ($w in $r.Warnings) { Add ('- ' + $w) } }
}
Add ''; Add '## 2. Checklist guiado de remoção (imagem íntima)'
foreach ($s in [Privora.Core.RemovalChecklist]::For($inc)) {
    Add ''; Add ('### ' + $s.Title); Add $s.What
    Add ('- Canal: ' + $s.Channel); Add ('- Link: ' + $(if ($s.Url) { $s.Url } else { '(nenhum)' }) + ' — ' + $s.LinkNote)
}
Add ''; Add ('Nota jurídica do checklist: ' + [Privora.Core.RemovalChecklist]::LegalNote)
Add ''; Add '## 3. Referências legais usadas no dossiê'
foreach ($ty in [Enum]::GetValues([Privora.Core.IncidentType])) {
    $refs = [Privora.Core.Dossier]::References($ty)
    if ($refs.Count -eq 0) { continue }
    Add ''; Add ('### Tipo de caso: ' + $ty)
    foreach ($l in $refs) { Add ('- **' + $l.Law + '**: ' + $l.Summary + ' Relevância: ' + $l.Relevance + ' (fonte: ' + $l.Source + ')') }
    Add ('- Nota: ' + [Privora.Core.Dossier]::ReferencesNote($ty))
}
Add ''; Add '## 4. Canais de ajuda e remoção (catálogo)'
foreach ($e in [Privora.Core.ResourceCatalog]::Entries) {
    Add ''; Add ('### ' + $e.Name + ' (' + $e.Organization + ')')
    Add $e.Description
    Add ('- Quem pode usar: ' + $e.WhoCanUse); Add ('- O que recebe: ' + $e.WhatItReceives); Add ('- Custo: ' + $e.Cost)
    if ($e.Url) { Add ('- Site: ' + $e.Url) }; if ($e.Phone) { Add ('- Telefone: ' + $e.Phone) }
}
$md = Join-Path $OutDir 'TEXTOS.md'
[IO.File]::WriteAllText($md, $sb.ToString(), (New-Object Text.UTF8Encoding $false))

$di = New-Object Privora.Core.DossierInputs
$di.PersonName = '[NOME DA PESSOA]'; $di.WantsRemoval = $true; $di.WantsGuidance = $true
$integrity = New-Object 'System.Collections.Generic.Dictionary[Privora.Core.EvidenceRef,Privora.Core.EvidenceService+VerifyResult]'
$html = [Privora.Core.Dossier]::Html($inc, $di, $today, $integrity)
[IO.File]::WriteAllText((Join-Path $OutDir 'dossie-exemplo.html'), $html, (New-Object Text.UTF8Encoding $false))
Write-Host "OK  $md"
Write-Host ("OK  " + (Join-Path $OutDir 'dossie-exemplo.html'))