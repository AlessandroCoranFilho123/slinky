# Janela: snap/maximizar pela barra de título não redimensionava o conteúdo (24/12/2026)

Arrastar a janela pela barra de título até o topo (maximizar por Aero Snap) ou até
as bordas laterais deixava o frame do Windows maximizado/snapado, mas o conteúdo
XAML permanecia no tamanho anterior, colado no canto superior esquerdo, com faixa
preta ao redor e texto cortado/transbordando.

## Causa raiz

Bug do Windows App SDK 1.8.1 na combinação **barra de título customizada**
(`ExtendsContentIntoTitleBar = true` + `SetTitleBar(AppTitleBar)`) com
`TitleBar.IconSource` definido (o SlinkyNotes usa `ImageIconSource`):

- quando o usuário redimensionava a janela arrastando para o topo ou para as bordas
  da tela, o evento `CompositionIsland.StateChanged` não era disparado;
- sem esse evento o conteúdo XAML não era notificado do novo tamanho da janela e
  continuava desenhando no tamanho normal anterior, enquanto o compositor do
  Windows já mostrava o frame maximizado/snapado.

O problema foi corrigido no **Windows App SDK 1.8.5** (`1.8.260209005`), issue
[#10374](https://github.com/microsoft/microsoft-ui-xaml/issues/10374), com a
`RuntimeCompatibilityChange` `InputNonClientPointerSource_PropagateWindowPosChangedMessage`
(“Fixed an issue where CompositionIsland.StateChanged event handlers were not
triggered when the user modified the size of a window by dragging it to the top of
the screen or using the edges of the screen and the window has a non-default
TitleBar with an IconSource set”).

O projeto estava fixado na linha 1.8.1 (`WinUI 1.8.250906003`, `Runtime
1.8.250916003`, `DWrite 1.8.25090401`). Não era necessária nenhuma mudança de código
ou workaround na barra de título — o ícone via `TitleBar.IconSource` foi mantido.

## Correção

Atualização dos pacotes granulares do Windows App SDK para o conjunto alinhado do
metapackage **1.8.12** (`1.8.260921001`), sem major bump:

| Pacote | Antes | Depois |
|---|---|---|
| `Microsoft.WindowsAppSDK.WinUI` | `1.8.250906003` | `1.8.260803003` |
| `Microsoft.WindowsAppSDK.Runtime` | `1.8.250916003` | `1.8.260921001` |
| `Microsoft.WindowsAppSDK.DWrite` | `1.8.25090401` | `1.8.25122902` |
| `Microsoft.WindowsAppSDK.Foundation` (HintPath da projeção AppLifecycle) | `1.8.250906002` | `1.8.260803002` |

As versões de Base/Foundation/InteractiveExperiences/WinUI/DWrite/Runtime resolvidas
no `project.assets.json` são exatamente as fixadas pelo metapackage `1.8.260921001`
(AI/ML/Widgets continuam fora, como antes). A versão do pacote subiu para
**1.0.23.0** para permitir a instalação como update regular do MSIX de
desenvolvimento.

## Evidências (24/12/2026)

Máquina local, tela 1600×900, janela normal 1200×624. Geometria do conteúdo medida
via UIA (maior `TabView`/`Document`/`Edit`), frame via `GetWindowRect`/`IsZoomed`,
arrasto real pela barra de título via `mouse_event` (`WM_POINTER`).

**Antes (pacote 1.0.22.0 instalado, WinAppSDK 1.8.1):**

- arrasto para o topo → `IsZoomed=true`, frame `-8,-8,1608,868` (1616×876), mas o
  conteúdo UIA continuava em **1184×543** (mesmo tamanho da janela normal 1200×624)
  e a área ao redor ficava preta.

**Depois (pacote 1.0.23.0 instalado, WinAppSDK 1.8.12):**

`Tests/automation/window-snap.ps1` (novo script de regressão):

```
normal: janela=1200x624 conteudo=1184x543 tela=1600x900
== arrasto para o topo (maximizar) ==
  maximizar: janela=1616x876 conteudo=1600x788 zoomed=True
restaurado: janela=1200x624 conteudo=1184x543
== arrasto para a borda esquerda ==
  snap-esquerda: janela=814x867 conteudo=798x786 zoomed=False
== arrasto para a borda direita ==
  snap-direita: janela=814x867 conteudo=798x786 zoomed=False
WINDOW SNAP: TODAS PASS
```

- `dotnet test Tests/SlinkyNotes.Tests.csproj -c Release` → **416/416** aprovados.
- `dotnet test Tests/SlinkyNotes.IntegrationTests/SlinkyNotes.IntegrationTests.csproj -c Release`
  → **8/8** aprovados.
- `Tests/automation/tab-hover.ps1` (matriz 5×5 pós-bump do Windows App SDK, exigida
  pelo AGENTS.md) → **MATRIZ DE TRANSICOES: TODAS PASS** (25/25, 0 px de azul-sistema).
- MSIX x64 assinado 1.0.23.0 gerado e instalado
  (`46cebc95-b2f1-4e6a-819f-0227204d1c62_1.0.23.0_x64__1xsa4dc8b90qj`).

## Regressão

- **Não rebaixar** os pacotes para abaixo de 1.8.5: o bug retorna com
  `TitleBar.IconSource` + barra customizada.
- `Tests/automation/window-snap.ps1` valida arrasto real para topo/esquerda/direita
  e exige que o **conteúdo** acompanhe o frame (não basta `IsZoomed`).
- Após qualquer bump do Windows App SDK, rodar também `tab-hover.ps1` (matriz 5×5),
  conforme a convenção do repositório.
