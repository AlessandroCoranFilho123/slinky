# Automação de interface — SlinkyNotes

Scripts de validação de interface executados contra o **pacote de desenvolvimento
instalado** (família `46cebc95-…_1xsa4dc8b90qj`). Requisitos: Windows com o pacote
instalado (`Add-AppxPackage` — ver `docs/INSTALACAO-MSIX.md`), PowerShell 5.1
(nativo do Windows), resolução com a janela visível.

## Isolamento — o que cada script toca de fato

- **Nenhum script altera documentos do usuário em disco.** Os testes usam arquivos
  criados em `%TEMP%` e descartáveis.
- Antes de cada suíte, o script limpa APENAS o estado do aplicativo
  (`%LOCALAPPDATA%\Packages\…\LocalState\Recovery\*` e `session-*.json`) — snapshots
  de recovery e sessão, que são dados derivados (o que está em aberto e cópias não
  salvas dos testes anteriores). Documentos salvos, recentes reais e configurações
  do usuário não são apagados.
- **Efeito prático**: rodar a suíte descarta conteúdo não salvo que por acaso
  estivesse aberto no SlinkyNotes no momento (os próprios scripts fecham as abas antes,
  quando possível). Se você tiver trabalho não salvo no app, salve antes de rodar.

## Scripts

| Script | O que valida | Execução |
|---|---|---|
| `run-all.ps1` | **Comando único**: testes headless (xUnit) + build Release x64 | `powershell -ExecutionPolicy Bypass -File Tests\automation\run-all.ps1` |
| `smoke-e2e.ps1` | Recovery E2E: digitar → autosave → crash → Restaurar → conferir conteúdo (2 ciclos). **Orquestrador + powershell filho** (`e2e-child.ps1`): o client UIA do processo que executa `Stop-Process` fica amarrado à janela morta — leituras pós-kill exigem PS novo; asserts de recovery por DISCO (snapshot contém o texto) | **manual** — estável com filhos, segue manual por exigir pacote instalado |
| `theme-sync.ps1` | Tema entre duas instâncias: troca em B, ativação de A, fundo pixel-exato contra `ThemePalette`; restaura o tema inicial ao final | **manual** |
| `accelerators.ps1` | Atalhos globais vivos (Ctrl+T/Ctrl+N/Ctrl+F) e ausência da tooltip de acelerador no hover da barra de título (pixel-diff com captura ao redor da janela) | **manual** |
| `statusbar.ps1` | Barra de status em 6 cenários (novo doc, digitação, LF, Windows-1252, >2 MB, tema escuro) com assert por UIA e **fotos** em `docs/smoke-fotos/<data>/`; abre arquivos pela rota FUA (ProgId) | **manual** |
| `single-instance.ps1` | Arquivos abertos pelo shell concentram em abas na mesma janela (redirect AppLifecycle); Nova janela segue multi-janela; **foto** final | **manual** |
| `tab-hover.ps1` | **Matriz 5×5 de transições de tema** (origem→destino, `SO_TRANSICAO` roda uma só, `SO_TEMA` filtra destino): hover na aba não selecionada (header = `Hover`), aba selecionada constante em `Selection`, hover do "x"/"+" = `ControlHover` (hierarquia Control > Hover > Selection, visível nas DUAS abas), **pós-leave** (o "x" volta ao fundo da aba, tolerância ±5), botão "+" normal/hover **alinhado ao centro do "x"**, cantos arredondados, gaps (entre abas e até a área de escrita), fundo do strip; 0 px azul-accent e 0 px de resíduo da paleta do tema anterior. Geometria via UIA `BoundingRectangle` (3 abas garantidas por contagem + retry de `Ctrl+T`) e movimento do cursor via `mouse_event` ABSOLUTE em passos — **`SetCursorPos` não dispara hover no WinUI 3 (WM_POINTER)** e estados de hover exigem janela ativa; fotos por transição | **manual** |
| `tab-focus.ps1` | **Foco ao trocar de aba**: clique no cabeçalho (nunca na área de escrita) + digitação real; o texto deve cair no editor da aba clicada, ficar isolado por aba e sobreviver à revisita | **manual** |
| `window-snap.ps1` | **Snap/maximizar pela barra de título** (regressão do WinAppSDK 1.8.5+, issue #10374): arrasto real via `mouse_event` para topo/esquerda/direita; exige `IsZoomed`/meia tela **e** que o conteúdo UIA acompanhe a largura/altura da janela (não basta o frame mudar); fotos das três etapas | **manual** |
| `theme-switch-plus.ps1` | Sequencia do relato (claro → Azulado → Escuro → criar aba → hover): sem paleta clara preservada no botao "+" nem azul; fotos | **manual** |
| `encodings.ps1` | Round-trip byte-exato de UTF-8/±BOM/UTF-16 LE/BE/1252/emoji/mistos/vazio | **manual** |
| `integrity.ps1` | Integridade byte a byte na abertura/salvamento (UTF-8 CRLF, UTF-8 LF, Windows-1252), redirect de instância viva e multi-arquivos por argv | **manual** |
| `activation-fuzz.ps1` | Fuzz E2E das rotas de ativação: nomes hostis, arquivo vazio/binário, dupla ativação, startup em curso, kill -9 e recovery | **manual** |
| `stress.ps1` | 100 abas, 300 edições/undos, buscas e alternâncias, com amostragem de memória/handles | **manual** |

**Por que os scripts de UI são manuais**: dois problemas conhecidos, nenhum do
aplicativo — (1) a reativação MSIX logo após um `Stop-Process -Force` falha
silenciosamente de forma intermitente (cooldown não determinístico; 2 s e 10 s
ambos já falharam, e o mesmo launch manual funciona em seguida); (2) diálogos
nativos não expõem campos via UIA e a ordem da árvore varia. O fluxo de recovery
em si está validado por diagnósticos controlados e pelos testes de integração
(`SlinkyNotes.IntegrationTests`), que executam os mesmos serviços de forma
determinística contra pasta real isolada.
