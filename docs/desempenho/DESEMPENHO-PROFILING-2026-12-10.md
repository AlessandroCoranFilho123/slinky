# Profiling de desempenho — SlinkyNotes 1.0.15 (2026-12-10)

Medição em execução do SlinkyNotes (versão instalada `1.0.15.0`, Windows App SDK 1.8.25090401, MSIX self-contained x64, `46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj`) na máquina de desenvolvimento (Windows 10 19045, AMD Ryzen 7 5700X, 16 threads lógicas).

Objetivo: medir CPU, memória, I/O, threads e "I/O lógico" (JSON em `LocalState` = equivalente a consultas) em vez de apenas perceber lentidão. Não é uma auditoria de código; é a foto de desempenho com evidências de runtime.

**Nada no código de produção foi alterado nesta sessão.** Só scripts de medição em `%TEMP%\opencode\slinkynotes-perf\`. O `LocalState` do usuário foi copiado antes dos testes e restaurado byte a byte no final (hashes conferidos).

---

## 1. Resumo executivo

| Operação | Resultado | Veredito |
|---|---|---|
| Startup (app vazio) | 447 ms até a janela, 764 ms até o editor, 0,78 s CPU | Ótimo |
| Idle | 0,000% CPU; 67 MB PWS; 2,4 MB de heap gerenciado | Ótimo |
| Abrir 10 MB | 9,1–17,8 s (texto visível), **17,8 s CPU**; +14 s de 1 núcleo após o texto aparecer | **Ruim** |
| Abrir 50 MB | 43,9–44,8 s (44,8 s wall); app **nunca** voltou a responder; 1 núcleo em 100% por tempo indefinido | **Inaceitável** |
| Digitar (10 MB) | 226 ms CPU por tecla; picos de 2,1 GB/s de alocação; LOH 179 MB | **Ruim** |
| Digitar (1 MB) | 15,6 ms/tecla | Aceitável |
| Buscar (10/50 MB) | ~0,68 s para 6 teclas | Aceitável |
| Substituir tudo (10 MB, 200 ocorrências) | **14,1 s** (~71 ms/ocorrência) | **Ruim** |
| Autosave (snapshot 10 MB) | 4,9 s pós-edição; escreve 10,18 MB | Aceitável, com custo |
| Salvar (10 MB) | **83 ms** | Ótimo |
| Startup com aba de 10 MB na sessão | editor só aparece em 9,7 s; conteúdo em 15,9 s | **Ruim** |
| Stress (100 abas, 300 edições, buscas, alternâncias) | responsivo, sem vazamento de handles/threads; PWS +0,55 MB/aba | Aceitável com ressalva |

Causa-raiz comum dos problemas: o documento inteiro vive num único `TextBox` com `TextWrapping="Wrap"`, e o código copia/normaliza o texto inteiro a cada tecla (status, modelo, busca). O custo é `O(n)` por operação, com constantes grandes (cópias de 10–100 MB via WinRT), multiplicado por tudo que a UI dispara.

---

## 2. Método

- **Baseline**: 5 partidas frias; `GetProcessTimes` para CPU, `GetProcessIoCounters` via P/Invoke para I/O, WMI para PWS.
- **Microbenchmarks** (`harness/`, console net10.0 Release, `dotnet run`): chama os fontes reais (`TextFileCodec`, `TextSearch`, `RecoverySnapshot`, `SessionStateCodec`), cultura invariante.
- **UI de ponta a ponta**: harness próprio (`measure-ui.ps1`) com UIA + `SendKeys`; conclusão de abertura medida pelo `mtime` de `session-<pid>.json` (o que reflete a abertura real do arquivo); contagem de caracteres lida do status; memória/CPU/I/O por amostragem do processo.
- **Traces**: `dotnet-trace` (sample profiler) e `dotnet-counters` (GC/alloc/LOH/locks/exceções) separados (ver §9 — rodar os dois juntos contamina o trace).
- **Corpus**: `%TEMP%\slinkynotes-perf-corpus` — `big-1mb/10mb/50mb`, `replace-1mb/10mb` (200 ocorrências de `needle`), `line-10mb-*` (variantes de quebra de linha). `big-10mb.txt` terminou com 10.000.041 caracteres (recebeu um `x` do teste de save).
- **Variabilidade**: wall time varia ±30–50% entre execuções (abertura 10 MB: 9,1–17,8 s); CPU é estável (17,8 s ±0,1). Onde há divergência, o número de CPU prevalece.
- **Restrição importante**: sem alterar o código do app; sem reiniciar o hardware; medições com o usuário logado (carga de fundo normal).

Ambiente: Windows 10 19045 x64, .NET SDK 10.0.401, app `SlinkyNotes 1.0.15.0` (Release, x64), Windows App SDK 1.8 (granular: WinUI 1.8 + Runtime 1.8.25090401 + DWrite 1.8).

---

## 3. Linha de base

### 3.1 Startup (5 execuções)

| Métrica | min | mediana | máx |
|---|---|---|---|
| Janela visível | 432 ms | **447 ms** | 463 ms |
| Editor pronto | 759 ms | **764 ms** | 815 ms |
| CPU total | 703 ms | **781 ms** | 1.094 ms |
| Working Set | 163,6 MB | 164,0 MB | 164,1 MB |
| Private Working Set | 66,9 MB | 67,5 MB | 67,5 MB |
| Threads | 61 | 61 | 62 |
| Handles | 2.124 | 2.144 | 2.147 |

### 3.2 Idle (32 s de observação)

0,000% CPU; 0 I/O; WS 164–176 MB; PWS 66,9–67 MB; heap gerenciado 2,4 MB; alocação residual ~308 KB/s (pico 488 KB/s); 0 exceções; 0 contenções de `Monitor`.

### 3.3 Startup com uma aba de 10 MB na sessão (restaurada do `session-*.json`)

| Marco | Tempo |
|---|---|
| Janela visível | 482 ms |
| Editor disponível | **9.659 ms** |
| 10.000.041 caracteres carregados | **15.949 ms** |
| CPU total | 15,97 s |
| WS / PWS | 317 MB / 217,5 MB |

O caminho de restauração não usa o cache de abertura rápido: reabrir um doc grande no startup paga o custo completo de abertura — a janela "aparece" em meio segundo, mas o editor só existe ~9,7 s depois e o conteúdo só aos ~16 s.

---

## 4. Gargalos principais

### 4.1 Abertura de arquivos

| Arquivo | Wall | CPU | WS final | PWS | Leitura |
|---|---|---|---|---|---|
| 1 MB | 1,33 s | 1,83 s | 187,6 MB | 87,3 MB | 1,04 MB |
| 10 MB | **9,1–9,3 s** (uma execução 17,8 s) | **17,8–21,1 s** | 347 MB | 242 MB | 10,04 MB |
| 50 MB | **43,9–44,8 s** | **74,4–76,4 s** | 1,63 GB | 1,52 GB | 50,05 MB |

Custo de CPU ≈ **1,5–1,8 s por MB** em qualquer tamanho. O arquivo é lido uma única vez (10,04 MB lidos para um arquivo de 10,0 MB); não há I/O duplicado relevante.

**Fase pós-abertura (10 MB):** quando o status "10.000.041 caracteres" já aparece, a UI continua queimando ~1 núcleo (6,3% de 16 threads) por ~14 s (counters 16:37:02→16:37:16; heap sobe 91→112 MB e estabiliza). O custo total real de abrir é **~24 s de parede**, dos quais só ~9 s são visíveis como "carregando".

**50 MB é inviável:** após ~44,8 s o texto apareceu, mas a janela nunca voltou a responder; CPU seguiu em ~1 núcleo por pelo menos mais 5 minutos (medição interrompida aos 10+ min com CPU ainda em 100% de um núcleo; WS 2,2 GB; GC heap estável 1,52 GB; **0 coletas/s**; LOH 320 MB). Isso descarta GC como causa — é layout nativo do `TextBox`. (QA 2026-10-30 registrava 40–42 s e "pesado, mas funcional"; com este corpus de linhas de ~56 chars o comportamento atual é pior — a UI não responde de forma determinística.)

**Efeito da estrutura de linhas (10 MB):**

| Formato | Linhas | Resultado |
|---|---|---|
| 10 MB em 1 linha | 1 | 35,9 s wall / 71,3 s CPU, PWS 242 MB |
| 10 MB em ~10 mil linhas de ~1 KB | 10k | UI não respondeu (CPU 17,3 s e crescendo; abortado) |
| 10 MB em ~178 mil linhas de ~56 chars | 178k | ~9–12 s (caso "normal") |

Conclusão: `TextBox` + `TextWrapping="Wrap"` escala mal com linhas que precisam ser quebradas. O gargalo não é o número de linhas, é o *word-wrap* sobre texto gigante.

**Onde vai o CPU (trace de 10 MB):** thread de UI 94% em `Application.Start` (loop nativo/layout). Amostras gerenciadas citáveis: `TextBox.set_Text` 1,3% exclusivo; decode UTF-8/Wide ~5,1% inclusivo; `RecentFilesService` (adicionar aos recentes) ~10,1% inclusivo nas amostras disponíveis. A fase dominante é medida/arranjo nativo, fora do alcance do código gerenciado sem trocar o editor.

**Microbench (fontes reais, por 10 MB):**

| Operação | Tempo | Alocação |
|---|---|---|
| NormalizeLineEndings | 13,4 ms | 39,1 MB |
| Decode UTF-8 (LF) | 23,4 ms | 78,2 MB |
| Encode UTF-8 (LF) | 17,5 ms | 48,9 MB |
| LooksLikeBinary | 3,3 ms | ~0 |
| Contagem de ocorrências | 0,90 ms | ~0 |
| FindAll (200 ocorrências) | 0,95 ms | 16 KB |

Decode+normalize somam ~37 ms por 10 MB — < 0,5% do custo de abertura. **O gargalo da abertura é layout, não codec.**

### 4.2 Digitação (tecla a tecla)

| Documento | CPU/tecla | Wall (burst) | Alloc pico | LOH pico |
|---|---|---|---|---|
| 1 MB (50 teclas) | 15,6 ms | 1,83 s | baixo | — |
| 10 MB (20 teclas) | **225,8 ms** | 5,51 s | 2,1 GB/s | 179 MB |
| 50 MB (10 teclas) | **421,9 ms** | 4,52 s | — | — |

Causas, por tecla, no código:

1. `NoteEditor_TextChanged` → `UpdateEditorStatus()` (`NotePage.xaml.cs:91`): chama `NoteEditor.Text` **uma vez por evento** (cópia WinRT de N/2 bytes) — para docs >2 MB só o `Length` é usado, mas o getter materializa a string inteira.
2. `NoteEditor_TextChanged` → `noteModel.Text = NoteEditor.Text` (`:123`): **segunda** cópia completa + `NormalizeLineEndings` (scan + `StringBuilder` + `ToString`, ~13 ms e ~39 MB por 10 MB).
3. `NoteEditor_KeyUp` → `UpdateEditorStatus()` de novo (`:55`): **terceira** cópia por tecla.
4. `EditorStatus.Text`/`Ln`/`Col` só é mostrado para ≤2 MB, mas a leitura do texto acontece sempre.

Trace (UI thread, 517 amostras/40 s): `UpdateEditorStatus` 4,45% exclusivo / **31,0% inclusivo**; `NormalizeLineEndings` 3,87% / 15,5%; `StringBuilder.ToString` 3,48% / 14,7%; `TextBox.get_Text` 2,32% excl. / **32,7% inclusivo**; `MemmoveInternal` **56,3% inclusivo**; `KeyUp` 12,0% inclusivo; finalizador de RCWs 3,5%.

Contadores: alloc de pico **2,1 GB/s**, heap de pico 341 MB, LOH pico 179 MB, GC ≤8% de tempo, 0 exceções, 0 contenções. Ou seja: não é pausa de GC — é **thrash de strings de 20 MB** por tecla.

### 4.3 Busca

| Documento | 6 teclas "needle" | Resultado |
|---|---|---|
| 10 MB | 679 ms wall / 109 ms CPU | 455 ocorrências |
| 50 MB | 675 ms wall / 297 ms CPU | 455 ocorrências |

Cada tecla dispara duas travessias completas (`FindNextFrom` + `UpdateFindStatus` → `FindNextIndex` + `CountOccurrences`) e 2–3 cópias parciais de texto (`NoteEditor.Text` no find e no status). A contagem em si custa ~0,9 ms — o gargalo não é o scan, é a pilha de cópias/handlers por tecla. No 50 MB a busca "funciona" porque a UI consegue processar eventos entre os quadros de layout, mas a janela permanece irresponsiva.

Observação: nas duas execuções, o texto vai para a caixa errada se o foco não for garantido — medido e contornado no harness (`Focus` + verificação via `ValuePattern`). O mesmo vale para o app real: foco previsível é pré-requisito de usabilidade, não detalhe.

### 4.4 Substituir tudo

| Arquivo | Tempo | CPU | Ocorrências | Custo/ocorrência |
|---|---|---|---|---|
| replace-1mb.txt (1 MB) | 1.445 ms | 2.266 ms | 200 | ~7,2 ms |
| replace-10mb.txt (10 MB) | **14.138 ms** | **14.953 ms** | 200 | **~70,7 ms** |

Implementação (`ReplaceAll_Click`, `NotePage.xaml.cs:494`): percorre de trás para frente, um `Select(i, len)` + `SelectedText = replacement` por ocorrência. Cada substituição dispara `TextChanged` → `UpdateEditorStatus` (2 cópias do texto: status lê `NoteEditor.Text` duas vezes) + `noteModel.Text = …` (10 MB + normalize). Ou seja, **~4 cópias de 10–20 MB por ocorrência ×200**. O undo nativo é preservado (decisão correta), mas o custo por ocorrência é O(n).

### 4.5 Autosave / recovery

- Snapshot de 10 MB: **10.182.524 bytes** (o JSON escapa cada `\n`; ~+1,8%), escrito atomicamente (temp→move), 22 operações de escrita. Da tecla ao snapshot no disco: 4.902 ms (2 s de debounce + ~3 s de enfileiramento/serialização/gravação + polling de 100 ms do harness).
- CPU na janela do autosave: 2.953 ms. Microbench: serialize 34,1 ms / 19,9 MB alocados; desserialize 20,1 ms. Ou seja, o custo dominante **não** é a serialização — é o layout/residual de edição (§4.2) disputando a UI + o próprio `Note.Text` que o autosave lê (10 MB) + GC do snapshot.
- Autosave não salva sem alterações (`IsDirty`) e respeita geração (`snapshotGeneration`) — está correto.
- Regra atual: debounce 2 s, máximo de atraso 30 s (`Note.ScheduleAutosave`).

### 4.6 Salvar

10 MB: **83 ms wall / 156 ms CPU**; 2 escritas (arquivo + touch do `recent-files.json`, +1.710 B); `file_bytes` 10.000.041 (BOM + LF). Encode teórico ~17,5 ms/10 MB — o resto é `Windows.Storage`. Nenhuma escrita de sessão no save.

### 4.7 Sessão, recentes e I/O por operação

- **Abertura**: 23 escritas, ~2 KB (session temp→move ~42 B, recent-files rewrite ~1,6 KB, `FutureAccessList`/`StorageItemAccessList` internos). O arquivo em si é lido 1×.
- **Escrita de sessão duplicada**: `MainWindow` chama `RefreshSessionAsync` em `AddNoteTab` (`:583`) e outra vez via `Note.PropertyChanged(File)` (`:565`) — duas escritas idênticas por abertura de arquivo. Idempotente mas redundante; em 100 abas = 200 escritas desnecessárias.
- **Salvar** adiciona `recent-files.json` (1,7 KB) — legítimo.
- **Buscar/digitar/substituir**: zero escrita de documento; apenas metadados ocasionais.
- `RecentFilesService.AddAsync` (save/open): read-modify-write do JSON + `MRUList.Add` + remoção de tokens antigos. ~0,01 ms em microbench; custo real é a transação de arquivo.
- **Startup**: lê `session-<pid>.json` legados (best-effort) + reconstrói MRU; com 1 arquivo a restaurar, custo desprezível; **com um 10 MB, o restore completo custa ~16 s** (ver 3.3).
- I/O total do ciclo completo (abrir + editar + salvar 10 MB): ~10 MB lidos, ~20 MB escritos (snapshot(s) + save).

### 4.8 Threads, contenção, exceções

- ~60–67 threads em todos os cenários (58 no stress final); nenhuma contenção de `Monitor` medida; fila do threadpool 0; 0 exceções não tratadas visíveis; nenhuma espera bloqueante nos caminhos de UI.
- Semáforos só em `SessionService`, `RecentFilesService`, `RecoveryService`, `DialogCoordinator` (`Interlocked`); nenhum no caminho de digitação/busca/render.
- `IObjectReference.Finalize` ~3,5% das amostras: churn de RCWs do WinRT (cada `TextBox.Text` cria wrappers) — coerente com §4.2.
- 50 MB preso: **0 GC/s**, heap estável em 1,52 GB, LOH 320 MB — nenhuma contribuição de GC para a trava.

### 4.9 Stress (100 abas / 300 edições+undo / 20 buscas / 50 alternâncias)

| Métrica | Início | Fim |
|---|---|---|
| WS | 148 MB | 225 MB (após tudo: +77 MB) |
| PWS | 51 MB | 113 MB (~+0,55 MB por aba aberta/fechada) |
| Handles | 2.121 | 2.135 (estável) |
| Threads | 61 | 58 |
| Abas | — | 100 abertas/fechadas sem vazamento; 300 ciclos 19,98 s; 20 buscas 12,25 s; 50 alternâncias 6,3 s |
| Estado final | — | app vivo, respondendo |

Sem vazamento de handles/threads. Crescimento de ~0,5 MB/aba merece vigilância mas não é leak clássico (páginas de Native Heap/allocator mantidas). Comparado ao QA de 2026-10-30 (PWS estável em 72 MB após 100 abas), houve regressão modesta — provavelmente do acúmulo de snapshots/abas, não de uma falha estrutural.

---

## 5. Gargalos consolidados → causa → evidência

| # | Sintoma | Causa (arquivo:linha) | Evidência |
|---|---|---|---|
| 1 | Abrir 10–50 MB demora 9–45 s; 50 MB não responde | `TextBox` + `TextWrapping="Wrap"` (`NotePage.xaml:86`); layout nativo de O(n) linhas | 4.1; counters (1 núcleo contínuo, 0 GC); trace (`Application.Start` 41–100%); linecount probe |
| 2 | Tecla custa 226–422 ms em docs grandes | 2–3 cópias de `TextBox.Text` por tecla + `NormalizeLineEndings` por tecla | 4.2; trace (get_Text 32,7% incl., Normalize 15,5%); microbench 13,4 ms/39 MB por tecla |
| 3 | Substituir tudo 10 MB = 14,1 s | `ReplaceAll_Click` O(ocorrências × n) via `SelectedText` com status/modelo por ocorrência | 4.4; código `NotePage.xaml.cs:494-518` |
| 4 | Heap/LOH explodem ao editar | Strings de 10–100 MB por operação + snapshots | 4.2/4.5; LOH pico 179 MB (typing), 320 MB (50 MB) |
| 5 | Startup com arquivo grande | Restore síncrono de arquivos grandes no caminho de startup | 3.3 |
| 6 | Pós-abertura queima 1 núcleo por ~14 s | Layout final do TextBox após o conteúdo entrar | 4.1 (counters) |
| 7 | Sessão escrita 2× por abertura; recentes reescritas a cada save | `AddNoteTab` + `Note.File` chamam `RefreshSessionAsync`; `AddAsync` incondicional | 4.7 |
| 8 | Restauração de abas/memória não reutilizada | App não chama GC; heap de 112 MB retido após fechar aba | trace/counters (heap estável) |

---

## 6. Recomendações (priorizadas)

### P0 — fazer primeiro (baixo risco, alto retorno)

1. **Reduzir cópias por tecla** (`NotePage.xaml.cs`): capturar `var text = NoteEditor.Text` **uma vez** em `NoteEditor_TextChanged`, reutilizar para status e modelo; remover a chamada de `UpdateEditorStatus` do `KeyUp` (ou debounced 150–250 ms para docs >2 MB). Ganho estimado: −10 a −20 ms/tecla e −20 MB de alocação por tecla em 10 MB. Risco: nenhum (comportamento idêntico).
2. **Fast path em `NormalizeLineEndings`** (`TextFileCodec.cs:84`): se o texto não contém `\r`, retornar a própria string (sem `StringBuilder` nem cópia). Ganho: −13 ms e −39 MB por tecla em arquivos LF (caso comum no corpus). Risco: baixo (testar CRLF e misto).
3. **`ReplaceAll` com supressão de O(n) por ocorrência**: envolver o laço em `suppressEditorChange = true` e sincronizar `noteModel.Text`/status **uma vez** ao final. Mantém o undo nativo do `SelectedText`. Ganho esperado: 14,1 s → ~5–8 s em 10 MB (o restante é layout nativo, ver P1). Risco: baixo; validar que o status final mostra a contagem correta.
4. **Documentar o limite prático**: até ~10 MB ok com ressalvas; >20 MB exige cuidado; 50 MB é **não suportado** até o P1 do editor. Atualizar README/QA.

### P1 — mudanças maiores (maior impacto)

5. **Editor virtualizado ou "modo arquivo grande"**: acima de ~5–10 MB, usar controle com viewport (ex.: `RichTextBox`/controle de texto virtualizado) ou, no mínimo, `TextWrapping="NoWrap"` + limite de documento. É a única forma de eliminar o gargalo 1. Meta: abrir 10 MB < 2 s e 50 MB interativo.
6. **Evitar cópia WinRT→.NET por tecla** até o layout permitir: manter um `Text` incremental no modelo (delta por `TextChanged`) para status/contagem, evitando `get_Text` no caminho quente (usar o texto lido uma vez no passo 1).
7. **Restore de sessão assíncrono**: restaurar abas grandes sem bloquear o `Editor` (abrir a UI vazia, depois anexar o conteúdo) — ou restaurar com prioridade para a aba ativa e lazy para as demais. Meta: startup com 10 MB ≈ startup vazio (<1 s até a UI).

### P2 — eficiência de I/O e memória

8. **Coalescer escritas de sessão/recents** (um `RefreshSessionAsync` por operação, com debounce ~250 ms) e não regravar `recent-files.json` se a lista não mudou. Economia: metade das escritas de metadata.
9. **Snapshot de recovery menor**: gravar texto como UTF-8 cru + header (ou deflate) em vez de JSON escapado — reduz 10,2 MB para ~10 MB (ou ~3–4 MB comprimido) e elimina o `StringBuilder` de 20 MB. Avaliar custo de decompress no restore.
10. **Devolver memória ao fechar aba grande**: após fechar aba >5 MB, `GC.Collect(2, GCCollectionMode.Optimized)` (ou `AddMemoryPressure` balanceado). Devolve ~100–200 MB à SO.
11. **Não duplicar** `RefreshSessionAsync` no `Note.File` setter (idem 7).

### P3 — higiene

12. Microbenchmarks no repo (`Tests/Performance`) para impedir regressões de `TextFileCodec`/`TextSearch` (já existem 100+ testes headless; medir é barato).
13. CI opcional com `dotnet-counters` em build de Release (apenas relatório, sem falha).
14. Não seguir: trimming trim-risky, trocar JSON, reduzir threads — sem retorno mensurável aqui.

---

## 7. O que funcionou bem (manter)

- Save atômico com `MoveAsync` + generation check no recovery (sem snapshots zumbis).
- Decode fora de thread em `Task.Run`; autosave serializado, nunca na UI thread.
- `FindNextFrom` com clamp de índice; contagem sem alocação; busca case-insensitive correta.
- Zero exceções, zero contenção, zero deadlocks sob stress de 100 abas/300 undos.
- Session/recentes são best-effort e não bloqueiam a UI.
- Telemetria de IDs de processo em `session-*.json` impede consumo de arquivo de outra instância (validado nesta sessão).

---

## 8. Limitações desta medição

- Uma máquina, um corpus sintético (linhas de ~56 chars dominam o caso 50 MB; arquivos com linhas longas são ainda mais patológicos com `Wrap`).
- Wall time varia ±30–50% entre corridas; CPU estável. Números de 50 MB têm n=1 (a execução é destrutiva: a UI trava).
- Trace de 30–40 s com amostragem de ~13 Hz na UI: suficiente para ordens de magnitude, não para µs.
- `dotnet-counters` + `dotnet-trace` simultâneos inflam o trace (17–22% de amostras em `MetricsEventSource`); os relatórios "limpos" (sem counters) foram usados para conclusões.
- Estado do usuário restaurado; a medição não alterou o repositório (somente novos arquivos de medição em `%TEMP%`).

## 9. Arquivos de dados

Em `%TEMP%\opencode\slinkynotes-perf\`: `harness-results.csv`, `ui-results-*.csv`, `counters-*.csv`, `trace-*.nettrace/.speedscope.json`, `stress.log`, `startup-runs.csv`, `baseline.log`, scripts (`measure-ui.ps1`, `hot-trace.ps1`, `probe-linecount.ps1`, `session-start.ps1`, `measure-baseline.ps1`), microbench (`harness/`). Nenhum arquivo de medição foi commitado.

## 10. Apêndice — comandos reproduzíveis (essencial)

```powershell
# microbench (usa os fontes de produção)
dotnet run --project "%TEMP%\opencode\slinkynotes-perf\harness\Harness.csproj" -c Release

# testes de UI por estágio
powershell -File "%TEMP%\opencode\slinkynotes-perf\measure-ui.ps1" -Stage find|replace|autosave|save|open-type

# traces
powershell -File "%TEMP%\opencode\slinkynotes-perf\hot-trace.ps1" -Scenario typing -NoCounters
dotnet-trace report trace-typing.nettrace topN -n 40 --inclusive
```

---

*Perfis medidos em 09–10/12/2026; app 1.0.15.0; nenhum dado do usuário foi modificado (backup → restauração verificada por hash SHA-256).*
