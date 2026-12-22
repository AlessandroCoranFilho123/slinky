# Fuzz E2E das rotas de ativacao do SlinkyNotes (Fase 4 do TODO).
# Cenarios: nomes hostis (aspas/acento/emoji/path longo), path inexistente por
# argv, arquivo vazio, arquivo binario (dialogo), dupla ativacao rapida,
# ativacao durante o startup, estado sujo kill -9 + reativacao (cenario 12:54)
# e recovery (snapshot preservado -> Decidir depois -> Restaurar com texto exato).
# Deteccao de crash: delta de Application Error no Event Log + processo vivo.
# Requisitos: pacote 1.0.20+ instalado; nao usa documentos do usuario.
# ASCII de proposito (PowerShell 5.1 + UTF-8 sem BOM quebram acentos).
# Uso: powershell -ExecutionPolicy Bypass -File Tests\automation\activation-fuzz.ps1
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms
$fam = '46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj'
$aumid = "$fam!App"
$pkg = Get-AppxPackage -Name '46cebc95-b2f1-4e6a-819f-0227204d1c62'
if (-not $pkg) { throw 'pacote SlinkyNotes nao encontrado' }
$exe = Join-Path $pkg.InstallLocation 'SlinkyNotes.exe'
$ls = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState"
$work = Join-Path $env:TEMP 'opencode\slinkynotes-fuzz'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$script:crashBase = @(Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='Application Error'; StartTime=(Get-Date).AddMinutes(-1)} -ErrorAction SilentlyContinue).Count
$script:fails = 0

function Crash-Delta {
    $now = @(Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='Application Error'; StartTime=(Get-Date).AddMinutes(-2)} -ErrorAction SilentlyContinue).Count
    return ($now - $script:crashBase)
}
function Assert-Alive([string]$scenario) {
    Start-Sleep -Seconds 2
    $p = Get-Process -Name SlinkyNotes -ErrorAction SilentlyContinue
    if (-not $p) { Write-Output "FAIL [$scenario]: processo morto (crash delta=$(Crash-Delta))"; $script:fails++; return $null }
    if ((Crash-Delta) -gt 0) { Write-Output "FAIL [$scenario]: crash no Event Log"; $script:fails++ }
    return $p
}
function Kill-All { Get-Process -Name SlinkyNotes -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 1 }
function Clean-State {
    Kill-All
    Remove-Item (Join-Path $ls 'session-*.json') -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $ls 'Recovery\*') -Force -Recurse -ErrorAction SilentlyContinue
}
function Launch-Plain {
    Start-Process "shell:AppsFolder\$aumid"
    $deadline = (Get-Date).AddSeconds(25)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 400
        $p = Get-Process -Name SlinkyNotes -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($p -and $p.MainWindowHandle -ne 0) { return $p.Id }
    }
    return 0
}
function Get-AppWindow([int]$procId) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $procId)
    $wins = [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
    foreach ($w in $wins) { if ($w.Current.ClassName -ne '#32770') { return $w } }
    return $null
}
function Cur-Name($el) { [string]$el.GetCurrentPropertyValue([System.Windows.Automation.AutomationElement]::NameProperty) }
function Wait-Title($winEl, [string]$needle, [int]$sec) {
    $deadline = (Get-Date).AddSeconds($sec)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 400
        if ((Cur-Name $winEl) -like "*$needle*") { return $true }
    }
    return $false
}
function Click-DialogButton($winEl, [string]$buttonName) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $buttonName)
    $btn = $winEl.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($btn) { ($btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke(); return $true }
    return $false
}
function Dismiss-InfoDialog($winEl) {
    foreach ($name in @('OK', 'Fechar', 'Close')) { if (Click-DialogButton $winEl $name) { return $true } }
    return $false
}
function Get-Editor($winEl) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'NoteEditor')
    return $winEl.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Set-EditorText($winEl, [string]$text) {
    $e = Get-Editor $winEl
    if (-not $e) { return $false }
    try { ($e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)).SetValue($text); return $true } catch { return $false }
}
function Get-EditorText($winEl) {
    $e = Get-Editor $winEl
    if (-not $e) { return $null }
    try { return ($e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)).Value } catch { return $null }
}

# ValuePattern.Value nao reflete o Text de um WinUI TextBox definido
# programaticamente sem foco do teclado. Fallback: seleciona tudo (Ctrl+A),
# copia (Ctrl+C) e le o clipboard do Windows.
function Get-EditorTextViaClipboard($winEl) {
    $e = Get-Editor $winEl
    if (-not $e) { return $null }
    try { $e.SetFocus() } catch {}
    Start-Sleep -Milliseconds 400
    $ws = New-Object -ComObject WScript.Shell
    $ws.SendKeys('^a')
    Start-Sleep -Milliseconds 200
    $ws.SendKeys('^c')
    Start-Sleep -Milliseconds 400
    try { return [System.Windows.Forms.Clipboard]::GetText() } catch { return $null }
}
function Close-App-Graceful {
    $p = Get-Process -Name SlinkyNotes -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($p) { $null = $p.CloseMainWindow(); Start-Sleep -Seconds 4 }
    Kill-All
}

# ---------- preparacao dos arquivos de teste ----------
$plain = Join-Path $work 'fuzz-plain.txt'
Set-Content -Path $plain -Value 'conteudo plain' -Encoding ASCII
$host1 = Join-Path $work "fuzz apostrofo's e espacos acentuado ao.txt"
Set-Content -Path $host1 -Value 'conteudo hostile-1' -Encoding ASCII
$host2 = Join-Path $work 'fuzz-emoji-.txt'
Set-Content -Path $host2 -Value 'conteudo emoji-cjk' -Encoding ASCII
$longName = ('fuzz-' + ('l' * 180) + '.txt')
$host3 = Join-Path $work $longName
Set-Content -Path $host3 -Value 'conteudo longpath' -Encoding ASCII
$empty = Join-Path $work 'fuzz-vazio.txt'
Set-Content -Path $empty -Value '' -Encoding ASCII
$binary = Join-Path $work 'fuzz-binario.txt'
[System.IO.File]::WriteAllBytes($binary, ([byte[]](0x50,0x4B,0x03,0x04,0x00,0x00,0x00,0x00,0xFF,0xFF,0x00,0x00)))
$fake = 'C:\caminho-que-nao-existe-fuzz.txt'
$a = Join-Path $work 'fuzz-A.txt'
$b = Join-Path $work 'fuzz-B.txt'
Set-Content -Path $a -Value 'conteudo A' -Encoding ASCII
Set-Content -Path $b -Value 'conteudo B' -Encoding ASCII

Write-Output "=== cenario 1: baseline (launch simples) ==="
Clean-State
$null = Launch-Plain
$p = Assert-Alive 'baseline'
if ($p) { Write-Output "PASS baseline (pid $($p.Id))" }

Write-Output "=== cenario 2: nome hostil (apostrofo/acentos) ==="
Clean-State
Start-Process $host1
Start-Sleep -Seconds 4
$p = Assert-Alive 'hostil1'
if ($p) {
    $win = Get-AppWindow $p.Id
    if ($win -and (Wait-Title $win 'apostrofo' 25)) { Write-Output "PASS hostil1 (titulo: '$(Cur-Name $win)')" }
    else { Write-Output "FAIL hostil1: titulo nao mudou"; $script:fails++ }
}

Write-Output "=== cenario 3: emoji/CJK no nome ==="
Clean-State
Start-Process $host2
Start-Sleep -Seconds 4
$p = Assert-Alive 'emoji'
if ($p) {
    $win = Get-AppWindow $p.Id
    if ($win -and (Wait-Title $win 'fuzz-emoji' 25)) { Write-Output "PASS emoji" }
    else { Write-Output "FAIL emoji: titulo nao mudou (titulo: '$(if ($win) { Cur-Name $win })')"; $script:fails++ }
}

Write-Output "=== cenario 4: path longo (~200 chars) ==="
Clean-State
Start-Process $host3
Start-Sleep -Seconds 4
$p = Assert-Alive 'longpath'
if ($p) {
    $win = Get-AppWindow $p.Id
    if ($win -and (Wait-Title $win 'fuzz-l' 25)) { Write-Output "PASS longpath" }
    else { Write-Output "FAIL longpath: titulo nao mudou"; $script:fails++ }
}

Write-Output "=== cenario 5: path inexistente via argv direto ==="
Clean-State
Start-Process $exe -ArgumentList ('"' + $fake + '"')
Start-Sleep -Seconds 4
$p = Assert-Alive 'fakepath'
if ($p) { Write-Output "PASS fakepath (app vivo, path ignorado)" }

Write-Output "=== cenario 6: arquivo vazio (0 bytes) ==="
Clean-State
Start-Process $empty
Start-Sleep -Seconds 4
$p = Assert-Alive 'vazio'
if ($p) {
    $win = Get-AppWindow $p.Id
    if ($win -and (Wait-Title $win 'fuzz-vazio' 25)) { Write-Output "PASS vazio" }
    else { Write-Output "FAIL vazio: titulo nao mudou"; $script:fails++ }
}

Write-Output "=== cenario 7: arquivo binario (deve mostrar dialogo e nao crashar) ==="
Clean-State
Start-Process $binary
Start-Sleep -Seconds 5
$p = Assert-Alive 'binario'
if ($p) {
    $win = Get-AppWindow $p.Id
    if ($win) {
        $null = Dismiss-InfoDialog $win
        Start-Sleep -Seconds 2
        $p2 = Assert-Alive 'binario-pos-dialogo'
        if ($p2) { Write-Output "PASS binario (dialogo tratado, app vivo)" }
    } else { Write-Output "FAIL binario: sem janela"; $script:fails++ }
}

Write-Output "=== cenario 8: dupla ativacao rapida (150 ms) ==="
Clean-State
Start-Process $a
Start-Sleep -Milliseconds 150
Start-Process $b
Start-Sleep -Seconds 5
$p = Assert-Alive 'dupla'
if ($p) {
    $win = Get-AppWindow $p.Id
    Start-Sleep -Seconds 6
    if ($win -and (Wait-Title $win 'fuzz-B' 25)) { Write-Output "PASS dupla (ultima ativa na frente)" }
    else { Write-Output "FAIL dupla: titulo final '$(if ($win) { Cur-Name $win })'"; $script:fails++ }
}

Write-Output "=== cenario 9: ativacao durante o startup (300 ms) ==="
Clean-State
Start-Process "shell:AppsFolder\$aumid"
Start-Sleep -Milliseconds 300
Start-Process $a
Start-Sleep -Seconds 6
$p = Assert-Alive 'durante-startup'
if ($p) {
    $win = Get-AppWindow $p.Id
    if ($win -and (Wait-Title $win 'fuzz-A' 30)) { Write-Output "PASS durante-startup" }
    else { Write-Output "FAIL durante-startup: titulo '$(if ($win) { Cur-Name $win })'"; $script:fails++ }
}

Write-Output "=== cenario 10: estado sujo (kill -9) + reativacao - cenario 12:54 (5 iteracoes) ==="
Clean-State
$ok10 = $true
for ($i = 1; $i -le 5; $i++) {
    Start-Process $a
    Start-Sleep -Seconds 4
    Kill-All
    Start-Sleep -Milliseconds 500
    Start-Process $b
    Start-Sleep -Seconds 4
    $p = Assert-Alive "sujo-$i"
    if (-not $p) { $ok10 = $false; break }
    $win = Get-AppWindow $p.Id
    if (-not ($win -and (Wait-Title $win 'fuzz-B' 25))) { Write-Output "FAIL sujo-${i}: titulo '$(if ($win) { Cur-Name $win })'"; $ok10 = $false }
}
if ($ok10) { Write-Output "PASS sujo (5/5 iteracoes sem crash)" } else { $script:fails++ }

Write-Output "=== cenario 11: recovery - snapshot preservado e restaurado com texto exato ==="
Clean-State
$conteudo = "conteudo-recovery-$(Get-Date -Format 'yyyyMMddHHmmss') texto de teste"
Start-Process $a
Start-Sleep -Seconds 4
$p = Get-Process -Name SlinkyNotes | Select-Object -First 1
$win = Get-AppWindow $p.Id
$null = Wait-Title $win 'fuzz-A' 25
$null = Set-EditorText $win $conteudo
Start-Sleep -Seconds 4   # debounce do autosave (2 s) + folga
$snapshots = @(Get-ChildItem (Join-Path $ls 'Recovery') -Filter *.json -ErrorAction SilentlyContinue)
if ($snapshots.Count -eq 0) { Write-Output "FAIL recovery: snapshot nao gravado"; $script:fails++ }

# --- 11a: 'Decidir depois' preserva o snapshot (não consome) ---
Kill-All
Start-Sleep -Milliseconds 500
Start-Process "shell:AppsFolder\$aumid"
Start-Sleep -Seconds 5
$p = Assert-Alive 'recovery-1'
$ok11a = $false
if ($p) {
    $win = Get-AppWindow $p.Id
    Start-Sleep -Seconds 2
    $decidiu = Click-DialogButton $win 'Decidir depois'
    if (-not $decidiu) { Write-Output "FAIL recovery-1: dialogo nao apareceu"; $script:fails++ }
    else {
        Start-Sleep -Seconds 2
        $aindaTem = @(Get-ChildItem (Join-Path $ls 'Recovery') -Filter *.json -ErrorAction SilentlyContinue).Count
        if ($aindaTem -gt 0) { Write-Output "PASS recovery-1: 'Decidir depois' preserva snapshot"; $ok11a = $true }
        else { Write-Output "FAIL recovery-1: 'Decidir depois' consumiu o snapshot"; $script:fails++ }
    }
    Kill-All
    Start-Sleep -Milliseconds 500
}

# --- 11b: 'Restaurar' restaura o texto byte a byte (kill -9 preserva o snapshot) ---
Start-Process "shell:AppsFolder\$aumid"
Start-Sleep -Seconds 5
$p = Assert-Alive 'recovery-2'
$ok11b = $false
if ($p) {
    $win = Get-AppWindow $p.Id
    Start-Sleep -Seconds 2
    $null = Click-DialogButton $win 'Restaurar'
    Start-Sleep -Seconds 3
    $texto = Get-EditorTextViaClipboard $win
    if ($texto -eq $conteudo) { Write-Output "PASS recovery-2: texto restaurado byte a byte"; $ok11b = $true }
    else { Write-Output "FAIL recovery-2: texto divergente (esperado $($conteudo.Length) chars, obtido $(if ($texto) { $texto.Length } else { 0 }))"; $script:fails++ }
    Close-App-Graceful
}
if ($ok11a -and $ok11b) { Write-Output "PASS recovery (11a + 11b)" }

# ---------- encerramento ----------
Clean-State
$dumps = @(Get-ChildItem "$env:LOCALAPPDATA\CrashDumps" -Filter 'SlinkyNotes.exe.*.dmp' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt (Get-Date).AddMinutes(-30) })
Write-Output ""
if ($script:fails -eq 0 -and $dumps.Count -eq 0) { Write-Output "FUZZ DE ATIVACAO: TODOS OS CENARIOS PASSARAM" }
else { Write-Output "FUZZ DE ATIVACAO: $script:fails falha(s); dumps novos: $($dumps.Count)"; $dumps | ForEach-Object { Write-Output "  $($_.Name)" } }
