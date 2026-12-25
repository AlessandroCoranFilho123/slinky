# Release notes — Slinky Notes

Este arquivo é a fonte única das notas de release. O workflow `release.yml` o usa
como `body` via `GITHUB_OUTPUT` (action `softprops/action-gh-release@v3` — veja
`.github/workflows/release.yml`, steps "Ler release notes curadas" e "Publicar
release"). **Atualize a seção da nova release aqui antes de criar a tag.**
O `body_path` da action v2 foi ignorado nas releases v1.0.4/v1.0.5 (corpo
publicado vazio) — este caminho via GITHUB_OUTPUT evita o problema.
`generate_release_notes: false` de propósito: na v2 ele também substituía o
corpo curado pelo changelog automático (observado em v1.0.4).

## v1.0.23

**Correções**

- **Aero Snap e maximizar pela barra de título**: arrastar a janela para o topo
  ou para as bordas laterais agora redimensiona o conteúdo junto com a janela.
  Antes, com a barra de título customizada e ícone, o frame maximizava/snapava
  mas o texto ficava no tamanho anterior, com faixa preta ao redor e conteúdo
  cortado (bug do Windows App SDK 1.8.1, corrigido no 1.8.5; pacotes atualizados
  para a linha 1.8.12).
- **Linha/coluna na barra de status**: clicar em outra linha ou mover o cursor
  sem alterar o texto agora atualiza a posição exibida; antes ela podia ficar
  desatualizada.

## v1.0.21

**Nome de exibição com espaço**

- A aplicação passa a se exibir como **Slinky Notes** na janela, no manifest, no menu Iniciar e no site. Diretório, projetos, namespaces e executável continuam `SlinkyNotes`.

## v1.0.20

**Novo ícone do aplicativo**

- Ícone atualizado em todos os assets do pacote: tiles, logos, splash e `.ico` multi-tamanho para a barra de tarefas e a barra de título.
- Fonte única em `SlinkyNotes/Assets/AppIcon.png`.

## v1.0.19

**Renomeação para Slinky Notes**

- Projeto, app, executáveis, namespaces, scripts e assets passam a usar `SlinkyNotes` nos identificadores e **Slinky Notes** como nome de exibição.
- A identidade do pacote MSIX (GUID) foi mantida: a atualização substitui a instalação existente e preserva sessões, arquivos recentes e recovery.
- Novos assets de release: `SlinkyNotes-Release.cer` e `Install-SlinkyNotes.ps1`.

## v1.0.16

**Abas redesenhadas**

- **Novo visual das abas**: cantos arredondados nos quatro lados com folga entre
  as abas e a área de escrita, título centralizado e aba ativa com cor própria
  (constante mesmo sob o mouse).
- **Cores padronizadas por tema**: hover da aba, seleção e hover do "x"/"+" são
  três cores distintas com hierarquia fixa — hover do "x"/"+" mais claro que o
  hover da aba, que por sua vez é mais claro que a aba selecionada.
- **Hover do "x" em qualquer aba**: o fechar acende mesmo em abas não
  selecionadas (dá para fechar sem trocar para elas).
- **Trocar de aba foca o editor**: digitar logo após clicar no cabeçalho cai no
  texto, sem clique extra.
- **"+" alinhado ao "x"** e **criação de aba sem animação de entrada** (transições
  do strip removidas; aba pintada em menos de 80 ms).

**Correções de robustez e higiene (Fase 5 da otimização)**

- **Colagem (Paste) não trava mais o app**: `NotePage.Paste()` passou de
  `async void` para `async Task` com `try/catch`. O clipboard é recurso
  compartilhado e best-effort — exceções nele não vão mais para o
  `App_UnhandledException` (crash.log + diálogo de erro).
- **Formatação de código padronizada**: 49 violações de whitespace zeradas via
  `dotnet format` em `TextFileCodec.cs` e `App.xaml.cs`.
- **`.editorconfig` adicionado** na raiz: indentação de 4 espaços, namespace
  file-scoped, CRLF, regras de estilo C#. Gate `dotnet format
  --verify-no-changes` está pronto para ser adicionado à CI.
- **Pacotes de teste atualizados**: `Microsoft.NET.Test.Sdk` 18.12 → 18.13,
  `xunit.runner.visualstudio` 4.0.1 → 4.0.2.

**Validação pós-otimização (Fase 6)**

- Benchmarks da Fase 1 repetidos: sem regressão de desempenho.
- 416 testes headless aprovados (eram 356; +30 na Fase 6: paleta de cores exata,
  caminhos com aspas, fallback Windows-1252, `EncoderFallbackException`
  específico, entradas inválidas de codec, `NotePage` e `Note` em UI; +30 nas
  abas: hierarquia ControlHover > Hover > Selection, contraste de texto e ícone,
  distinção visual das cores).
- Build Release x64: 0 avisos, 0 erros; 0 pacotes vulneráveis.

## v1.0.15

**Correções de uso**

- **Tab insere indentação limpa**: o caractere de tabulação não fica mais
  selecionado após cada Tab; o cursor avança para logo depois da indentação.
- Manutenção: limpeza do registro antigo de "Abrir com" (`.exe` avulso e entrada
  duplicada por AUMID) em `scripts/Remove-StaleSlinkyNotesOpenWith.ps1`.

## v1.0.14

**Correções de uso**

- **Tab no editor indenta**: Tab insere uma tabulação no texto em vez de mover o
  foco para outro controle. Shift+Tab continua saindo do editor.
- **Abrir arquivo restaura a janela minimizada**: uma ativação externa com o
  Slinky Notes minimizado agora desminimiza e traz a janela para frente.
- **Associação de arquivos ampliada**: além de `.txt`, o Slinky Notes passa a ser
  oferecido em "Abrir com" para os principais tipos de texto, configuração e
  código (`.json`, `.md`, `.xml`, `.yaml`, `.ps1`, `.js`, `.cs`, `.sql`, etc.).
- **Limitações do Windows**: `.bat`/`.cmd` não podem ser associados por pacotes
  MSIX, e o verbo "Editar" do Explorer continua apontando para o Notepad; o
  aplicativo padrão (`UserChoice`) é escolha do usuário nas Configurações.

## v1.0.13

**Correção**

- **Abrir um arquivo pelo Explorer não cria mais a aba vazia "Sem título"**: o
  app inicia direto com a aba do documento quando um arquivo é passado na
  ativação (duplo clique/"Abrir com", incluindo seleção múltipla). A aba vazia
  só existe quando nada é passado na ativação — e ela ainda cobre o caso de um
  arquivo pendente que não conseguiu abrir, para a janela nunca ficar sem abas.

## v1.0.12

**Correção de tema — redesign dos pincéis (causa raiz)**

- **Troca de tema confiável em qualquer ordem**: os 4 pincéis da paleta
  (Background/Foreground/Surface/Accent) agora são instâncias estáveis cujo
  `Color` é mutado a cada troca. Antes, cada troca criava pincéis novos e as
  referências `{ThemeResource}` já resolvidas nos templates ficavam órfãs do
  pincel antigo — por isso transições dentro do mesmo grupo claro/escuro
  (Dracula→Azulado, Padrão→Dracula, Padrão→Amarelado) não repintavam abas,
  botão "+" e estados de hover.
- **Hover do "X" não fica mais preso** após trocar de tema: a re-aplicação de
  recursos e o truque `RequestedTheme` por aba desincronizavam os visual states
  dos templates. A matriz de automação agora valida as 25 transições (5×5) e o
  estado do botão fechar depois de o mouse sair.
- **O "x" da aba selecionada não fica mais com a caixa de hover permanente**: os
  estados Selected/PointerOverSelected/PressedSelected do template pintam o close
  button com `TabViewItemHeaderSelectedCloseButtonBackground`, enquanto o header
  mantém a cor normal (o visual de selecionada vem do "pill", não do fundo) —
  mapear essa chave para a cor de hover deixava o "x" sempre "ativo". Agora ela
  acompanha o fundo do header; a cor de hover só aparece com o mouse sobre o "x"
  e some quando o mouse sai.
- **Remoções**: re-aplicação dos 117 recursos de cor a cada troca, truque
  `RequestedTheme Default→tema` (no TabView e por aba), ThemeTabStateHub e o
  texto "Todas as abas e janelas abertas atualizam na hora" da janela de tema.

## v1.0.11

**Robustez (auditoria byte a byte da single-instancing)**

- **Falha no redirect não deixa mais o app zumbi**: se a janela principal morrer
  ou travar entre o check e o redirecionamento, a nova instância assume a janela
  e abre o documento (antes: `WaitOne` sem timeout podia travar para sempre);
  timeout de 10 s no redirect.
- **Nada se perde na fila**: pendências de instâncias que falharam no redirect
  são drenadas e abertas pelo próximo launch (antes eram descartadas).
- **Seleção múltipla no Explorer**: "Abrir com" com vários arquivos abre todos
  como abas (antes só o primeiro).
- **Token exato para `--new-window`**: um arquivo cujo nome contenha o texto
  não dispara mais o flag; argv validado por token (a WinUI devolve
  `Arguments` vazio em launches por `Process.Start` — fonte confiável é
  `GetCommandLineArgs`).
- **Fila protegida por mutex nomeado**: duplo-cliques quase simultâneos não
  perdem mais itens na leitura-merge-escrita do LocalSettings.
- Chaves de instância com GUID — imunes a PIDs reciclados e chaves órfãs.

**Correção**

- **Arquivo de 0 bytes abre normalmente** (antes: "Não foi possível abrir o
  arquivo" — `CopyToByteArray` devolve null para arquivo vazio).
- **Hover das abas sem flash azul** no modo escuro: estados de hover/pressed dos
  recursos não sobrescritos do TabViewItem resolviam para cores de accent do
  sistema — agora todos os estados (header, close button, botão "+", presenter)
  usam a paleta do tema ativo.

## v1.0.10

**Correções**

- **Abrir vários arquivos concentra em uma janela**: duplo clique/"Abrir com" em
  diferentes `.txt` agora abre cada documento como **aba na janela já aberta**
  em vez de criar uma janela nova por arquivo (single-instancing com
  redirecionamento via AppLifecycle). **Nova janela** (menu Arquivo) continua
  funcionando e criando janelas de propósito
  (`docs/correcoes/JANELA-UNICA-ABAS-2026-11-17.md`).

## v1.0.9

**Melhorias**

- **Barra de status em linha própria**: o resumo (Ln/Col, codificação, fim de
  linha) ganhou uma linha dedicada abaixo do editor — antes ele flutuava sobre o
  texto, sobrepondo a última linha/scrollbar e podendo ser cortado na borda.
- **Contagem de caracteres** na barra de status (custo O(1) por tecla; documentos
  acima de 2 MB continuam sem Ln/Col para não escanear o texto por tecla).

## v1.0.8

**Correções**

- O popup "Ctrl+N" que surgia sozinho sobre a interface (e demorava a sumir) não
  existe mais: os atalhos globais são registrados no Grid raiz, e deixar o mouse
  parado sobre uma área sem controles (barra de título, margens) exibia a tooltip
  do acelerador ali. A tooltip foi suprimida (`KeyboardAcceleratorPlacementMode=
  "Hidden"`) sem alterar nenhum atalho. Causa raiz e evidência:
  `docs/correcoes/ATALHOS-TOOLTIP-2026-11-11.md`.

## v1.0.7

**Novidades**

- **Duplo clique no Explorer**: `.txt` se associa ao Slinky Notes na instalação; abrir um
  arquivo do Explorer abre a aba com o documento. A causa raiz do bloqueio anterior
  não era o empacotador — o contêiner sob `<Application>` deve ser `<Extensions>`
  (namespace foundation) e o arquivo chega via `FileActivatedEventArgs`, não via
  linha de comando (`docs/correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md`).
- **Barra de status do editor** (canto inferior direito): posição do caret (Ln/Col),
  codificação e fim de linha do arquivo. Documentos acima de 2 MB mostram só
  codificação/fim de linha para não custar O(n) por tecla.
- **Tema sincronizado entre instâncias**: trocar o tema numa janela aplica nas
  outras ao ativá-las (as instâncias compartilham a mesma configuração de pacote —
  re-leitura no foco, sem IPC).

**Notas**

- Limpeza de temporários órfãos (F-12) passa a comparar idade em UTC
  (`GetLastWriteTimeUtc`), eliminando divergência entre máquina e runner de CI.
- Correção na CI: o projeto de testes de integração agora tem restore próprio
  (o passo rodava com `--no-restore` sem restore e falhava no runner).

## v1.0.6

**Novidades**

- **Refazer (Ctrl+Y)** no menu Editar.
- **Abrir arquivos por linha de comando**: `SlinkyNotes.exe "caminho\arquivo.txt"` abre o
  documento na janela (com foco na aba se já estiver aberto).
- **Drag & drop**: arraste um arquivo para a janela para abri-lo em nova aba.
- **Título da janela** acompanha a aba ativa (nome do arquivo + marcador de não salvo).
- Editor sem correção automática/previsão: um editor de texto não reescreve o
  texto do usuário silenciosamente.
- `crash.log` rotaciona automaticamente acima de 512 KB (`crash-prev.log`).
- Dependabot semanal para NuGet e GitHub Actions.

**Notas**

- A associação de arquivos por duplo clique (abrir .txt do Explorer) ainda não
  funcionava nesta versão; a investigação concluída na v1.0.7 mostrou que a
  hipótese do empacotador descartar extensões `uap:` estava errada
  (`docs/correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md`).

## v1.0.5

**Migração de runtime**

- **.NET 10** em todos os projetos (app, testes headless e de integração) e na CI —
  feito antes do fim do suporte do .NET 8 (10/11/2026). O pacote self-contained
  agora embarca o runtime .NET 10; Windows App SDK 1.8 permanece.
- `PublishReadyToRun` desligado por padrão no projeto (a decisão de envio já era
  non-R2R; com .NET 10 um build R2R sem RID explícito falha no local).

**Confiabilidade (auditoria de concorrência)**

- **Corrida R1/R2**: um autosave em voo podia ressuscitar o snapshot de recovery
  depois de o usuário salvar/fechar/excluir a nota — o próximo launch oferecia
  texto obsoleto como "não salvo". Snapshots agora carregam uma geração e escritas
  obsoletas são recusadas e limpas.
- **Corrida R5**: arquivos temporários órfãos (processo morto no meio de uma
  gravação) agora são removidos no startup.
- Salvar é **atômico** (temporário + replace): um encerramento no meio da gravação
  nunca mais trunca o arquivo.
- Serialização do recovery fora da UI thread (salvar 50 MB: 2–3 min → ~14 s).

**Usabilidade (auditoria externa + QA)**

- "Substituir tudo" preserva o histórico de desfazer (Ctrl+Z volta ao original).
- "Maiúsc/minúsc" visível também no Ctrl+F; Enter/Esc funcionam no campo de substituição.
- Abrir um arquivo já aberto foca a aba existente em vez de duplicar.
- Todos os diálogos seguem o tema ativo; menu de contexto do editor em pt-BR;
  hover dos botões da barra de título com contraste correto em tema claro e escuro.
- "Excluir arquivo" passa pela confirmação de alterações não salvas.
- Recuperação reconectada ao arquivo original (notas voltam vinculadas ao documento).

**Qualidade**

- Novo projeto de testes de integração (`SlinkyNotes.IntegrationTests`): 8 testes
  determinísticos de corrida/sessão/recovery contra pasta de estado real isolada
  (386 testes headless + 8 de integração, todos verdes no .NET 10).
- Auditoria de codificações, arquivos grandes, stress e segurança registrada em
  `docs/auditorias/QA-2026-10-30.md`.

## v1.0.4

- Auditoria de desempenho, memória e tamanho; pacotes granulares do Windows App SDK
  (sem payloads de IA/ML/Widgets, ~6 MB a menos); correção do indicador de foco e do
  diálogo duplo; smoke UI completo automatizado.

## v1.0.3

- Correção do indicador de foco por teclado (era sobrescrito pelos visual states) e
  do diálogo duplo; smoke UI completo (28–29/10) com 20+ cenários validados;
  instalação MSIX com causas raiz documentadas (`docs/INSTALACAO-MSIX.md`).

## v1.0.2

- Instalador de release com assets resolvidos ao lado do script; certificado de
  release instalado nas stores de máquina.

## v1.0.1

- Certificado de release nas stores de máquina (correção de 0x800B0109).

## v1.0.0

- Primeira release pública: editor WinUI 3 com abas, cinco temas com contraste WCAG AA verificado, busca e substituição, impressão e recuperação de conteúdo não salvo.
