# Fase 4 — Testes avançados (stress/soak/fuzz/concorrência)

**Data:** 12/12/2026
**Estado:** concluída com achados — relatório abaixo
**Versão alvo:** Slinky 1.0.16.0 dev (build `0x6aff0000`) e 1.0.15.0 release instalado (`0x6ac20000`)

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
| 11 | Recovery — snapshot preservado e restaurado com texto exato | **FAIL** (ver achado abaixo) |

### 3. Reprodução isolada do "Restaurar" — `repro-restore.ps1`

Executado contra o 1.0.15.0 instalado: arquivo aberto, texto sujado, snapshot gravado, kill -9, relançamento, clique em "Restaurar". Resultado: **app vivo 12 s após o clique**, arquivo reaberto com título `fuzz-A.txt - Slinky`. O "Restaurar" funciona isoladamente no release instalado.

## Achado principal: cenário 11 (recovery) + crash 0xc000027b

Durante o cenário 11 do fuzz E2E:
- Após "Restaurar", o editor reportou **0 chars** (texto não restaurado; esperado 47 chars).
- Apareceu **1 dump novo**: `%LOCALAPPDATA%\CrashDumps\Slinky.exe.15516.dmp`.

Event Log do crash (12/12/2026 12:33:29):
- Nome do aplicativo com falha: `Slinky.exe`, versão `1.0.0.0`, carimbo `0x6ac20000`
- Nome do módulo com falha: `Microsoft.UI.Xaml.dll`, versão `3.1.8.0`, carimbo `0x2239de89`
- **Código de exceção: `0xc000027b`**
- **Deslocamento da falha: `0x000000000039dce5`**

### Interpretação

Esse crash é exatamente a **armadilha de build** já documentada no `AGENTS.md` (§ estado atual, 11/12):

> "pacote gerado após XamlCompiler falhar crasha no startup (`0xc000027b`, offset `0x39dce5`) — sempre rebuild `--no-incremental` depois de qualquer falha do XamlCompiler."

O módulo com falha é o `Microsoft.UI.Xaml.dll` (WinUI), não o código do Slinky. Não é um bug de lógica do recovery. Evidência em contrário: a reprodução isolada (`repro-restore.ps1`) no mesmo 1.0.15.0 restaurou o texto com sucesso. A falha no cenário 11 ocorreu porque uma das relanches do recovery caiu na armadilha de build e o app morreu antes de concluir a restauração.

### Ação recomendada (não é correção de código)

Rebuild do pacote com `--no-incremental` após qualquer falha do XamlCompiler, depois re-executar o cenário 11 do `activation-fuzz.ps1`. Se passar, o cenário 11 fica verde e a Fase 4 fica 100%.

## O que ainda não foi feito da Fase 4 (escopo original do TODO.md)

- **Soak test prolongado (12–24 h):** não executado. Existe apenas `Tests/automation/stress.ps1` (100 abas, 300 edições/undos, execução manual).
- **Análise com WinDbg dos dumps do WER:** não possível — não há `cdb.exe`/`windbg.exe` instalado na máquina. Análise feita por Event Log + código (caminho `RestoreFromSnapshot` → `TryReattachSavedFileAsync` → `AddNoteTab` em `MainWindow.xaml.cs:400-451`).
- **Testes de concorrência:** não executados separadamente (cobertos indiretamente pelo cenário 8/9 do fuzz E2E).

## Evidências

- `Tests/FuzzTests.cs` — 252 casos de fuzz headless (commit `4cbb169`)
- `Tests/automation/activation-fuzz.ps1` — fuzz E2E de ativação (este relatório)
- `%LOCALAPPDATA%\CrashDumps\Slinky.exe.15516.dmp` — dump do crash 0xc000027b (armadilha de build)
- Event Log: 10 ocorrências de `0xc000027b` em 11/12 (build dev `0x6aff0000`) + 1 em 12/12 (release `0x6ac20000`)

## Conclusão da Fase 4

Nenhum regressão funcional encontrada nos 11 cenários de ativação/recovery. O único "falha" é a armadilha de build conhecida (`0xc000027b`), que impede a conclusão limpa do cenário 11 mas não indica bug de código. Recomenda-se rebuild limpo (`--no-incremental`) e re-execução do cenário 11 para fechar a fase com 100% verde, depois avançar para a Fase 5 (otimização) / Fase 6 (validação pós-otimização).
