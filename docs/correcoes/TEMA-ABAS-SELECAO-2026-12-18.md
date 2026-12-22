# Abas: seleção × hover × "x" × foco (18/12/2026)

Redesenho do cabeçalho de aba do SlinkyNotes: pill arredondado com folga da área de
escrita, cor de seleção constante e distinta do hover, hover visível no "x" de
qualquer aba, "+" alinhado ao "x" e foco no editor ao trocar de aba.

## Design

- **Pill de 4 cantos**: `NoteTabItemStyle` (App.xaml) substitui o template do
  `TabViewItem` — `CornerRadius=8` e `LayoutRoot Margin="2,0,2,4"` (2 px entre
  abas, 4 px entre a aba e a área de escrita). `MinHeight=36` mantém o pill
  visível em 32 px (UIA mede `236x32` por aba). O `SelectedBackgroundPath` e as
  linhas decorativas que colavam a aba selecionada ao editor ficaram
  `x:Load="False"`/`Collapsed` (partes nomeadas preservadas para o code-behind).
- **Título centralizado**: o `ContentPresenter` do header usa
  `VerticalAlignment/VerticalContentAlignment=Center` (o `AddNoteTab` define
  `VerticalContentAlignment=Stretch` para a página, que o template padrão
  propagava ao header).
- **Sem "flash" de hover na aba ativa**: os estados `PointerOverSelected` e
  `PressedSelected` mantêm a mesma cor de `Selected`.

## Cores

A regra pedida é uma hierarquia de claridade **ControlHover > Hover > Selection**
(o hover do "x"/"+" é o mais claro; a aba selecionada, o mais escuro). Para isso
o hover deixou de reutilizar `Background` (o fundo do app) e virou papel próprio,
com um terceiro papel para os botões:

| Tema | "x"/"+" hover | Hover da aba | Seleção |
|---|---|---|---|
| Claro padrão | `#FFFFFF` | `#E8E8E8` | `#C8C8C8` |
| Claro amarelado | `#FEFBF2` | `#F4ECD8` | `#D7C4A2` |
| Escuro padrão | `#5F5F5F` | `#404040` | `#1E1E1E` |
| Escuro azulado | `#3E6E90` | `#26506D` | `#10263B` |
| Escuro drácula | `#8A84A8` | `#5C567A` | `#282A36` |

Garantias cobertas por teste headless (`Tests/ThemePaletteTests.cs`,
`Tests/ContrastCalculatorTests.cs`):

- `ControlHover_IsLighterThanHover_WhichIsLighterThanSelection` — luminância
  relativa WCAG estritamente ordenada em todos os temas, com as três cores
  diferentes entre si;
- texto `Foreground` com AA (≥ 4,5:1) sobre `Hover` E sobre `Selection`, e o
  ícone do "x"/"+" com ≥ 3:1 sobre `ControlHover`;
- `ControlHover` visivelmente distinto (delta de canal ≥ 8) de `Hover` e de
  `Selection`, e `Hover`/`Selection` distintos de `Surface`.

## Hover do "x" e do "+"

Os dois botões compartilham o papel `ControlHover`, o mais claro da hierarquia.
Assim o hover do "x" aparece em qualquer aba, inclusive nas não selecionadas
(antes o `x` de aba não selecionada usava a mesma cor do header e ficava
invisível), e some quando o mouse sai. O `+` usa a mesma cor no hover.

## Alinhamento do "+"

Com a margem inferior de 4 px nas abas, o `+` padrão (container com padding
`3,0,0,3`) ficava 5 px abaixo do centro do "x". `TabViewItemAddButtonContainerPadding`
foi sobrescrito para `3,0,0,8` em App.xaml; a automação valida
`|centroY(+) − centroY(aba)| ≤ 2`.

## Foco ao trocar de aba

O `TabView` desanexa o conteúdo de uma aba ao deselectar e reanexa ao
selecionar, então `NotePage.Loaded` dispara a cada troca (o handler não se
desinscreve mais) e foca o editor. `NotesTabView_SelectionChanged` também agenda
um foco em prioridade baixa pelo `DispatcherQueue`, cobrindo o clique no
cabeçalho que ainda pode tomar o foco no release. O caret é preservado
(`FocusState.Programmatic`), e a barra de busca aberta impede o roubo de foco.

## Armadilhas

- Não reutilizar `Background` como hover: mudar o hover mudaria o fundo do app
  inteiro (foi o motivo do papel `Hover` separado).
- Estilos internos do `generic.xaml` (ex.: `TabViewCloseButtonStyle`) não são
  resolvíveis por chave a partir do XAML do app: o "x" usa a réplica local
  `NoteTabCloseButtonStyle`.
- `SetCursorPos` não dispara hover no WinUI 3 (WM_POINTER): a automação usa
  `mouse_event` ABSOLUTE em passos, com a janela em foreground.
- O snapshot de recovery pode ser gravado no exit do processo em corrida com a
  limpeza do script: `tab-hover.ps1` espera o processo morrer antes de limpar e
  envia Esc após abrir, fechando o diálogo modal se ele aparecer.

## Evidências (18/12/2026)

- `dotnet test Tests/SlinkyNotes.Tests.csproj -c Release` → **416/416 aprovados**.
- MSIX x64 assinado gerado e instalado; app abre e permanece rodando.
- `Tests/automation/tab-hover.ps1` diagonais dos 5 temas → **TODAS PASS**.
  Medidos (hover / seleção / "x" hover, com o delta sobre o header): claro padrão
  `232,232,232` / `200,200,200` / `255,255,255` (23 e 55); claro amarelado
  `244,236,216` / `215,196,162` / `254,251,242` (26 e 80); escuro padrão
  `64,64,64` / `30,30,30` / `95,95,95` (31 e 65); escuro azulado `38,80,109` /
  `16,38,59` / `62,110,144` (35 e 85); escuro drácula `92,86,122` / `40,42,54` /
  `138,132,168` (46 e 114). O "+" no hover mede o mesmo `ControlHover` do tema.
- Sweep `SO_TEMA=DarkDefault` (todas as origens → escuro padrão) → **5/5 PASS**,
  0 px de azul-sistema, resíduo máximo 75 px (limite 300).
- `Tests/automation/tab-focus.ps1` → **PASS**: digitar logo após clicar no
  cabeçalho cai no editor; texto isolado por aba (`abc` na aba 2, `xyz` na aba 1,
  revisita à aba 2 lê `abc`).
