# AGENTS.md — Guia de trabalho para agentes de IA

Este arquivo é o ponto de entrada para qualquer agente (Codex, Claude, Kimi, GLM/ZCode)
trabalhando neste repositório. Ele resume o essencial e aponta para a documentação
completa. Mantenha-o atualizado ao mudar o ambiente, os comandos ou o estado do projeto.

## O que é o projeto

Slinky Notes é um editor de texto leve para Windows em WinUI 3 (C#/.NET 10), com abas,
cinco temas com contraste WCAG AA, busca/substituição, impressão e recuperação de
conteúdo não salvo. Detalhes: [`README.md`](README.md) e
[`docs/auditorias/AUDITORIA-ARQUITETURA-E-PLANO.md`](docs/auditorias/AUDITORIA-ARQUITETURA-E-PLANO.md).

## Nomes

- GitHub: `slinky-notes` · diretório/projetos: `SlinkyNotes` · aplicação: **Slinky Notes** (com espaço).
- Checklist completo de uniformidade: [`docs/CONVENCAO-NOMES.md`](docs/CONVENCAO-NOMES.md).

## Mapa do repositório

- `SlinkyNotes/` — app WinUI 3 (`SlinkyNotes.csproj`, `Package.appxmanifest`, serviços de
  sessão, recovery, arquivos recentes e tema).
- `Tests/SlinkyNotes.Tests.csproj` — xUnit headless (`net10.0`, sem WinUI): persistência,
  busca, contraste, paginação, estado de aba, temas. Zero dependência de XAML/WinRT;
  roda em qualquer ambiente.
- `Tests/SlinkyNotes.IntegrationTests/` — xUnit WinUI (`net10.0-windows10.0.19041.0`,
  sem `UseWinUI`): serviços de armazenamento WinRT reais contra pasta temporária
  isolada (recovery, sessão, arquivos recentes, código de texto). Não instancia
  janelas WinUI.
- `Tests/SlinkyNotes.UITests/` — xUnit WinUI (`net10.0-windows10.0.19041.0`, com
  `UseWinUI=true`): instancia `NotePage` e testa interação de UI real — teclado
  (Tab, Ctrl+V, Shift+Insert), colagem (Paste/Copy/Cut), zoom (FontSize), busca,
  foco. Cobrem regressões de comportamento que o headless não alcança.
- `scripts/` — `Prepare-DevelopmentCertificate.ps1` (cert local `CN=Alessandro`),
  `Install-SlinkyNotes.ps1` (instala bundle de release, exige UAC — publicado como asset `Install-SlinkyNotes.ps1`)
  e `Remove-StaleSlinkyNotesOpenWith.ps1` (limpa entradas antigas do SlinkyNotes em “Abrir com”).
- `instalar-slinkynotes.bat` — fluxo local completo: cert + build assinado self-contained +
  registro do cert nas stores de máquina (UAC) + `Add-AppxPackage`.
- `.github/workflows/tests.yml` — CI: testes, builds x86/x64/ARM64, MSIX x64 assinado
  com cert efêmero, smoke de instalação e build trimmed diagnóstico.
- `.github/workflows/release.yml` — packages assinados por arquitetura
  (cert efêmero `CN=SlinkyNotes Release`) publicados como release com `SlinkyNotes-Release.cer`.

## Ambiente (máquina do Alessandro, verificado em 22/12/2026)

- Windows 10 19045 x64; shell Git Bash.
- .NET SDKs locais: `10.0.401` (alvo), `11.0.101`, `10.0.301` e `8.0.428`; alvo `net10.0-windows10.0.19041.0` (mínimo 17763).
- Apenas Windows PowerShell 5.1 (`powershell.exe`). **Não há `pwsh` nem `gh` instalados.**
- Modo de desenvolvedor ativo (`AllowAllTrustedApps=1`); AppXSvc em execução.
- Certificados de assinatura locais: dois `CN=Alessandro` em `CurrentUser\My` com
  chave privada e EKU de assinatura de código, válidos até 14/10/2027:
  - `307E3EC24E852C4588156FDB999433A1CCC11BC0` (usado na instalação de 28/10;
    também está nas stores de máquina `TrustedPeople` e `Root`)
  - `DF0BAEE0AD5C5F59F40443B4148B77D445B7BCB1`
- O `instalar-slinkynotes.bat` reutiliza o certificado existente mais novo, não cria outro.

## Comandos essenciais

```bash
# Testes (devem passar antes de qualquer commit)
dotnet test Tests/SlinkyNotes.Tests.csproj -c Release

# Build Release x64
dotnet build SlinkyNotes/SlinkyNotes.csproj -c Release -p:Platform=x64
```

MSIX assinado self-contained (receita idêntica à da CI; troque o thumbprint se o
certificado mudou):

```bash
dotnet build SlinkyNotes/SlinkyNotes.csproj -c Release --no-restore \
  -p:Platform=x64 -p:RuntimeIdentifier=win-x64 \
  -p:GenerateAppxPackageOnBuild=true -p:PublishReadyToRun=false \
  -p:PublishTrimmed=false -p:WindowsAppSDKSelfContained=true \
  -p:AppxPackageSigningEnabled=true \
  -p:PackageCertificateThumbprint=307E3EC24E852C4588156FDB999433A1CCC11BC0
# Saída: SlinkyNotes/AppPackages/SlinkyNotes_1.0.21.0_Test/*.msixbundle
```

**Armadilha de build do XamlCompiler**: se o XamlCompiler falhar em qualquer
build (aviso MSB3073), NÃO gere o pacote sobre o `obj/` existente — ele será
empacotado com XAML inconsistente e crashará no startup (`0xc000027b`,
offset `0x39dce5`). Sempre rode `--no-incremental` (ou limpe `obj/`) após
qualquer falha do XamlCompiler antes de gerar o MSIX. Veja
`docs/correcoes/FIX-LEAK-MEMORIA-2026-12-11.md` seção 4.

Instalação e lançamento (PowerShell) — leia [`docs/INSTALACAO-MSIX.md`](docs/INSTALACAO-MSIX.md)
antes de instalar pela primeira vez:

```powershell
Add-AppxPackage -Path <bundle> -ForceUpdateFromAnyVersion
Start-Process 'shell:AppsFolder\46cebc95-b2f1-4e6a-819f-0227204d1c62_1xsa4dc8b90qj!App'
```

Avisos de build benignos: `mspdbcmf.exe` não encontrado (pacote de símbolos) e
`PRI249 DESKTOP-EVENTLOG-INSTRUMENTATION`.

## Estado atual (24/12/2026)

- Plano de correções (`docs/arquivados/PLANO-CORRECOES-E-CHECKLIST.md`): **100% concluído**,
  incluindo o smoke UI completo (automação UIA/SendInput) e a correção de dois
  defeitos encontrados por ele (diálogo duplo `Ctrl+W`, indicador de foco).
- Versão atual: **1.0.23.0** (dev, instalada na máquina). A release `v1.0.15`
  foi publicada no GitHub em 08/12 com assets x86/x64/ARM64,
  `SlinkyNotes-Release.cer` e `Install-SlinkyNotes.ps1`; `v1.0.14` foi um build
  intermediário não publicado; `v1.0.16`–`v1.0.21` ainda sem release —
  atualizar RELEASE-NOTES.md antes de criar a tag. A tag `v1.0.6` ficou fixada no commit
  `6207625`, anterior às melhorias de 10/11; mover tag publicada não é opção, por
  isso as versões avançam sem mover tags.
- **Leak de memória CORRIGIDO (11/12, `docs/correcoes/FIX-LEAK-MEMORIA-2026-12-11.md`)**:
  abrir/fechar aba com arquivo retinha ~105–123 MB para sempre (x:Bind inscrevia
  cada `NotePage` no singleton `ThemeService` + 2 lambdas de `PropertyChanged` no
  MainWindow sem unsubscribe). Fix: `NotePage.ReleaseForClose()` (StopTracking +
  limpar editor), handlers nomeados com `-=` no `RemoveTab`, `Note.StopAutosave()`,
  `GC.Collect` não-bloqueante para docs >5 MB. Gerenciado ocioso pós-ciclos:
  62–82 MB → **1,4 MB**; residual nativo é platô (não linear). **Armadilha de
  build**: pacote gerado após XamlCompiler falhar crasha no startup
  (`0xc000027b`, offset `0x39dce5`) — sempre rebuild `--no-incremental` depois de
  qualquer falha do XamlCompiler. Dumps do WER em `%LOCALAPPDATA%\CrashDumps`
  (inclui o crash do usuário das 12:54; analisar com WinDbg na Fase 4).
- **Snap/maximizar pela barra de título (24/12, `docs/correcoes/JANELA-SNAP-MAXIMIZAR-2026-12-24.md`)**:
  arrastar a janela ao topo/bordas deixava o frame maximizado/snapado mas o conteúdo
  XAML no tamanho antigo (faixa preta ao redor, texto cortado). Causa: bug do
  Windows App SDK 1.8.1 com `TitleBar.IconSource` (#10374; `CompositionIsland.StateChanged`
  não disparava no Aero Snap), corrigido no 1.8.5. Pacotes granulares subiram para o
  conjunto alinhado 1.8.12 (`WinUI 1.8.260803003`, `Runtime 1.8.260921001`,
  `DWrite 1.8.25122902`, `Foundation 1.8.260803002` na projeção AppLifecycle);
  não rebaixar para <1.8.5. Regressão em `Tests/automation/window-snap.ps1`
  (topo/esquerda/direita via arrasto real; o conteúdo precisa acompanhar o frame);
  `tab-hover.ps1` 25/25 PASS pós-bump.
- **Correções de uso (08/12, `docs/correcoes/FIXES-2026-12-08.md`)**: (a) Tab no editor
  insere `\t` (antes movia o foco; Shift+Tab continua saindo); (b) ativação
  externa com a janela minimizada usa `RestoreAndActivate` (presenter + Win32
  `IsIconic`/`SW_RESTORE`/`SetForegroundWindow`); (c) a associação de arquivos foi
  ampliada para os principais tipos de texto/configuração/código (`.json`, `.md`,
  `.xml`, `.yaml`, `.ps1`, `.js`, `.cs`, `.sql`, etc.). Limitações registradas:
  o MakeAppx rejeita `.bat`/`.cmd` e o verbo **Editar** do Windows continua
  apontando para o Notepad; `UserChoice` não pode ser automatizado.
- **Plano de otimização (`docs/TODO.md`, 11/12)**: Fases 1–3 concluídas —
  baseline/profiling (`DESEMPENHO-PROFILING-2026-12-10.md`), análise estática
  (`ANALISE-ESTATICA-2026-12-11.md`: 0 warnings, 0 pacotes vulneráveis, 386/386
  testes) e profiling de memória (`PROFILING-MEMORIA-2026-12-11.md`).
  **Leak confirmado** (Fase 3): cada abrir/fechar de aba com arquivo retém
  ~105–123 MB (string UTF-16 + visual tree WinRT) porque `Note.PropertyChanged`
  nunca é removido (`MainWindow.xaml.cs:529/555` + x:Bind em `NotePage.g.cs`);
  abas em branco não disparam. Correção aplicada na Fase 5 (F1–F3,
  `docs/correcoes/FIX-LEAK-MEMORIA-2026-12-11.md`): `NotePage.ReleaseForClose()`,
  handlers nomeados com `-=` no `RemoveTab`, `Note.StopAutosave()`,
  `GC.Collect` não-bloqueante para docs >5 MB. Gerenciado ocioso pós-ciclos:
  62–82 MB → **1,4 MB**; residual nativo é platô (não linear). Harness de ciclos
  em `%TEMP%\opencode\slinkynotes-mem\scripts\` (ativação por arquivo + UIA Invoke,
  sem foco; reusar na Fase 5 como critério de aceite).
  Achados de estática para a Fase 5: A1 `Paste()` async void (crash via
  clipboard), A2 49 violações de formatação em 2 arquivos, A3 `.editorconfig`
  ausente — **todos corrigidos na Fase 5** (commit `af9d62a`): `Paste()` virou
  `async Task` com `try/catch`, 49 violações zeradas via `dotnet format`,
  `.editorconfig` adicionado. Crash 0xc000027b observado às 12:54 sem crash.log
  (não reproduzido — fuzz na Fase 4).
- **Tema: pincéis estáveis (20/11, `docs/correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md`)**:
  causa raiz dos bugs de cor (hover do "X" preso, "+" com paleta velha, transições
  no mesmo grupo claro/escuro) era `ThemeService.Apply` criar pincéis novos a cada
  troca — os `{ThemeResource}` dos templates ficam órfãos sem mudança de
  `ActualTheme`. Agora 4 pincéis estáveis apenas mutam `Color`. Removidos:
  re-aplicação dos 117 recursos por troca, truque `RequestedTheme` (TabView/tabItems),
  `ThemeTabStateHub`/`ThemeTabState`. **O "x" da aba selecionada** usa
  `TabViewItemHeaderSelectedCloseButtonBackground` → papel Selection (ver bullet
  do redesenho das abas, 18/12).
  Validação = **matriz 5×5 de transições** em `Tests/automation/tab-hover.ps1`
  (25/25 PASS com hovers reais, pós-leave do "X", resíduo do tema anterior e
  azul-sistema) — os testes headless de paleta/contraste NÃO cobrem este risco;
  rodar a matriz após qualquer bump do WindowsAppSDK. **Armadilha de automação**:
  WinUI 3 consome WM_POINTER — `SetCursorPos` NÃO dispara hover (usar
  `mouse_event`/SendInput ABSOLUTE em passos); estados de hover com janela inativa
  pintam cores erradas; geometria sempre via UIA `BoundingRectangle` (a janela se
  move entre rodadas e coordenadas fixas medem lugar errado).
- **Abas redesenhadas: seleção × hover × "x" × foco (18/12, `docs/correcoes/TEMA-ABAS-SELECAO-2026-12-18.md`)**:
  pill de 4 cantos (`CornerRadius=8`, margem `2,0,2,4`, `MinHeight=36`) e título
  centralizado; **hierarquia de cores ControlHover > Hover > Selection** (papéis
  separados; hover não é mais `Background`), com o hover do "x" e do "+" no papel
  mais claro; "+" com `TabViewItemAddButtonContainerPadding=3,0,0,8` alinhado ao
  centro do "x"; trocar de aba foca o editor (o TabView reanexa o conteúdo,
  `Loaded` dispara de novo + foco agendado no `SelectionChanged`). O strip tem
  `ItemContainerTransitions` zeradas (sem animação de entrada de aba; latência
  em `docs/desempenho/LATENCIA-ABA-2026-12-18.md`). Evidência:
  416 testes headless, diagonais + sweep da matriz em `tab-hover.ps1` e
  `tab-focus.ps1`.
- **Auditoria da single-instancing (17/11, `docs/auditorias/QA-2026-11-17.md`)**: 7 achados
  corrigidos (redirect com timeout+fallback, fila drenada no startup, GUID na
  chave, seleção múltipla, token exato, mutex na fila, **arquivo de 0 bytes
  abre**). Bateria: smoke-e2e reescrito como **orquestrador + powershell filho**
  (`e2e-child.ps1`) — o client UIA do processo que executa `Stop-Process` fica
  amarrado à janela morta e nunca mais lê as janelas recriadas (valor vazio,
  0 edits) — leituras de UIA pós-kill SEMPRE em powershell filho novo; asserts
  de recovery por DISCO (snapshot contém o texto) + foto visual.
- **Dependabot major bump do DWrite REJEITADO (18/11)**: `Microsoft.WindowsAppSDK.DWrite`
  2.6.5 é incompatível com o Runtime 1.8 — a CI bloqueia (`Runtime expected
  version 1.8.25090401`). Os pacotes granulares devem ficar na MESMA linha
  (WinUI/Runtime/DWrite 1.8.x); recusar major bumps isolados de componentes
  (o bump do DWrite só se reconsidera com a linha 2.x do Runtime adotada).
- **Single-instancing (17/11)**: arquivos abertos pelo shell concentram em abas
  na janela principal viva (`AppInstance.GetInstances()` + chave `principal-{pid}`
  + fila em LocalSettings); **Nova janela** usa `--new-window` (argv —
  `args.Arguments` da WinUI vem VAZIO em launches por Process.Start do exe).
  Chave fixa órfã fazia o app sair sem abrir (0 processos, sem crash.log).
  `docs/correcoes/JANELA-UNICA-ABAS-2026-11-17.md`; E2E `Tests/automation/single-instance.ps1`.
- **Tooltip de acelerador suprimida (11/11)**: os aceleradores globais vivem no
  Grid raiz; com `KeyboardAcceleratorPlacementMode` padrão, o hover sobre áreas
  nuas (barra de título) exibia "Ctrl+N" flutuando. Fix = `Hidden` no RootGrid;
  E2E em `Tests/automation/accelerators.ps1` (detalhe: a tooltip NÃO é elemento
  UIA ToolTip e sai quase toda acima do topo da janela — detectar por pixel-diff
  de captura com margem). `docs/correcoes/ATALHOS-TOOLTIP-2026-11-11.md`.
- **Associação de arquivos `.txt` FUNCIONANDO** (10/11): causa raiz do bloqueio
  anterior não era o empacotador — o contêiner sob `<Application>` precisa ser
  `<Extensions>` do namespace foundation (`uap:Extensions` não existe nesse nível,
  C00CE014) e o arquivo chega via `FileActivatedEventArgs` (AppLifecycle), não via
  argv. Correção + evidência E2E: `docs/correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md`. Os
  pacotes granulares não projetam o AppLifecycle — há uma `<Reference>` direta a
  `Microsoft.Windows.AppLifecycle.Projection.dll` no csproj (sincronizar versão
  com os pacotes ao atualizar).
- **Tema sincroniza entre instâncias** (10/11): `LocalSettings` é compartilhado por
  pacote; cada janela re-lê no `Activated` (`ThemeSync.Resolve`, puro e testado).
- **Release notes**: fonte única em [`RELEASE-NOTES.md`](RELEASE-NOTES.md) — atualize a
  seção da nova release ANTES de criar a tag (`release.yml` monta o `body` via
  `GITHUB_OUTPUT` — o `body_path` da action v3 é ignorado). Para editar o corpo de uma release já publicada é preciso token com
  escopo `repo` (a credencial do git local não tem — tentativa de 29/10 falhou com 404).
- Decisões de comportamento fechadas no §15 da auditoria (undo/`IsDirty`, arquivo
  alterado externamente, Windows-1252, janelas/processos) e **recuperação
  reconectada ao arquivo original** (tokens FAL nos snapshots).
- O `.csproj` usa **referências granulares do Windows App SDK** (WinUI + Runtime +
  DWrite), sem AI/ML/Widgets — não voltar ao metapacote (~40 MB de payload não
  usado). Fundamento e números: `docs/desempenho/DESEMPENHO-E-TAMANHO.md`.
- Linha de base de desempenho (máquina local): CPU ociosa 0%, Private Working Set
  ~51–67 MB conforme sessão (piso do WinUI 3 medido: 44,7 MB com app vazio),
  partida aquecida ~0,4 s até janela / ~0,65 s até editor; 204 MB instalados
  (self-contained).
- Pacote instalado nesta máquina:
  `46cebc95-b2f1-4e6a-819f-0227204d1c62_1.0.23.0_x64__1xsa4dc8b90qj`
  (publisher `CN=Alessandro`, assinatura Developer). O AUMID da seção anterior
  corresponde a essa família.
- Histórico e causas raiz dos erros de instalação: `docs/INSTALACAO-MSIX.md`.

## Regras e convenções

- **COMMIT SEMPRE, SEM PEDIR (regra permanente do Alessandro, 12/12/2026)**:
  ao concluir qualquer tarefa/alteração, commitar todo o trabalho imediatamente,
  sem perguntar antes — mesmo que o pedido não tenha mencionado commit.
  **Push é a única exceção**: nunca fazer `git push` sem autorização explícita.
- Commits em inglês no formato conventional (`fix:`, `test:`, `chore:`, `docs:`,
  `ci:`), um grupo funcional por commit.
- Documentação em PT-BR. Um item do checklist só é marcado com evidência (código,
  teste aprovado ou registro de smoke com data).
- Produção permanece **sem trimming** (sessão/recovery usam `System.Text.Json`
  reflexivo); build trimmed existe só como diagnóstico na CI.
- Nunca commitar `.cer`/`.pfx` (cobertos pelo `.gitignore`); a CI gera certificado
  efêmero por execução.
- Ao trocar de tema/paleta, rodar os testes de contraste — AA é requisito.

## Documentação de referência

A documentação vive em `docs/` organizada por categoria: ativos/operacionais na
raiz (`TODO.md`, `PENDENCIAS.md`, `INSTALACAO-MSIX.md`, `SMOKE-UI.md`),
`desempenho/`, `auditorias/`, `correcoes/` e registros históricos em
`arquivados/` — índice completo em [`docs/README.md`](docs/README.md). Evidências
visuais ficam em `docs/smoke-fotos/` (paths estáveis, não mover).

| Arquivo | Conteúdo |
|---|---|
| [`docs/auditorias/AUDITORIA-ARQUITETURA-E-PLANO.md`](docs/auditorias/AUDITORIA-ARQUITETURA-E-PLANO.md) | Auditoria completa da arquitetura e plano original |
| [`docs/arquivados/PLANO-CORRECOES-E-CHECKLIST.md`](docs/arquivados/PLANO-CORRECOES-E-CHECKLIST.md) | Checklist de execução com evidências por item |
| [`docs/INSTALACAO-MSIX.md`](docs/INSTALACAO-MSIX.md) | Erros de MSIX: causas raiz, evidências e receita de instalação verificada |
| [`docs/CONVENCAO-NOMES.md`](docs/CONVENCAO-NOMES.md) | Checklist completo de uniformidade para renomeação/rebranding de projetos |
| [`docs/SMOKE-UI.md`](docs/SMOKE-UI.md) | Roteiro de smoke test visual a executar no app instalado |
| [`docs/arquivados/SMOKE-TESTES-2026-10-22.md`](docs/arquivados/SMOKE-TESTES-2026-10-22.md) | Registro da tentativa de 22/10 e dos bloqueios da época |
| [`docs/arquivados/SMOKE-TESTES-2026-10-28.md`](docs/arquivados/SMOKE-TESTES-2026-10-28.md) | Registro de 28–29/10: testes, build, MSIX, instalação e lançamento |
| [`docs/arquivados/VISTORIA-2026-11-19.md`](docs/arquivados/VISTORIA-2026-11-19.md) | Vistoria técnica da janela Codex → GLM (19–20/11) |
| [`docs/desempenho/DESEMPENHO-E-TAMANHO.md`](docs/desempenho/DESEMPENHO-E-TAMANHO.md) | Medições de CPU/RAM/partida/tamanho, experimentos (FDD, GC) e decisões |
| [`docs/desempenho/DESEMPENHO-PROFILING-2026-12-10.md`](docs/desempenho/DESEMPENHO-PROFILING-2026-12-10.md) | Profiling em runtime: abertura/digitação/busca/autosave, evidências (traces, counters) e recomendações P0–P3 |
| [`docs/desempenho/ANALISE-ESTATICA-2026-12-11.md`](docs/desempenho/ANALISE-ESTATICA-2026-12-11.md) | Análise estática (Fase 2 do TODO): 0 warnings, 0 pacotes vulneráveis; `Paste()` async void e 49 violações de formatação |
| [`docs/desempenho/PROFILING-MEMORIA-2026-12-11.md`](docs/desempenho/PROFILING-MEMORIA-2026-12-11.md) | Profiling de memória (Fase 3 do TODO): **leak confirmado** (~105–123 MB por abrir/fechar aba de 10 MB; raiz = `PropertyChanged` sem unsubscribe; crash 0xc000027b sem crash.log) |
| [`docs/desempenho/TESTES-AVANCADOS-2026-12-12.md`](docs/desempenho/TESTES-AVANCADOS-2026-12-12.md) | Fase 4 do TODO: fuzz headless 252 casos + fuzz E2E 11 cenários |
| [`docs/desempenho/VALIDACAO-POS-OTIMIZACAO-2026-12-12.md`](docs/desempenho/VALIDACAO-POS-OTIMIZACAO-2026-12-12.md) | Fase 6 do TODO: validação pós-otimização, sem regressão de desempenho |
| [`docs/desempenho/LATENCIA-ABA-2026-12-18.md`](docs/desempenho/LATENCIA-ABA-2026-12-18.md) | Criação de aba: transições do strip removidas e latência medida (UIA, seleção lógica, quadros) |
| [`docs/TODO.md`](docs/TODO.md) | Plano de auditoria de otimizações (Fases 1–6) com progresso por fase |
| [`docs/auditorias/QA-2026-10-30.md`](docs/auditorias/QA-2026-10-30.md) | QA profundo: codificações, arquivos grandes (limites), stress, integridade de dados, segurança |
| [`docs/correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md`](docs/correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md) | Associação `.txt`: causa raiz do C00CE014, rota de ativação por arquivo e evidência E2E |
| [`docs/correcoes/FIXES-2026-12-08.md`](docs/correcoes/FIXES-2026-12-08.md) | Correções de uso: Tab, restauração de janela minimizada e associação de tipos de texto; limitações de `.bat`/`.cmd` e do verbo Editar |
| [`docs/correcoes/FIX-LEAK-MEMORIA-2026-12-11.md`](docs/correcoes/FIX-LEAK-MEMORIA-2026-12-11.md) | Correção do vazamento de memória: causa raiz (x:Bind no singleton + handlers sem unsubscribe), antes/depois do harness e armadilha de build do XamlCompiler |
| [`docs/PENDENCIAS.md`](docs/PENDENCIAS.md) | Pendências conhecidas: item “Editar com SlinkyNotes” no menu de contexto e associação de `.bat`/`.cmd` |
| [`docs/correcoes/JANELA-UNICA-ABAS-2026-11-17.md`](docs/correcoes/JANELA-UNICA-ABAS-2026-11-17.md) | Single-instancing com abas: design, armadilhas (argv vazio, chave órfã) e evidência E2E |
| [`docs/correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md`](docs/correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md) | Tema: causa raiz (pincéis trocados vs `{ThemeResource}`), pincéis estáveis, matriz 5×5 de transições e limitações |
| [`docs/correcoes/TEMA-ABAS-SELECAO-2026-12-18.md`](docs/correcoes/TEMA-ABAS-SELECAO-2026-12-18.md) | Abas: pill de 4 cantos, Selection mais escura que Hover, hover do "x" visível, "+" alinhado, foco ao trocar de aba |
| [`docs/auditorias/QA-2026-11-17.md`](docs/auditorias/QA-2026-11-17.md) | Auditoria da single-instancing: 7 achados corrigidos + bateria completa (byte a byte) |
| [`docs/auditorias/RACE-AUDIT-2026-10-30.md`](docs/auditorias/RACE-AUDIT-2026-10-30.md) | Auditoria de corridas: R1/R2 (snapshot ressuscitado), R5 (tmp órfão) |
| [`docs/auditorias/REVISAO-AUDITORIA-CLAUDE-2026-10-30.md`](docs/auditorias/REVISAO-AUDITORIA-CLAUDE-2026-10-30.md) | Revisão cruzada de auditoria externa: achados M/H corrigidos |
| [`docs/auditorias/AUDITORIA-CERTIFICADOS-2026-11-02.md`](docs/auditorias/AUDITORIA-CERTIFICADOS-2026-11-02.md) | Certificados: decisões, stores, rejeição de major bump isolado |
| [`docs/correcoes/ATALHOS-TOOLTIP-2026-11-11.md`](docs/correcoes/ATALHOS-TOOLTIP-2026-11-11.md) | Tooltip "Ctrl+N" flutuante: causa raiz e correção |
