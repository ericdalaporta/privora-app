# Launches Privora with synthetic demo data in an isolated folder and captures each section to PNG.
# Usage: powershell -File tools\screenshots.ps1 -OutDir <folder>
param([Parameter(Mandatory = $true)][string]$OutDir, [string]$Photo = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$bin = Join-Path $root 'out\bin'
Add-Type -Path (Join-Path $bin 'Privora.Core.dll')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing

$data = Join-Path ([IO.Path]::GetTempPath()) ('privora-shots-' + [Guid]::NewGuid().ToString('N'))
$d = New-Object Privora.Core.AppData
$d.Settings.OnboardingCompleted = $true
$inc = New-Object Privora.Core.Incident
$inc.Title = 'Perfil falso com minhas fotos (exemplo)'
$inc.Platform = 'Rede Exemplo'
$inc.Type = [Privora.Core.IncidentType]::ImpersonationProfile
$inc.DiscoveredOn = (Get-Date).Date.AddDays(-6)
$inc.Links.Add('https://exemplo.invalid/perfil/falso-123')
$inc.Description = 'Dados sintéticos de demonstração.'
$r = New-Object Privora.Core.RemovalRequest
$r.Channel = 'Formulário de denúncia da Rede Exemplo'; $r.Protocol = 'EX-2026-001'
$r.SubmittedOn = (Get-Date).Date.AddDays(-5); $r.DueOn = (Get-Date).Date.AddDays(-1)
$r.Status = [Privora.Core.RequestStatus]::Submitted
$inc.Requests.Add($r)
$d.Incidents.Add($inc)
$inc2 = New-Object Privora.Core.Incident
$inc2.Title = 'Foto comum republicada sem autorização (exemplo)'; $inc2.Platform = 'Blog Exemplo'
$inc2.Type = [Privora.Core.IncidentType]::PhotoReusedWithoutPermission
$r2 = New-Object Privora.Core.RemovalRequest
$r2.Channel = 'E-mail do provedor'; $r2.SubmittedOn = (Get-Date).Date; $r2.DueOn = (Get-Date).Date.AddDays(3); $r2.Status = [Privora.Core.RequestStatus]::Submitted
$inc2.Requests.Add($r2)
$d.Incidents.Add($inc2)
(New-Object Privora.Core.SecureStore $data).Save($d)

New-Item -ItemType Directory -Force $OutDir | Out-Null
$psi = New-Object Diagnostics.ProcessStartInfo (Join-Path $bin 'Privora.exe')
$psi.UseShellExecute = $false
$psi.EnvironmentVariables['PRIVORA_DATA_DIR'] = $data
$psi.EnvironmentVariables['PRIVORA_TEST_MODE'] = '1'
$psi.EnvironmentVariables['PRIVORA_TEST_NO_BROWSER'] = '1'
$p = [Diagnostics.Process]::Start($psi)
try {
    $p.WaitForInputIdle(15000) | Out-Null
    Start-Sleep -Milliseconds 1500
    $rootEl = [Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), 'privora-main'
    $main = $rootEl.FindFirst([Windows.Automation.TreeScope]::Children, $cond)
    $hwnd = [IntPtr]$main.Current.NativeWindowHandle
    Add-Type @'
using System; using System.Runtime.InteropServices;
public static class W { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }
'@
    function Find-Id($id) {
        $c = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), $id
        for ($i = 0; $i -lt 20; $i++) { $e = $main.FindFirst([Windows.Automation.TreeScope]::Descendants, $c); if ($e) { return $e }; Start-Sleep -Milliseconds 150 }
        throw "Elemento não encontrado: $id"
    }
    function Select-Id($id) { (Find-Id $id).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300 }
    function Invoke-Id($id) { (Find-Id $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 300 }
    function Save-Shot($name) {
        [W]::SetForegroundWindow($hwnd) | Out-Null
        Start-Sleep -Milliseconds 700
        $rect = $main.Current.BoundingRectangle
        $bmp = New-Object Drawing.Bitmap ([int]$rect.Width), ([int]$rect.Height)
        $g = [Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen([int]$rect.X, [int]$rect.Y, 0, 0, $bmp.Size)
        $bmp.Save((Join-Path $OutDir ($name + '.png')), [Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
    }
    Select-Id 'nav-home'; Save-Shot 'home'
    Select-Id 'nav-search'; Save-Shot 'search-web'
    if ($Photo) {
        $box = Find-Id 'web-path'; $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Photo)
        Invoke-Id 'web-path-use'; Start-Sleep -Milliseconds 600
        $cb = Find-Id 'web-confirm'; $cb.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
        Save-Shot 'search-web-photo'
    }
    Select-Id 'search-tab-folder'; Save-Shot 'search-folder'
    Select-Id 'nav-incidents'
    $list = Find-Id 'incident-list'
    $first = $list.FindFirst([Windows.Automation.TreeScope]::Children, [Windows.Automation.Condition]::TrueCondition)
    $first.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Save-Shot 'incidents'
    Select-Id 'nav-deadlines'; Save-Shot 'deadlines'
    Select-Id 'nav-more'; Save-Shot 'more'
    foreach ($sub in 'templates', 'resources', 'privacy') { Invoke-Id ('nav-' + $sub); Save-Shot $sub; Invoke-Id 'back-more' }
}
finally {
    if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; if (-not $p.WaitForExit(5000)) { $p.Kill() } }
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host "Capturas em $OutDir"
