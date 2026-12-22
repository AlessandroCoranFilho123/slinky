# Correção do vazamento de memória — SlinkyNotes 1.0.16.0 (2026-12-11)

Correção do leak confirmado em
[`docs/desempenho/PROFILING-MEMORIA-2026-12-11.md`](../desempenho/PROFILING-MEMORIA-2026-12-11.md):
cada abrir/fechar de aba com arquivo retinha ~105–123 MB para sempre.

---

## 1. Causa raiz

Três assinaturas nunca removidas mantinham o grafo de cada aba fechada
(`NotePage` + `Note` + texto + árvore nativa WinRT) alcançável:

| Fonte | Detalhe |
|---|---|
| **x:Bind → ThemeService** | O binding `{x:Bind Theme.*}` do `NotePage` inscreve um listener em `ThemeService.Instance.PropertyChanged` — **singleton vivo**. O listener (alvo = objeto de bindings, cujo `dataRoot` é a página) só seria removido por `Bindings.StopTracking()`, que ninguém chamava. Cada página já criada ficava enraizada para sempre. |
| **MainWindow → note** | `MainWindow.xaml.cs:529/555` adicionavam duas lambdas anônimas em `note.PropertyChanged` (título da janela; header/aba + sessão + recentes) sem nunca removê-las; a closure captura o `TabViewItem` → `NotePage` → `Note`. |
| **Timer de autosave** | `DispatcherTimer` em execução mantém a `Note` alcançável até o tick (até 30 s) — raiz transitória em abas fechadas sujas. |

Prova por `gcroot` (dump de 886 MB): strong handle → cadeia de
`PropertyChangedEventHandler` → `NotePage` fechada; heap gerenciado ocioso
continha 62–82 MB com strings de 19,6 MB (texto de 10 MB em UTF-16) — tudo
nativo de WinRT pendurado nos wrappers retidos.

Abas **em branco** não disparavam (sem texto/árvore grande) — por isso o stress
de 100 abas do profiling de 10/12 não acusou.

## 2. Correção (1.0.16.0)

| Arquivo | Mudança |
|---|---|
| `Views/NotePage.xaml.cs` | Novo `ReleaseForClose()`: `Bindings.StopTracking()` (solta os listeners x:Bind de ThemeService e noteModel) + `NoteEditor.Text = string.Empty` com `suppressEditorChange` (libera o buffer nativo do editor de imediato). |
| `MainWindow.xaml.cs` | `AddNoteTab` usa handlers **nomeados** guardados em `noteHandlers` (dicionário por `Note`); `RemoveTab` chama `page.ReleaseForClose()`, remove as duas assinaturas (`-=`) e só então solta a aba. Para documentos >5 MB, `GC.Collect(2, GCCollectionMode.Optimized, blocking: false)` devolve a memória ao SO sem travar a UI. |
| `Models/Note.cs` | Novo `StopAutosave()` — para o debounce pendente no fechamento. |
| `ThemeWindow.xaml.cs` | `Bindings.StopTracking()` no `Closed` (mesma exposição x:Bind ao singleton; a janela já removia o `ThemeChanged` próprio). |

`RemoveTab` continua sendo o único caminho de fechamento de aba (garantia já
existente). Build: 0 avisos (analisadores + code style); testes headless
104/104.

## 3. Evidência — antes vs depois (mesmo harness, mesma máquina)

Bateria: abrir/fechar `big-10mb.txt` (9.999.976 B) por ativação de arquivo +
UIA, medição de PWS por fase (`%TEMP%\opencode\slinkynotes-mem\scripts\`).

| Métrica | Antes (1.0.15) | Depois (1.0.16) |
|---|---|---|
| PWS após fechar a 1ª aba | 255,8 MB | **129,9 MB** |
| PWS após 10 ciclos fechados | 1.325,7 MB (linear, +105/ciclo, nunca volta) | 421,1 MB (com devolução a cada ciclo) |
| Idle ~2 min após 10+3 ciclos | 487 MB e subindo | **307,4 MB** (platô) |
| Ciclo com settled **abaixo** do anterior | nunca | sim (278,3 < 335,5 de base) |
| GC heap gerenciado ocioso pós-ciclos | 62–82 MB (strings de 19,6 MB retidas) | **1,4 MB** (17.866 objetos; nenhum `NotePage`/string retida) |

- O heap gerenciado ocioso pós-fix (gcdump de 608 KB) não contém nenhuma
  `NotePage`, `Note` ou string grande: **a raiz gerenciada foi eliminada**.
- O residual de PWS (~240–270 MB acima da base após 13 ciclos com arquivos de
  10 MB) é **platô nativo de plataforma** (layouts/caches de XAML/DWrite), não
  crescimento linear: os valores assentados oscilam (278 → 287 → 307) e há
  devolução real a cada fechamento. A melhoria estrutural para reduzir esse
  platô continua sendo o editor virtualizado/`NoWrap` (P1#5 do profiling).

## 4. Armadilha de build descoberta durante a validação

O primeiro pacote 1.0.16.0 gerado **crashava no startup** (`0xc000027b` em
`Microsoft.UI.Xaml.dll`, offset `0x39dce5`, ~1 s após a ativação; sem
`crash.log`) — mesmo offset do crash que o usuário sofreu às 12:54. Causa: o
pacote foi gerado sobre um `obj/` onde o **XamlCompiler tinha falhado** em um
build anterior (`MSB3073`); o build incremental seguinte passou (C# OK) e
empacotou XAML inconsistente.

- **Regra**: se o XamlCompiler falhar em qualquer build, gerar o pacote só
  depois de um build `--no-incremental` (ou limpar `obj/`).
- Bisect: 1.0.15 inicia / 1.0.16 (pacote corrompido) crasha / 1.0.16
  **reconstruído limpo** inicia normalmente — o código da correção não era o
  culpado.
- **Dumps do WER** disponíveis em `%LOCALAPPDATA%\CrashDumps`
  (`SlinkyNotes.exe.6788.dmp` = 12:54; `16416/3528/18744` = pacote corrompido;
  há também 5 dumps de 08/12). A pilha gerenciada das stowed exceptions não é
  exposta pelo `dotnet-dump` (`pe`/`clrstack` mostram só `Program.Main` →
  `Application.Start`); análise completa exigiria WinDbg (`!pde`) — fica para a
  Fase 4.

## 5. Validação executada

1. Build Release x64: 0 avisos/0 erros (`--no-incremental` +
   `EnforceCodeStyleInBuild`).
2. Suíte headless: **104/104**.
3. MSIX assinado instalado (`Add-AppxPackage -ForceUpdateFromAnyVersion`);
   startup normal; LocalState do usuário preservado (backup SHA-256 antes,
   restauração verificada depois; MRU do usuário mantido, incluindo a entrada
   que o próprio usuário criou durante os testes).
4. Harness de ciclos (10 + 3 ciclos, ativação por arquivo + UIA sem roubo de
   foco) — números da seção 3.
5. Estado final da máquina: 1.0.16.0 instalado; nenhuma instância rodando;
   `recent-files.json` íntegro (11 entradas, JSON válido).
