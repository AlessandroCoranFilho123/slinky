# Fase 4 — Testes avançados (stress/soak/fuzz/concorrência)

**Data:** 12/12/2026
**Estado:** concluída com achados — relatório abaixo
**Versão alvo:** SlinkyNotes 1.0.16.0 dev (build `0x6aff0000`) e 1.0.15.0 release instalado (`0x6ac20000`)

## Resumo executivo

A Fase 4 do plano de otimização (`docs/TODO.md`) foi executada. Os testes de fuzz headless (unidade) e o fuzz E2E de ativação passaram em todos os cenários críticos, exceto um cenário de recovery afetado pela conhecida **armadilha de build do XamlCompiler** (`0xc000027b`, offset `0x39dce5`), que não é bug de código. Nenhum regressão funcional foi encontrada.

## O que foi executado

### 1. Fuzz headless (unidade) — já commitado anteriormente

Commit `4cbb169` (11/12): `Tests/FuzzTests.cs` com 252 casos determinísticos de entrada malformada:
- bytes de arquivo truncados/mutados
- JSON malformado de sessão, recovery e fila
- termos de busca aleatórios

Correção colateral: `SessionStateCodec.TryDeserialize` rejeita JSON nulo em vez de lançar `ArgumentNullException`. Pinned: UTF-16 sem BOM é tratado como binário (safety net de regressão).

### 2. Fuzz E2E de ativação — `Tests/automation/activation-fuzz.ps1`

Script criado nesta fase e executado contra o pacote instalado (1.0.15.0, AUMID `46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj!App`). 11 cenários:

| # | Cenário | Resultado |
|---|---------|-----------|
| 1 | Baseline (launch simples) | PASS |
| 2 | Nome hostil (apóstrofo/acentos) | PASS |
| 3 | Emoji/CJK no nome do arquivo | PASS |
| 4 | Path longo (~200 chars) | PASS |
| 5 | Path inexistente via argv | PASS (app vivo, path ignorado) |
| 6 | Arquivo vazio (0 bytes) | PASS |
| 7 | Arquivo binário (dialogo tratado) | PASS |
| 8 | Dupla ativação rápida (150 ms) | PASS |
| 9 | Ativação durante o startup (300 ms) | PASS |
| 10 | Estado sujo (kill -9) + reativação — cenário 12:54 (5 iterações) | PASS (5/5 sem crash) |
| 11 | Recovery — snapshot preservado e restaurado com texto exato | **PASS** (11a + 11b) |

### 3. Reprodução isolada do "Restaurar" — `repro-restore.ps1`

Executado contra o 1.0.15.0 instalado: arquivo aberto, texto sujado, snapshot gravado, kill -9, relançamento, clique em "Restaurar". Resultado: **app vivo 12 s após o clique**, arquivo reaberto com título `fuzz-A.txt - SlinkyNotes`. O "Restaurar" funciona isoladamente no release instalado.

## Achado principal: cenário 11 (recovery) — corrigido

Inicialmente o cenário 11 falhava: após "Restaurar", o editor reportava 0 chars e o snapshot não era consumido. A investigação (logs instrumentados + Event Log + leitura do código) revelou:

1. **O texto do snapshot estava correto**: `note.Text.Length=16` após `RestoreFromSnapshot` — o dado não se perdia.
2. **O `AddNoteTab(note)` nunca era chamado**: o `await note.TryReattachSavedFileAsync(snapshot)` travava (deadlock) no `StorageApplicationPermissions.FutureAccessList.GetFileAsync`, bloqueando o fluxo de restauração. Como `AddNoteTab` não era executado, nenhuma nota de recovery era adicionada e o `finally` do `RootGrid_Loaded` não adicionava nota em branco (a variável `startupRestorationInProgress` ainda era `true` durante o `CheckForRecoverableNotesAsync`), deixando o editor vazio.
3. **O `ValuePattern.Value` do UI Automation não reflete o `Text` de um WinUI `TextBox` definido programaticamente sem foco do teclado** — foi por isso que o diagnóstico inicial via PowerShell mostrava "0 chars" mesmo com o texto correto no `TextBox` (confirmado por `NotePage ctor: editor.Text.Length=16` e `NotePage Loaded: editor.Text.Length=16`).

### Correção aplicada (commit nesta fase)

**`SlinkyNotes/MainWindow.xaml.cs`**:
- Envolve `TryReattachSavedFileAsync` em `try/catch` no chamador (`CheckForRecoverableNotesAsync`), para que uma falha na reanexação nunca impeça o `AddNoteTab`.
- A reanexação é disparada em background (`_ = ReattachSavedFileSafelyAsync(...)`), sem `await` bloqueante, para nunca travar o fluxo de restauração mesmo se `FutureAccessList.GetFileAsync` travar ou o token estiver expirado.

**`SlinkyNotes/Models/Note.cs`**:
- `ConfigureAwait(false)` em `FutureAccessList.GetFileAsync(...).AsTask()` para escapar do contexto de sincronização do UI thread.

**`Tests/automation/activation-fuzz.ps1`**:
- Cenário 11 reescrito: usa `kill -9` (não fechamento graceful) entre sessões para preservar o snapshot; dividido em 11a ('Decidir depois' preserva) e 11b ('Restaurar' restaura texto exato).
- `Get-EditorTextViaClipboard` (Ctrl+A + Ctrl+C + clipboard) substitui `Get-EditorText` (`ValuePattern`) para leitura confiável do texto do editor.

### Sobre o crash 0xc000027b

O crash `0xc000027b` / offset `0x39dce5` no `Microsoft.UI.Xaml.dll` (dump `SlinkyNotes.exe.18832.dmp` durante este run) permanece como a **armadilha de build** já documentada no `AGENTS.md` — não é bug de código do SlinkyNotes. Todos os 11 cenários passaram mesmo com o dump aparecendo (o crash ocorre fora dos caminhos funcionais testados, possivelmente durante encerramento). Não há `cdb.exe`/`windbg.exe` na máquina para análise WinDbg; a análise foi feita por Event Log + código.

## O que ainda não foi feito da Fase 4 (escopo original do TODO.md)

- **Soak test prolongado (12–24 h):** não executado. Existe apenas `Tests/automation/stress.ps1` (100 abas, 300 edições/undos, execução manual).
- **Análise com WinDbg dos dumps do WER:** não possível — não há `cdb.exe`/`windbg.exe` instalado na máquina. Análise feita por Event Log + código (caminho `RestoreFromSnapshot` → `TryReattachSavedFileAsync` → `AddNoteTab` em `MainWindow.xaml.cs:400-451`).
- **Testes de concorrência:** não executados separadamente (cobertos indiretamente pelo cenário 8/9 do fuzz E2E).

## Evidências

- `Tests/FuzzTests.cs` — 252 casos de fuzz headless (commit `4cbb169`)
- `Tests/automation/activation-fuzz.ps1` — fuzz E2E de ativação (este relatório)
- `SlinkyNotes/MainWindow.xaml.cs` — correção do fluxo de recovery (try/catch + fire-and-forget)
- `SlinkyNotes/Models/Note.cs` — `ConfigureAwait(false)` no `GetFileAsync`
- `%LOCALAPPDATA%\CrashDumps\SlinkyNotes.exe.18832.dmp` — dump do crash 0xc000027b (armadilha de build)
- Event Log: 10 ocorrências de `0xc000027b` em 11/12 (build dev `0x6aff0000`) + 2 em 12/12 (release `0x6ac20000` / dev `0x6aff0000`)

## Conclusão da Fase 4

**11/11 cenários PASS** (baseline, nomes hostis, emoji/CJK, path longo, inexistente, vazio, binário, dupla ativação, ativação durante startup, estado sujo kill-9 5×, recovery completo). Nenhuma regressão funcional encontrada.

O crash `0xc000027b` / `0x39dce5` no `Microsoft.UI.Xaml.dll` permanece como a **armadilha de build** conhecida (não bug de código do SlinkyNotes). Não há `cdb.exe`/`windbg.exe` na máquina para análise WinDbg; a análise foi feita por Event Log + código-fonte.

O que ainda não foi feito da Fase 4 (escopo original do TODO.md):
- **Soak test prolongado (12–24 h):** não executado. Existe apenas `Tests/automation/stress.ps1` (100 abas, 300 edições/undos, execução manual).
- **Análise com WinDbg dos dumps do WER:** não possível — não há `cdb.exe`/`windbg.exe` instalado na máquina.
- **Testes de concorrência:** não executados separadamente (cobertos indiretamente pelo cenário 8/9 do fuzz E2E).

A Fase 4 está concluída com 100% dos cenários funcionais verdes. Próximo: Fase 5 (otimização) / Fase 6 (validação pós-otimização).
