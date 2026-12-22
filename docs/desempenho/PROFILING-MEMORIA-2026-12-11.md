# Profiling de memória e armazenamento — SlinkyNotes 1.0.15 (2026-12-11)

Fase 3 do plano [`docs/TODO.md`](../TODO.md): investigação de memory leaks, memória
retida, composição de heap e armazenamento. A parte de CPU/latência por operação
já estava coberta por [`docs/desempenho/DESEMPENHO-PROFILING-2026-12-10.md`](DESEMPENHO-PROFILING-2026-12-10.md);
este relatório cobre o que faltava: **leaks (§2.1), alocações retidas (§2.4),
heap dump (§2.5) e armazenamento (§3 do plano)**.

**Nada no código de produção foi alterado.** Os dados do usuário foram
preservados: a janela pessoal do usuário (PID 9684) não foi tocada; o teste rodou
em instância própria; `LocalState` teve backup com SHA-256 antes e restauração
cirúrgica depois (`recent-files.json` restaurado por hash; sessões órfãs dos
PIDs de teste removidas).

---

## 1. Resumo executivo

| Achado | Evidência | Severidade |
|---|---|---|
| **Vazamento de memória ao abrir/fechar abas com arquivo**: cada ciclo abre/fecha de um documento de 10 MB retém **~105–123 MB** que nunca voltam (nem após 120 s de idle) | PWS por ciclo fechado: 255,8 → 1.325,7 MB em 9 ciclos (§3.1); 68,9 → 437,8 MB em 3 ciclos (§3.2) | **Alta** |
| **Retenção gerenciada**: abas fechadas continuam alcançáveis via cadeia de `PropertyChangedEventHandler` a partir de um strong handle do runtime; `NotePage`, `Note` e a string de 19,6 MB (texto de 10 MB em UTF-16) ficam retidos | `gcroot` no dump: strong handle → handlers → `SlinkyNotes.Views.NotePage` (§4) | **Alta** |
| **A maior parte do custo é nativa**: PWS 487 MB vs heap gerenciado 82 MB no estado ocioso pós-ciclos — ~85–105 MB nativos (XAML/DWrite/TextBox) por aba de 10 MB | gcdump: GC Heap 62,3→82,0 MB enquanto PWS cresce ~370 MB (§4.1) | Alta |
| **Crash real observado**: `0xc000027b` (stowed exception) em `Microsoft.UI.Xaml.dll` às 12:54:16, **sem `crash.log`** — handler gerenciado não captura stowed exceptions | Event Log Application Error 1000, PID 6788 (§6) | Média |
| Saída silenciosa de instância sem evento no Event Log (13:31), durante anexo de ferramenta de diagnóstico | ausência de processo + ausência de evento (§6) | Média |
| Armazenamento: sem crescimento descontrolado; `recent-files.json` reescrito a cada startup/abertura; sessões órfãs de instâncias mortas só são limpas no próximo startup; snapshots de recovery são removidos no fechar da aba | §7 | Baixa |

Causa-raiz do vazamento (§4.2): assinaturas de `Note.PropertyChanged` **nunca
removidas** — `MainWindow.xaml.cs:529` e `:555` (duas lambdas por aba) e a
assinatura `{x:Bind}` de `NotePage.g.cs` (alvo = a `NotePage`) — mais a retenção
nativa do visual tree WinRT atrelado. Abas **sem arquivo** (em branco) não
vazam de forma perceptível, o que explica por que o stress de 100 abas do
profiling de 10/12 (§4.9) e o QA de 2026-10-30 não acusaram o problema.

---

## 2. Método

- **Instância de teste separada** (a janela do usuário permaneceu aberta e intacta
  até o próprio usuário fechá-la às ~12:47). Abertura de documentos pela
  **ativação por arquivo** (`Start-Process <arquivo>` — mesma rota do Explorer);
  fechamento de aba por **UIA `InvokePattern` no botão fechar da `TabViewItem`** —
  sem `SendKeys` e sem roubar foco (o usuário estava usando a máquina).
- **Medições por fase**: WS/PWS (`Get-Process` + `Win32_PerfFormattedData` —
  `WorkingSetPrivate`), threads e handles, a cada abertura/fechamento.
- **Contadores**: `dotnet-counters collect -p <pid> System.Runtime --refresh-interval 2`
  durante a bateria (GC heap por geração, LOH, alocação, coleções).
- **Heap dump**: `dotnet-gcdump collect` em 3 estados (pós-3-ciclos ocioso,
  carregado, pós-fechamento+120 s) + `dotnet-dump collect` (886 MB) com
  `dumpheap`/`gcroot`/`gchandles` para cadeias de raízes.
- **Corpus**: `%TEMP%\opencode\slinkynotes-mem\corpus\` — `big-10mb.txt`
  (9.999.976 B, ~178,6 mil linhas de ~56 chars) e `small-1mb.txt` (999.992 B),
  ASCII puro (1 byte/char).
- Scripts em `%TEMP%\opencode\slinkynotes-mem\scripts\` (`mem-cycles2.ps1`,
  `mem-cycles3.ps1`, `restore.ps1`, `prep.ps1`); resultados em `results\`
  (`cycles3.csv`, `cycles-v2.csv`, `counters.csv`, `report-*.txt`, `gcroot-out.txt`).

Ambiente: Windows 10 19045 x64, Ryzen 7 5700X (16 threads), 16 GB RAM, app
instalado 1.0.15.0 (MSIX x64 self-contained, WindowsAppSDK 1.8), usuário
utilizando a máquina normalmente durante a medição.

---

## 3. Evidência do vazamento

### 3.1 Bateria de 10 ciclos (abrir/fechar `big-10mb.txt`, instância 5524)

PWS **após fechar a aba** (o estado que deveria voltar à base):

| Ciclo fechado | PWS (MB) | Δ desde o ciclo anterior |
|---|---|---|
| attach (1º) | 255,8 | — |
| 2 | 425,3 | +169,5 |
| 3 | 494,7 | +69,4 |
| 4 | 604,2 | +109,5 |
| 5 | 679,2 | +75,0 |
| 6 | 768,4 | +89,2 |
| 7 | 951,5 | +183,1 |
| 8 | 1.134,4 | +182,9 |
| 9 | 1.210,3 | +75,9 |
| 10 | **1.325,7** | +115,4 |

Crescimento essencialmente **linear**: ~105 MB/ciclo retidos em média (regressão
sobre os 9 incrementos). A janela mostrava apenas a aba `small-1mb.txt` em todos
os estados "fechado" (título verificado por UIA após cada fechamento) — as abas
realmente saíram da `TabView`.

### 3.2 Bateria limpa de 3 ciclos (instância 9496, partida fresca)

| Fase | PWS (MB) | Threads | Handles |
|---|---|---|---|
| idle-start (aba `small-1mb`) | **68,9** | 60 | 2.080 |
| loaded-1 | 232,3 | 59 | 2.087 |
| closed-1 | 232,7 | 64 | 2.133 |
| loaded-2 | 353,7 | 63 | 2.143 |
| closed-2 | 355,2 | 66 | 2.220 |
| loaded-3 | 452,9 | 65 | 2.232 |
| closed-3 | 437,8 | 65 | 2.256 |
| idle 20 s | 437,7 | 63 | 2.224 |
| loaded (p/ dump) | 506,4 | 63 | 2.247 |
| **idle 120 s pós-fechamento** | **487,2** | 48 | 2.150 |

- Base ociosa: 68,9 MB. Após 3 abrir/fechar de 10 MB: **437,8 MB** (~+123 MB/ciclo).
- **120 segundos de idle não devolvem nada** (487,2 MB — o ciclo de dump teve o
  mesmo comportamento). Threads caíram 63→48 (limpeza parcial), a memória não.
- Handles crescem ~15–20 por ciclo (2.080 → 2.256) — coerente com retenção de
  objetos WinRT por aba fechada.

### 3.3 O que NÃO vazou

- Abas em branco: stress de 100 abas (profiling 10/12, §4.9) reteveu ~0,55 MB/aba
  e o QA de 30/10 mediu PWS estável — abas sem conteúdo não disparam o problema.
- O documento é lido 1× por abertura (sem I/O duplicado — §4.1 do profiling 10/12).
- Nenhum crescimento anômalo de `LocalState` (§7).

---

## 4. Composição do heap (gcdump + dotnet-dump)

### 4.1 Gerenciado vs nativo

| Fonte | Valor |
|---|---|
| GC Heap máx. durante toda a bateria (dotnet-counters) | **231,9 MB** |
| GC Heap ocioso pós-3-ciclos (gcdump `idle-3cycles`) | 62,3 MB (18.943 objetos) |
| GC Heap ocioso pós-4º fechar + 120 s (gcdump `idle-after-close`) | **82,0 MB** |
| PWS no mesmo momento | **487,2 MB** |

A diferença (≈400 MB retidos com apenas 82 MB de heap gerenciado) mostra que a
maior parte da retenção é **memória nativa** — visual tree WinRT, buffers e
layouts de texto (`TextBox` + `TextWrapping="Wrap"`), buffers DWrite — mantida
viva junto com os wrappers gerenciados.

O delta do heap gerenciado entre os dois gcdumps (+19,6 MB) é exatamente
**uma string de 10.000.000 chars em UTF-16** — o texto do documento fechado
continua alcançável no heap gerenciado.

### 4.2 Cadeia de raízes (gcroot, dump de 886 MB)

Todas as `NotePage` de abas fechadas respondem à mesma cadeia:

```
HandleTable:
    000001e6679f13e8 (strong handle)
          -> 01e66c012198  System.ComponentModel.PropertyChangedEventHandler
          -> 01e66b82fc98  System.ComponentModel.PropertyChangedEventHandler
          -> 01e66b82fe50  System.ComponentModel.PropertyChangedEventHandler
          -> 01e66b81f0b8  System.ComponentModel.PropertyChangedEventHandler
          -> 01e66b81f518  SlinkyNotes.Views.NotePage (dependent handle)
Found 1 unique roots.
```

- O strong handle aponta para um `System.Object[]` de 1.020 slots do runtime
  (`gchandles`: 25 strong handles na tabela) que referencia os handlers.
- `_target` do primeiro handler da cadeia = **uma `NotePage` de aba fechada**
  (verificado com `dumpobj`).
- `dumpheap -type SlinkyNotes.Views.NotePage` lista **~30 instâncias** para uma
  janela com 1 aba; idem `TabViewItem`/`TextBox`/`Button` residuais.

Assinaturas de `PropertyChanged` no código que **nunca são removidas**:

| Local | Assinatura | Alvo (target do delegate) |
|---|---|---|
| `MainWindow.xaml.cs:529` | `note.PropertyChanged += (s,e) => … UpdateWindowTitle()` | `MainWindow` |
| `MainWindow.xaml.cs:555` | `note.PropertyChanged += (s,e) => … tabItem.Header / RefreshSession / RecentFiles` | `MainWindow` (closure captura `tabItem` → `NotePage` → `Note` + texto) |
| `NotePage.g.cs` (x:Bind) | `cache_noteModel.PropertyChanged += PropertyChanged_noteModel` (desfeito só em `StopTracking`/Unloaded) | **`NotePage`** |

Com o `NotePage`/`Note` retidos, o visual tree nativo da aba fechada não é
liberado — daí o custo nativo de ~85–105 MB por aba de 10 MB.

### 4.3 Interpretação

1. O **resíduo gerenciado** (páginas, modelos, strings) é de correção direta no
   app: remover as assinaturas no fechar da aba (guardar os delegates e `-=`)
   e/ou parar o tracking do `x:Bind` (`page.Bindings.StopTracking()`) no
   fechamento.
2. O **custo nativo** deve cair junto quando os wrappers gerenciados forem
   liberados (o ciclo de vida WinRT segue o wrapper); se parte persistir, são
   caches de plataforma — mitigável com `GC.Collect(2, GCCollectionMode.Optimized)`
   no fechar de aba grande (P2#10 do profiling 10/12) e, na raiz, com o editor
   virtualizado/NoWrap (P1#5).
3. A recomendação P2#10 do profiling de 10/12 ("devolver memória ao fechar aba
   grande") fica **confirmada e elevada**: não é só o allocator retendo — há
   retenção enraizada real.

---

## 5. Recomendações (para a Fase 5)

| # | Ação | Esforço | Verificação |
|---|---|---|---|
| F1 | Guardar os dois delegates de `AddNoteTab` em campos por aba e remover (`-=`) em `RemoveTab`/`TabCloseRequested` | Pequeno | Harness de ciclos: PWS volta a ~base após 10 abrir/fechar |
| F2 | No fechamento: `page.Bindings.StopTracking()` (x:Bind) e limpar `NoteEditor.Text`/`Note.Text` antes de soltar a página | Pequeno | idem + sem regressão de recovery/undo |
| F3 | `GC.Collect(2, GCCollectionMode.Optimized)` condicionado ao fechar de aba >5 MB (P2#10) | Trivial | PWS pós-fechamento; sem pausa perceptível (idle) |
| F4 | Retestar com o mesmo harness (abrir/fechar ×10, ×100) como critério de aceite da Fase 5 | — | curva PWS plana |
| F5 | Se resíduo nativo persistir após F1–F3: priorizar P1#5 (editor virtualizado / `NoWrap` acima de N MB) | Grande | 50 MB interativo (meta do profiling 10/12) |

---

## 6. Estabilidade: crash e saída silenciosa observados

- **Crash 12:54:16** — Event Log (Application Error 1000): `SlinkyNotes.exe`,
  módulo `Microsoft.UI.Xaml.dll` 3.1.8.0, exceção `0xc000027b` (stowed
  exception XAML), PID 6788. Contexto: máquina com o app do usuário acabado de
  fechar, sessão órfã com token FAL de instância morta e ativação por arquivo
  em andamento. **Não reproduzido** em 4 tentativas controladas das mesmas
  rotas (ativação por arquivo com instância viva, com sessão órfã, e com ambas).
- **`crash.log` não foi gerado** no crash acima: `App_UnhandledException`
  (`App.xaml.cs:46`) não captura stowed exceptions nativas do XAML. Recomendação
  de observabilidade (§12 do plano): tratar também `Microsoft.UI.Xaml.Application`
  `UnhandledException` + `Application.Suspending`/`Failed`? e registrar falhas
  via WER (`Get-WinEvent Application` no diagnóstico); no mínimo documentar que
  crashes nativos só aparecem no Event Log.
- **Saída silenciosa 13:31** — instância de teste (5524, ~1,33 GB PWS) sumiu sem
  evento no Event Log e sem `crash.log`, durante anexo de `dotnet-gcdump`.
  Pode ser efeito da ferramenta de diagnóstico em processo com heap grande;
  registrar como suspeita, não como defeito do app (não reproduzido sem
  ferramenta anexada).

---

## 7. Armazenamento (Storage Profiling)

Observado em `LocalState` (`...\Packages\46cebc95-..._1xsa4dc8b90qj\LocalState`):

| Item | Comportamento medido | Avaliação |
|---|---|---|
| `recent-files.json` | reescrito **a cada startup** (13:02:25, sem abrir nada), a cada abertura (13:06:20, 13:08:28) e a cada save; ~1,5 KB | Chatty, mas limitado (10 entradas); sem risco de crescimento |
| `session-<pid>.json` | 1 arquivo por instância, **não é removido no fechar** — só limpo no próximo startup (`LoadAndClearAsync`) | Órfãos de instâncias mortas ficam no disco até a próxima partida (observado: 15800, 5524); inofensivo (≤100 B) e corrigível gratuitamente ao remover no fechar limpo |
| `Recovery\*.json` | criados por aba com conteúdo não salvo; **removidos ao fechar a aba** (pasta inteira sumiu às 12:37 quando as abas foram fechadas) | Ciclo de vida correto; sem acúmulo |
| `crash.log` | ausente mesmo após crash 0xc000027b | Gap de observabilidade (§6), não de armazenamento |
| Tamanho total LocalState | ~3 KB após toda a bateria | Sem crescimento descontrolado |
| FAL (FutureAccessList) | tokens adicionados por abertura; limpeza de tokens obsoletos existe no startup (`SessionService`) | Controlado; cap do sistema em 1.000 |
| Instalação | ~204 MB self-contained (medição de 10/12 segue válida) | — |

Não há "crescimento de armazenamento ao longo de semanas" no estado do app —
o problema de memória (§3–4) é de processo, não de disco.

---

## 8. Limitações

- Uma máquina, com o usuário ativo (YouTube, game, terminais) durante a medição —
  wall times variáveis, mas PWS/CPU de processo são afetados apenas por ruído
  pequeno; a monotonicidade do vazamento não é ruído.
- A identidade exata do dono do strong handle (tabela runtime de 1.020 slots)
  não foi resolvida — a cadeia completa handle→handler→`NotePage` está
  documentada; a correção no lado do app (F1/F2) é válida independente disso e
  o reteste (F4) decide.
- O crash de 12:54 não foi reproduzido; fica para a Fase 4 (fuzz das rotas de
  ativação + sessões órfãs + recovery parcial).
- gcdump em heaps grandes usa buffering lossy (aviso da ferramenta); as composições
  citadas vieram de dumps com PWS ≤ 506 MB e são consistentes entre si.

---

*Medições de 11/12/2026, 12:38–13:45. Estado do usuário preservado (janela
pessoal intocada; LocalState com backup SHA-256 e restauração verificada).
Próxima fase do plano: Fase 4 — testes avançados (stress/soak/fuzz/concorrência),
incluindo fuzz das rotas de ativação e reprodução do crash de 12:54.*
