# Trocar de aba deve deixar o editor pronto para digitar SEM clicar na area de
# escrita (mesmo comportamento de criar aba nova): clica no cabecalho da aba,
# digita via teclado REAL e le o texto pelo UIA (ValuePattern) do editor visivel.
# Tambem confirma que o texto foi para a aba certa (volta para a primeira aba e
# le o conteudo de novo). Requisitos: pacote de desenvolvimento instalado.
# Arquivo 100% ASCII de proposito (PowerShell 5.1 + UTF-8 sem BOM quebram acentos).
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class W32F {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);
    public struct RECT { public int Left, Top, Right, Bottom; }
    public struct POINT { public int X, Y; }
}
'@
$failures = @()

function Foreground {
    foreach ($p in (Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 })) {
        [W32F]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
    }
}
# movimento em passos via mouse_event ABSOLUTE (o WinUI 3 consome WM_POINTER;
# SetCursorPos nao gera evento de entrada)
function MoverPara([int]$x, [int]$y) {
    $ponto = New-Object W32F+POINT
    [W32F]::GetCursorPos([ref]$ponto) | Out-Null
    $telaW = [W32F]::GetSystemMetrics(0)
    $telaH = [W32F]::GetSystemMetrics(1)
    for ($s = 1; $s -le 10; $s++) {
        $nx = [int]($ponto.X + ($x - $ponto.X) * $s / 10)
        $ny = [int]($ponto.Y + ($y - $ponto.Y) * $s / 10)
        $ax = [int][Math]::Round($nx * 65535.0 / ($telaW - 1))
        $ay = [int][Math]::Round($ny * 65535.0 / ($telaH - 1))
        [W32F]::mouse_event(0x0001 -bor 0x8000, $ax, $ay, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 30
    }
    $ax = [int][Math]::Round($x * 65535.0 / ($telaW - 1))
    $ay = [int][Math]::Round($y * 65535.0 / ($telaH - 1))
    [W32F]::mouse_event(0x0001 -bor 0x8000, $ax, $ay, 0, [UIntPtr]::Zero)
}
function Clicar([int]$x, [int]$y) {
    MoverPara $x $y
    Start-Sleep -Milliseconds 150
    [W32F]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [W32F]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 600
}
function Digitar([string]$texto) {
    foreach ($ch in $texto.ToCharArray()) {
        $vk = [byte][char]([string]$ch).ToUpper()
        [W32F]::keybd_event($vk, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 40
        [W32F]::keybd_event($vk, 0, 2, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 60
    }
    Start-Sleep -Milliseconds 300
}
function Chord([byte]$vk) {
    [W32F]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [W32F]::keybd_event($vk, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [W32F]::keybd_event($vk, 0, 2, [UIntPtr]::Zero)
    [W32F]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
}
# abas visiveis via UIA: rect e estado de selecao
function ColetarAbas {
    $p = Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if (-not $p) { return @() }
    $r = [Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $condTab = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::TabItem)
    $tabs = @($r.FindAll([Windows.Automation.TreeScope]::Descendants, $condTab))
    $lista = @()
    foreach ($t in $tabs) {
        $tr = $t.Current.BoundingRectangle
        if ($tr.Width -le 0) { continue }
        $sel = $false
        try { $sel = $t.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected } catch { }
        $lista += [pscustomobject]@{ Rect = $tr; Selected = $sel; Name = $t.Current.Name }
    }
    return @($lista | Sort-Object { $_.Rect.X })
}
# texto do editor visivel (TextBox expoe ValuePattern)
function LerEditor {
    $p = Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if (-not $p) { return $null }
    $r = [Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $condEdit = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Edit)
    $ed = $r.FindFirst([Windows.Automation.TreeScope]::Descendants, $condEdit)
    if (-not $ed) { return $null }
    try { return $ed.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value } catch { return $null }
}
function CentroAba($tab) {
    # 45% da largura: longe do "x" (extremo direito)
    return @([int]($tab.Rect.X + $tab.Rect.Width * 0.45), [int]($tab.Rect.Y + $tab.Rect.Height / 2))
}
# clica no cabecalho e confirma pelo UIA (SelectionItemPattern) que a aba ficou
# selecionada; repete ate 3 vezes (clique pode ser engolido por tooltip/animacao)
function SelecionarAba([int]$indice) {
    for ($tentativa = 0; $tentativa -lt 3; $tentativa++) {
        $abas = ColetarAbas
        if ($abas.Count -le $indice) { return $null }
        if ($abas[$indice].Selected) { return $abas }
        $c = CentroAba $abas[$indice]
        Clicar $c[0] $c[1]
        Start-Sleep -Milliseconds 500
    }
    $abas = ColetarAbas
    if ($abas.Count -gt $indice -and $abas[$indice].Selected) { return $abas }
    return $null
}

# ---- limpar, abrir, garantir 2 abas ----
Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Stop-Process -Force
Wait-Process -Name SlinkyNotes -Timeout 10 -ErrorAction SilentlyContinue
$rec = Join-Path $env:LOCALAPPDATA 'Packages\46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj\LocalState\Recovery'
Remove-Item (Join-Path $rec '*') -Force -Recurse -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:LOCALAPPDATA 'Packages\46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj\LocalState\session-*.json') -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
Start-Process 'shell:AppsFolder\46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj!App'
Start-Sleep -Seconds 8
[W32F]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 100
[W32F]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 600
Foreground
Start-Sleep -Milliseconds 400
for ($i = 0; $i -lt 3 -and (ColetarAbas).Count -lt 2; $i++) {
    Chord 0x54   # Ctrl+T
    Start-Sleep -Seconds 1
}
$abas = ColetarAbas
if ($abas.Count -lt 2) {
    Write-Host 'FALHA: nao consegui garantir 2 abas via UIA'
    Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Stop-Process -Force
    exit 1
}

# ---- 1) clicar na aba 2 e digitar SEM clicar na area de escrita ----
if (-not (SelecionarAba 1)) { $failures += 'aba 2: nao consegui selecionar a aba 2 via clique no cabecalho' }
Digitar 'abc'
$texto2 = LerEditor
Write-Host ('aba 2: texto do editor=[' + $texto2 + ']')
if ($texto2 -notmatch 'abc$') {
    $failures += 'aba 2: digitar apos clicar no cabecalho nao caiu no editor (foco nao foi para a area de escrita)'
}

# ---- 2) trocar para a aba 1, digitar, conferir isolamento ----
if (-not (SelecionarAba 0)) { $failures += 'aba 1: nao consegui selecionar a aba 1 via clique no cabecalho' }
Digitar 'xyz'
$texto1 = LerEditor
Write-Host ('aba 1: texto do editor=[' + $texto1 + ']')
if ($texto1 -notmatch 'xyz$') {
    $failures += 'aba 1: digitar apos trocar de aba nao caiu no editor'
}
if ($texto1 -match 'abc') {
    $failures += 'aba 1: conteudo da aba 2 vazou para a aba 1'
}

# ---- 3) voltar para a aba 2: o texto anterior continua la ----
if (-not (SelecionarAba 1)) { $failures += 'aba 2 (revisita): nao consegui selecionar a aba 2' }
Start-Sleep -Milliseconds 400
$texto2b = LerEditor
Write-Host ('aba 2 (revisita): texto do editor=[' + $texto2b + ']')
if ($texto2b -notmatch 'abc') {
    $failures += 'aba 2: texto abc sumiu ao voltar para a aba'
}

Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Stop-Process -Force
'---'
if ($failures.Count -gt 0) { 'FALHAS:'; $failures | ForEach-Object { ' - ' + $_ }; exit 1 }
'TROCA DE ABA FOCOU O EDITOR: PASS'
