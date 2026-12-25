# Regressao de Aero Snap/maximizar pela barra de titulo (WinAppSDK 1.8.5+, issue #10374).
# Com TitleBar customizada e IconSource, o win32 maximiza/snapa a janela mas o
# conteudo XAML pode ficar no tamanho anterior (faixa preta ao redor, texto cortado).
# Este script arrasta a janela com mouse_event REAL (WM_POINTER; SetCursorPos nao
# gera arrasto) pela barra de titulo:
#   1) ate o TOPO da tela -> deve maximizar (IsZoomed) e o conteudo UIA deve
#      preencher a largura/altura da janela (nao basta o frame mudar);
#   2) ate a BORDA ESQUERDA -> deve ocupar meia tela e o conteudo acompanhar;
#   3) da janela snapada, ate a BORDA DIREITA -> deve ocupar a outra metade e o
#      conteudo acompanhar.
# Mede a geometria pelo UIA (TabView/conteudo) e o frame por GetWindowRect/IsZoomed.
# Requisitos: pacote de desenvolvimento instalado. Nao usa documentos do usuario.
# Arquivo 100% ASCII de proposito (PowerShell 5.1 + UTF-8 sem BOM quebram acentos).
param([string]$PhotosDir)
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -AssemblyName System.Drawing

Add-Type @'
using System;
using System.Runtime.InteropServices;
public class W32S {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int nIndex);
    public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$dirScript = $PSScriptRoot
if (-not $PhotosDir) { $PhotosDir = Join-Path $dirScript ('..\..\docs\smoke-fotos\' + (Get-Date -Format 'yyyy-MM-dd')) }
New-Item -ItemType Directory -Path $PhotosDir -Force | Out-Null
$failures = @()

function Falha([string]$msg) {
    $script:failures += $msg
    Write-Host ('FAIL: ' + $msg)
}

function Get-AppWindow([int]$TimeoutSegundos = 25) {
    for ($i = 0; $i -lt ($TimeoutSegundos * 4); $i++) {
        $p = Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
        if ($p) { return $p }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

function Get-RectInt([IntPtr]$h) {
    $r = New-Object W32S+RECT
    [W32S]::GetWindowRect($h, [ref]$r) | Out-Null
    return $r
}

function MoveAbs([int]$x, [int]$y) {
    $sw = [W32S]::GetSystemMetrics(0)
    $sh = [W32S]::GetSystemMetrics(1)
    $ax = [int][Math]::Round($x * 65535.0 / ($sw - 1))
    $ay = [int][Math]::Round($y * 65535.0 / ($sh - 1))
    [W32S]::mouse_event(0x0001 -bor 0x8000, $ax, $ay, 0, [UIntPtr]::Zero)
}

function DragPath([int]$x0, [int]$y0, [int]$x1, [int]$y1) {
    MoveAbs $x0 $y0
    Start-Sleep -Milliseconds 180
    [W32S]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 180
    for ($s = 1; $s -le 25; $s++) {
        $nx = [int]($x0 + ($x1 - $x0) * $s / 25)
        $ny = [int]($y0 + ($y1 - $y0) * $s / 25)
        MoveAbs $nx $ny
        Start-Sleep -Milliseconds 35
    }
    Start-Sleep -Milliseconds 450
    [W32S]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 900
}

function ActivateWindow([IntPtr]$h) {
    [W32S]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [W32S]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [W32S]::ShowWindow($h, 9) | Out-Null
    [W32S]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 300
}

function Send-WinDown {
    [W32S]::keybd_event(0x5B, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [W32S]::keybd_event(0x28, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 80
    [W32S]::keybd_event(0x28, 0, 2, [UIntPtr]::Zero)
    [W32S]::keybd_event(0x5B, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 900
}

# Conteudo: TabView (ControlType.Tab) ou, como fallback, maior Document/Edit.
function Get-ContentSize([IntPtr]$h) {
    $root = [Windows.Automation.AutomationElement]::FromHandle($h)
    $condTab = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Tab)
    $tabs = @($root.FindAll([Windows.Automation.TreeScope]::Descendants, $condTab))
    $best = $null
    foreach ($t in $tabs) {
        $b = $t.Current.BoundingRectangle
        if ($b.Width -gt 100 -and $b.Height -gt 100) {
            if (-not $best -or ($b.Width * $b.Height) -gt ($best.Width * $best.Height)) { $best = $b }
        }
    }
    if (-not $best) {
        foreach ($ct in @([Windows.Automation.ControlType]::Document, [Windows.Automation.ControlType]::Edit)) {
            $cond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, $ct)
            foreach ($e in @($root.FindAll([Windows.Automation.TreeScope]::Descendants, $cond))) {
                $b = $e.Current.BoundingRectangle
                if ($b.Width -gt 100 -and $b.Height -gt 100) {
                    if (-not $best -or ($b.Width * $b.Height) -gt ($best.Width * $best.Height)) { $best = $b }
                }
            }
        }
    }
    if (-not $best) { return $null }
    return [pscustomobject]@{
        X = [int]$best.X; Y = [int]$best.Y
        W = [int]$best.Width; H = [int]$best.Height
    }
}

function SaveShot([string]$name, [IntPtr]$h) {
    $r = Get-RectInt $h
    $sw = [W32S]::GetSystemMetrics(0)
    $sh = [W32S]::GetSystemMetrics(1)
    $x0 = [Math]::Max(0, $r.Left)
    $y0 = [Math]::Max(0, $r.Top)
    $x1 = [Math]::Min($sw, $r.Right)
    $y1 = [Math]::Min($sh, $r.Bottom)
    $w = $x1 - $x0
    $ht = $y1 - $y0
    if ($w -le 0 -or $ht -le 0) { return }
    $bmp = New-Object System.Drawing.Bitmap($w, $ht)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try { $g.CopyFromScreen($x0, $y0, 0, 0, $bmp.Size) } catch { }
    $g.Dispose()
    $bmp.Save((Join-Path $PhotosDir $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

function Medir([string]$tag) {
    $p = Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if (-not $p) { return $null }
    $h = $p.MainWindowHandle
    $r = Get-RectInt $h
    $c = Get-ContentSize $h
    return [pscustomobject]@{
        Hwnd = $h
        Rect = $r
        W = $r.Right - $r.Left
        H = $r.Bottom - $r.Top
        Zoomed = [W32S]::IsZoomed($h)
        Content = $c
    }
}

function VerificarConteudoPreenche([string]$tag, $m) {
    if (-not $m -or -not $m.Content) {
        Falha ($tag + ': geometria UIA do conteudo indisponivel')
        return
    }
    $cw = $m.Content.W
    $ch = $m.Content.H
    Write-Host ('  ' + $tag + ': janela=' + $m.W + 'x' + $m.H + ' conteudo=' + $cw + 'x' + $ch + ' zoomed=' + $m.Zoomed)
    if ($cw -lt ($m.W - 40)) {
        Falha ($tag + ': conteudo nao acompanhou a largura da janela (conteudo=' + $cw + ' janela=' + $m.W + ')')
    }
    if ($cw -gt ($m.W + 2)) {
        Falha ($tag + ': conteudo transbordou a largura da janela (conteudo=' + $cw + ' janela=' + $m.W + ')')
    }
    if ($ch -lt ($m.H - 140)) {
        Falha ($tag + ': conteudo nao acompanhou a altura da janela (conteudo=' + $ch + ' janela=' + $m.H + ')')
    }
    if ($ch -gt ($m.H + 2)) {
        Falha ($tag + ': conteudo transbordou a altura da janela (conteudo=' + $ch + ' janela=' + $m.H + ')')
    }
}

# ---- limpar estado derivado, abrir e medir estado normal ----
function Start-CleanApp {
    Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Stop-Process -Force
    Wait-Process -Name SlinkyNotes -Timeout 10 -ErrorAction SilentlyContinue
    $localState = Join-Path $env:LOCALAPPDATA 'Packages\46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj\LocalState'
    Remove-Item (Join-Path $localState 'Recovery\*') -Force -Recurse -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $localState 'session-*.json') -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Start-Process 'shell:AppsFolder\46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj!App'
    $p = Get-AppWindow 25
    if (-not $p) { return [IntPtr]::Zero }
    Start-Sleep -Seconds 4
    # Esc fecha eventual dialogo de recovery restaurado de uma corrida com o exit anterior.
    [W32S]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 100
    [W32S]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 500
    $proc = Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
    if (-not $proc) { return [IntPtr]::Zero }
    $hh = $proc.MainWindowHandle
    if ([W32S]::IsZoomed($hh) -or [W32S]::IsIconic($hh)) {
        [W32S]::ShowWindow($hh, 9) | Out-Null
        Start-Sleep -Milliseconds 700
    }
    ActivateWindow $hh
    return $hh
}

$h = Start-CleanApp
if ($h -eq [IntPtr]::Zero) {
    Write-Host 'FALHA: aplicativo nao abriu janela'
    exit 1
}

$sw = [W32S]::GetSystemMetrics(0)
$sh = [W32S]::GetSystemMetrics(1)
$normal = Medir 'normal'
if (-not $normal -or -not $normal.Content) {
    Write-Host 'FALHA: nao foi possivel medir a janela normal via UIA'
    Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Stop-Process -Force
    exit 1
}
Write-Host ('normal: janela=' + $normal.W + 'x' + $normal.H + ' conteudo=' + $normal.Content.W + 'x' + $normal.Content.H + ' tela=' + $sw + 'x' + $sh)
if ($normal.Zoomed) { Falha 'normal: janela comecou maximizada apos restore' }
if ($normal.Content.W -lt ($normal.W - 40)) { Falha 'normal: conteudo menor que a janela (largura)' }

# ---- 1) arrastar para o TOPO: maximizar ----
$yBar = [int]($normal.Rect.Top + 18)
$startX = [int]($normal.Rect.Right - 420)
DragPath $startX $yBar $startX 0
Start-Sleep -Milliseconds 600
$max = Medir 'maximizado'
Write-Host '== arrasto para o topo (maximizar) =='
if (-not $max -or -not $max.Zoomed) { Falha 'maximizar: janela nao ficou maximizada (IsZoomed=false)' }
if ($max) {
    if ($max.W -lt ($sw - 16)) { Falha ('maximizar: largura da janela menor que a tela: ' + $max.W + ' vs ' + $sw) }
    VerificarConteudoPreenche 'maximizar' $max
    if ($max.Content -and $max.Content.W -le ($normal.Content.W + 50)) {
        Falha ('maximizar: conteudo nao cresceu (antes=' + $normal.Content.W + ' depois=' + $max.Content.W + ')')
    }
    SaveShot 'window-snap-maximized.png' $max.Hwnd
}

# ---- restaurar (Win+Down) para testar snap lateral ----
Send-WinDown
$restored = Medir 'restaurado'
if (-not $restored -or $restored.Zoomed) {
    # plano B: SW_RESTORE
    [W32S]::ShowWindow($h, 9) | Out-Null
    Start-Sleep -Milliseconds 800
    $restored = Medir 'restaurado'
}
if (-not $restored -or $restored.Zoomed) {
    Falha 'restaurado: janela nao saiu do estado maximizado'
} else {
    Write-Host ('restaurado: janela=' + $restored.W + 'x' + $restored.H + ' conteudo=' + $restored.Content.W + 'x' + $restored.Content.H)
}

# ---- 2) arrastar para a BORDA ESQUERDA: snap meia tela ----
ActivateWindow $h
$r2 = Get-RectInt $h
$leftX = [int](($r2.Left + $r2.Right) / 2)
$leftY = [int]($r2.Top + 18)
DragPath $leftX $leftY 0 $leftY
Start-Sleep -Milliseconds 600
$left = Medir 'snap-esquerda'
Write-Host '== arrasto para a borda esquerda =='
if (-not $left) {
    Falha 'snap-esquerda: janela sumiu'
} else {
    $meia = $sw / 2.0
    if ($left.Zoomed) { Falha 'snap-esquerda: janela ficou maximizada em vez de snapada' }
    if ($left.Rect.Left -gt 8) { Falha ('snap-esquerda: janela nao encostou na esquerda (Left=' + $left.Rect.Left + ')') }
    if ($left.W -lt ($meia - 40) -or $left.W -gt ($meia + 40)) {
        Falha ('snap-esquerda: largura fora da meia tela (W=' + $left.W + ' esperado~' + [int]$meia + ')')
    }
    VerificarConteudoPreenche 'snap-esquerda' $left
    if ($left.Content -and $left.Content.W -ge ($normal.Content.W - 20)) {
        Falha ('snap-esquerda: conteudo nao encolheu para a meia tela (normal=' + $normal.Content.W + ' snap=' + $left.Content.W + ')')
    }
    if ($left.Content -and $normal.Content -and $left.Content.H -le ($normal.Content.H + 50)) {
        Falha ('snap-esquerda: conteudo nao cresceu em altura (normal=' + $normal.Content.H + ' snap=' + $left.Content.H + ')')
    }
    SaveShot 'window-snap-left.png' $left.Hwnd
}

# ---- 3) arrastar para a BORDA DIREITA (a partir de janela normal nova) ----
$h = Start-CleanApp
if ($h -eq [IntPtr]::Zero) {
    Falha 'snap-direita: aplicativo nao abriu janela'
} else {
    $normalR = Medir 'normal-direita'
    if (-not $normalR -or -not $normalR.Content) {
        Falha 'snap-direita: sem geometria normal via UIA'
    } else {
        $r3 = $normalR.Rect
        $rightX = [int](($r3.Left + $r3.Right) / 2)
        $rightY = [int]($r3.Top + 18)
        DragPath $rightX $rightY ($sw - 1) $rightY
        Start-Sleep -Milliseconds 600
        $right = Medir 'snap-direita'
        Write-Host '== arrasto para a borda direita =='
        if (-not $right) {
            Falha 'snap-direita: janela sumiu'
        } else {
            $meia = $sw / 2.0
            if ($right.Zoomed) { Falha 'snap-direita: janela ficou maximizada em vez de snapada' }
            if ($right.Rect.Right -lt ($sw - 8)) { Falha ('snap-direita: janela nao encostou na direita (Right=' + $right.Rect.Right + ' tela=' + $sw + ')') }
            if ($right.W -lt ($meia - 40) -or $right.W -gt ($meia + 40)) {
                Falha ('snap-direita: largura fora da meia tela (W=' + $right.W + ' esperado~' + [int]$meia + ')')
            }
            VerificarConteudoPreenche 'snap-direita' $right
            if ($right.Content -and $right.Content.W -ge ($normalR.Content.W - 20)) {
                Falha ('snap-direita: conteudo nao encolheu para a meia tela (normal=' + $normalR.Content.W + ' snap=' + $right.Content.W + ')')
            }
            if ($right.Content -and $right.Content.H -le ($normalR.Content.H + 50)) {
                Falha ('snap-direita: conteudo nao cresceu em altura (normal=' + $normalR.Content.H + ' snap=' + $right.Content.H + ')')
            }
            SaveShot 'window-snap-right.png' $right.Hwnd
        }
    }
}

Get-Process SlinkyNotes -ErrorAction SilentlyContinue | Stop-Process -Force
if ($failures.Count -gt 0) {
    Write-Host 'FALHAS:'
    $failures | ForEach-Object { Write-Host (' - ' + $_) }
    exit 1
}
Write-Host 'WINDOW SNAP: TODAS PASS'
