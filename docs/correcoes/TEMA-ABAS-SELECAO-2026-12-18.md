# Abas: seleção × hover × "x" × foco (18/12/2026)

Redesenho do cabeçalho de aba do Slinky: pill arredondado com folga da área de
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

A regra pedida é **Selection sempre mais escura que Hover**. Para isso o hover
deixou de reutilizar `Background` (o fundo do app) e virou papel próprio
(`ThemePalette.Hover`), com pincel estável `ThemeService.Hover`.

| Tema | Hover | Seleção |
|---|---|---|
| Claro padrão | `#FFFFFF` (mantido) | `#CCCCCC` — cinza, antes azul `#C2D7E9` |
| Claro amarelado | `#F4ECD8` (mantido) | `#D7C4A2` (mantido) |
| Escuro padrão | `#404040` (cinza mais claro) | `#1E1E1E` (o hover antigo) |
| Escuro azulado | `#26506D` (era a seleção) | `#10263B` (era o hover) |
| Escuro drácula | `#5C567A` (era a seleção) | `#282A36` (era o hover) |

Garantias cobertas por teste headless (`Tests/ThemePaletteTests.cs`,
`Tests/ContrastCalculatorTests.cs`):

- `Selection_IsDarkerThanHover` — luminância relativa WCAG de Selection menor
  que a de Hover em todos os temas;
- texto `Foreground` com AA (≥ 4,5:1) sobre `Hover` E sobre `Selection`;
- `Hover`/`Selection` distintos de `Surface` e entre si.

## Hover do "x"

Uma cor opaca única não consegue contrastar com hover E seleção ao mesmo tempo.
O "x" usa um **overlay translúcido** (`CloseButtonHover`, preto 22% nos temas
claros e branco 22% nos escuros), composto sobre o que estiver atrás. Resultado:
o hover do "x" aparece em qualquer aba, inclusive nas não selecionadas (antes o
`x` de aba não selecionada usava a mesma cor do header e ficava invisível), sem
caixa permanente quando o mouse sai.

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

- `dotnet test Tests/Slinky.Tests.csproj -c Release` → **411/411 aprovados**.
- MSIX x64 assinado gerado e instalado; app abre e permanece rodando.
- `Tests/automation/tab-hover.ps1` diagonais dos 5 temas → **TODAS PASS**.
  Exemplos medidos (hover / seleção / delta do hover do "x"): LightDefault
  `255,255,255` / `204,204,204` / 56 e 45; DarkDefault `64,64,64` /
  `30,30,30` / 42 e 49; DarkBluish `38,80,109` / `16,38,59` / 48 e 52;
  DarkDracula `92,86,122` / `40,42,54` / 37 e 47; LightYellowish
  `244,236,216` / `215,196,162` / 54 e 47.
- Sweep `SO_TEMA=DarkDefault` (todas as origens → escuro padrão) → **5/5 PASS**,
  0 px de azul-sistema, resíduo máximo 7 px (limite 300).
- `Tests/automation/tab-focus.ps1` → **PASS**: digitar logo após clicar no
  cabeçalho cai no editor; texto isolado por aba (`abc` na aba 2, `xyz` na aba 1,
  revisita à aba 2 lê `abc`).
