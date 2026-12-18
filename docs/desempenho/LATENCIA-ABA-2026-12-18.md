# Latência de criação de aba (18/12/2026)

Objetivo: reduzir o atraso percebido entre clicar no "+" e a aba nova aparecer
selecionada com o título "Sem título".

## Mudança

O `TabViewListView` interno (template do `TabView`) define
`ItemContainerTransitions` com `AddDeleteThemeTransition`,
`ContentThemeTransition`, `ReorderThemeTransition` e
`EntranceThemeTransition` — todas animações de entrada/saída/reordenação de aba.
O `MainWindow` zera essa coleção (`DisableTabStripAnimations`, no construtor
após `ApplyTemplate()` e de novo no `Loaded`): o strip é uma lista simples e não
precisa de animação.

## Medições

Máquina local, build Release x64 instalado, janela visível, tema escuro padrão,
abas vazias.

| Métrica | Antes | Depois |
|---|---|---|
| Clique no "+" → aba selecionada e visível (poll UIA, mediana de 5) | 348 ms | 330 ms |
| Clique → `SelectionChanged` (poll `GetWindowText` do marcador "•") | — | ~40 ms |
| Aba nova pintada na tela (captura quadro a quadro) | — | ≤ 74 ms, sem fade |

Detalhes:

- A medição lógica desconta ~190 ms anteriores ao clique físico (movimento do
  mouse em passos + 100 ms de assentamento) e mostra que a seleção em si é
  praticamente imediata.
- As capturas quadro a quadro (25/40/74/106/124/173/207/273/357/457 ms após o
  clique) mostram a aba já pintada e selecionada no quadro de 74 ms; dos 74 ms
  em diante os quadros são idênticos (nenhuma animação residual de opacidade,
  deslocamento ou largura).
- O poll UIA atrasa por conta própria (a árvore de automação só reflete o item
  depois do layout), por isso a métrica UIA é a mais conservadora das três; a
  evidência do que o usuário vê são os quadros.

## Reprodução

1. `Tests/automation/tab-hover.ps1` (uma transição, ex.: `SO_TRANSICAO=LightDefault-LightDefault`)
   garante 3 abas e exercita o fluxo de clique/medição UIA.
2. Latência lógica: sujar a aba atual (digitar) faz o título da janela ganhar
   "•"; clicar no "+" e medir com `GetWindowText` em loop até o "•" sumir.
3. Latência visual: capturar a faixa de abas (`CopyFromScreen`) em intervalos
   fixos após o clique e comparar os quadros.

## Conclusão

A animação de entrada do item de aba foi removida. A latência restante medida
(clique → seleção ~40 ms, pintura ≤74 ms) está abaixo do limiar perceptível;
se o atraso voltar a ser relatado, medir primeiro com os quadros (não com UIA).
