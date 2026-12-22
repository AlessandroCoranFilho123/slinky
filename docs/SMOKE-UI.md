# Roteiro de smoke test da interface

Este roteiro valida comportamentos que os testes headless não conseguem observar. Execute-o em uma instalação MSIX funcional do SlinkyNotes e registre a data, a versão do Windows, a arquitetura e o resultado de cada cenário. Não marque um cenário como aprovado apenas porque o teste unitário correspondente passou.

## Preparação

- Instalar e iniciar o pacote MSIX em uma máquina Windows com Windows App SDK funcional.
- Usar inicialmente o tema Claro Padrão e uma janela sem diálogos abertos.
- Preparar um arquivo de texto com pelo menos três linhas e palavras repetidas.
- Para os cenários de recovery e múltiplos processos, anotar os PIDs das janelas.

## 1. Edição, caret e cliques

- [x] **Barra de status do editor** (linha dedicada abaixo do editor): valores corretos em cada situação e sem sobrepor o texto nem ser cortado na borda. **PASS 11/11/2026** — automatizado em `Tests/automation/statusbar.ps1` com fotos em `docs/smoke-fotos/2026-11-11/`: novo doc `Ln 1, Col 1 · UTF-8 · CRLF · 0 caracteres`; digitação `Ln 2, Col 4 · … · 13 caracteres` (13 = 9 + CR + 3: o TextBox WinUI insere `\r` no Enter); arquivo LF `· UTF-8 · LF ·`; arquivo Windows-1252 `· Windows-1252 ·` (acentos corretos); arquivo >2 MB sem `Ln/Col` mas com contagem (`UTF-8 · CRLF · 4.465.000 caracteres`); legível no tema escuro (`06-tema-escuro.png`).
- [ ] Abrir uma aba vazia e digitar imediatamente, sem clicar no editor. O texto deve aparecer na primeira linha.
- [ ] Pressionar `Enter` duas vezes, digitar texto nas três linhas e clicar em posições diferentes de cada linha. O caret deve seguir o ponto clicado, sem saltar para o final do documento.
- [ ] Dar duplo clique em uma palavra. Somente essa palavra deve ser selecionada.
- [ ] Clicar na área visual abaixo da última linha. O editor deve receber foco sem criar linhas, alterar o texto ou deslocar o caret de forma inesperada.
- [ ] Clicar fora do editor e voltar a clicar no texto. A edição deve continuar normalmente.
- [ ] Usar `Ctrl+Z` e `Ctrl+Y` após edições e substituições. O histórico nativo deve permanecer utilizável.

## 2. Navegação por teclado e indicador de foco

- [ ] Sair do editor com `Tab`, percorrer os controles e retornar ao editor somente pelo teclado.
- [ ] Confirmar que o editor apresenta o sublinhado de foco na cor de destaque ao receber foco por teclado.
- [ ] Retirar o foco e devolvê-lo com o mouse. O clique não deve apagar texto nem exigir um segundo clique para editar.
- [ ] Repetir a navegação nos cinco temas. O indicador deve permanecer visível sobre cada superfície.
- [ ] Abrir a busca com `Ctrl+F` e percorrer campo, botões e opções com `Tab` e `Shift+Tab`. A ordem deve ser previsível e o foco deve permanecer identificável.

## 3. Busca e substituição

- [ ] Abrir a busca com texto selecionado no editor. O campo deve receber a seleção e manter o foco.
- [ ] Digitar um termo incrementalmente. O foco deve permanecer no campo enquanto as ocorrências são atualizadas.
- [ ] Usar `Enter`, **Próximo** e **Anterior**, incluindo o retorno à primeira/última ocorrência.
- [ ] Abrir **Localizar e substituir**, alternar **Maiúsc/minúsc**, substituir uma ocorrência e depois todas.
- [ ] Fechar a busca com `Esc`. O foco deve retornar ao editor, preservando um caret ou seleção válidos.

## 4. Atalhos e fechamento

- [ ] Validar `Ctrl++` e `Ctrl+-` no teclado principal e no numérico, além de `Ctrl+0` e `Ctrl+NumPad0`.
- [ ] Validar `Ctrl+N`, `Ctrl+O`, `Ctrl+S`, `Ctrl+Shift+S`, `Ctrl+W`, `Ctrl+F`, `Ctrl+H` e `Ctrl+P`.
- [x] Deixar o mouse parado sobre a barra de título/áreas sem controles não pode exibir tooltip de acelerador ("Ctrl+N" flutuando). **PASS 11/11/2026** — automatizado em `Tests/automation/accelerators.ps1` (pixel-diff da captura com margem: 457 px no 1.0.7.0 com defeito → 0 px no 1.0.8.0; atalhos vivos verificados no mesmo script). Causa raiz em `docs/correcoes/ATALHOS-TOOLTIP-2026-11-11.md`.
- [ ] Modificar uma nota e abrir a confirmação de fechamento. Enquanto o diálogo estiver aberto, atalhos não devem executar comandos na janela ao fundo.
- [ ] Testar separadamente salvar, descartar e cancelar. Cancelar deve manter a aba e o conteúdo modificados.

## 5. Sessão, recovery e dois processos

- [x] Abrir diferentes `.txt` pelo Explorer concentra tudo em abas **na mesma janela** (single-instancing); **Nova janela** continua criando janelas de propósito. **PASS 17/11/2026** — automatizado em `Tests/automation/single-instance.ps1`: abrir `a.txt` e `b.txt` pela rota FUA → 1 processo, 2 abas (foto `docs/smoke-fotos/2026-11-17/single-instancia-abas.png`); Nova janela → 2 processos. Causa raiz e armadilhas em `docs/correcoes/JANELA-UNICA-ABAS-2026-11-17.md`.
- [ ] Abrir duas janelas por **Nova janela**, anotar os PIDs e manter arquivos diferentes abertos em cada uma.
- [ ] Fechar normalmente apenas uma janela. A outra deve continuar editável e sua sessão/recovery não deve ser apagado.
- [ ] Encerrar os dois processos e reabri-los. Cada sessão deve restaurar somente os documentos do processo correspondente, sem duplicar abas.
- [ ] Em uma nova janela, criar conteúdo não salvo, aguardar o autosave e encerrar o processo sem confirmação. Ao reabrir, o conteúdo deve ser recuperado uma única vez.
- [ ] Repetir com duas janelas ativas para confirmar que snapshots de um PID não são consumidos nem removidos pelo outro.
- [x] Com duas janelas abertas, trocar o tema em uma e ativar a outra. A segunda deve adotar o tema trocado ao receber foco (sincronização por re-leitura da configuração compartilhada; `ThemeSync` coberto por testes headless). **PASS 10/11/2026** — automatizado em `Tests/automation/theme-sync.ps1`: B trocou para Escuro Padrão (fundo pixel-exato `1E1E1E`) e A, ao ser ativada, adotou o mesmo fundo pixel-exato.

- [x] **Hover das abas sem flash azul** em claro e escuro (incl. close button e botão "+"). **PASS 18/11/2026** — automatizado em `Tests/automation/tab-hover.ps1` (CopyFromScreen, 8 áreas × 2 temas, 0 pixels azul-accent; fotos em `docs/smoke-fotos/2026-11-18/escuro-*` e `claro-*`). Causa: recursos WinUI de estados não sobrescritos resolviam para accent do sistema — `AplicarRecursosAba` aplica agora todos os recursos do template.

## 6. Associação de arquivos

- [x] Abrir um `.txt` via SlinkyNotes pelo shell. **PASS 10/11/2026** — E2E automatizado: `ShellExecuteEx` com o ProgId do pacote (`AppXhawrr43…`, registrado em `HKCU\SOFTWARE\Classes\.txt\OpenWithProgids`) abriu o arquivo em aba com o título `slinkynotes-fua-teste.txt - SlinkyNotes` (rota idêntica a "Abrir com > SlinkyNotes"; ver `docs/correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md`). Nuance: registrar a associação adiciona o SlinkyNotes à lista "Abrir com" — torná-lo o aplicativo **padrão** do `.txt` é uma escolha do usuário no Explorer/Configurações (o `UserChoice` é protegido pelo sistema e não pode ser automatizado). O duplo clique físico com o SlinkyNotes definido como padrão segue como confirmação visual manual.

## 6. Tema e impressão

- [x] Com várias abas abertas, percorrer todos os temas. Todas as abas, inclusive a não selecionada, devem adotar a paleta ao serem exibidas — e o "x" deve misturar com o fundo da aba, mostrar a cor de hover apenas com o mouse sobre ele e voltar ao fundo quando o mouse sai. **PASS 20/11/2026** — automatizado em `Tests/automation/tab-hover.ps1` como **matriz 5×5 de transições** (25 de→para, 3 abas garantidas via UIA, geometria via `BoundingRectangle`): hover na aba não selecionada (header vira cor de hover e o "x" mistura), hover no "x" de ambas (cor de hover visível), **pós-leave** ("x" igual ao header, tolerância ±5), botão "+" normal/hover, fundo do strip; 0 px azul-sistema, 0 px de resíduo do tema anterior; fotos em `docs/smoke-fotos/2026-11-20/`. Movimento do cursor via `mouse_event` ABSOLUTE (WM_POINTER — `SetCursorPos` não dispara hover no WinUI 3). Correção do "x" sempre ativo + armadilhas de automação em `docs/correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md`.
- [ ] Verificar texto, texto secundário, superfícies, estados hover e indicador de foco em cada tema.
- [ ] Abrir a impressão com texto claro e escuro, conferir foreground legível, margens, orientação, escala, quebra de palavras longas e ausência de páginas em branco indevidas.

## Registro do resultado

| Data | Versão do Windows | Arquitetura | Commit/pacote | Resultado | Falhas e evidências |
|---|---|---|---|---|---|
| 28/10/2026 | 10.0.19045 | x64 | pacote `…_1xsa4dc8b90qj` (dev, commits até `68a0f52`) | Executado em parte (automação UIA) | 15 PASS; zoom numpad e cenários visuais/manuais pendentes; defeito `Ctrl+W` com diálogo aberto — ver `SMOKE-TESTES-2026-10-28.md` |
| 29/10/2026 | 10.0.19045 | x64 | pacote dev pós-fix de foco | Roteiro completo (UIA + SendInput + capturas) | Clipes/numpad/diálogos/recovery 5.5/paletas PASS; indicador de foco não renderizava — corrigido com `FocusUnderline` e revalidado nos cinco temas — ver `SMOKE-TESTES-2026-10-28.md` (seção 29/10) |
| 10/11/2026 | 10.0.19045 | x64 | pacote dev 1.0.7.0 | Itens 5.6 (tema entre janelas) e 6.1 (associação) validados por E2E automatizado | Tema: `Tests/automation/theme-sync.ps1` — A/B sincronizadas pixel-exato (`FFFFFF` → `1E1E1E`). Associação: `ShellExecuteEx` + ProgId `AppXhawrr43…` abriu o `.txt` em aba (título `slinkynotes-fua-teste.txt - SlinkyNotes`); causa raiz e rota em `docs/correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md`. Demais itens do roteiro pendentes de rodada completa |
| 11/11/2026 | 10.0.19045 | x64 | pacote dev 1.0.8.0 | Item 4.x (tooltip de acelerador) validado por E2E automatizado | `Tests/automation/accelerators.ps1`: 457 px no 1.0.7.0 (tooltip visível) → 0 px no 1.0.8.0 (corrigido), atalhos vivos no mesmo script; `theme-sync.ps1` PASS como regressão. Causa raiz em `docs/correcoes/ATALHOS-TOOLTIP-2026-11-11.md` |
| 11/11/2026 | 10.0.19045 | x64 | pacote dev 1.0.9.0 | Item 1.0 (barra de status) validado por E2E automatizado com fotos | `Tests/automation/statusbar.ps1`: 6 cenários PASS (novo doc, digitação, LF, Windows-1252, >2 MB, tema escuro), fotos em `docs/smoke-fotos/2026-11-11/`; `theme-sync.ps1` PASS como regressão |
| 20/11/2026 | 10.0.19045 | x64 | pacote dev 1.0.12.0 (pincéis estáveis + fix do "x" selecionada) | Itens 6.x (tema) validados por matriz 5×5 automatizada com hovers reais | `Tests/automation/tab-hover.ps1` (v2: geometria UIA + `mouse_event`/WM_POINTER + 3 abas garantidas): 25/25 transições PASS — header não-sel hover = cor de hover, "x" mistura com o header nos estados, hover do "x" = cor de hover, pós-leave = fundo da aba (±5), "+" e strip corretos, 0 px azul-sistema, 0 px resíduo (fotos `docs/smoke-fotos/2026-11-20/`); `theme-sync.ps1` PASS (pixel-exato); 104 headless PASS. Design + armadilhas em `docs/correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md` |
