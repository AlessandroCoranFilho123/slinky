# Documentação — Slinky Notes

Documentação em PT-BR. Organização: arquivos **ativos/operacionais na raiz**,
demais documentos agrupados por categoria e **registros históricos em
`arquivados/`**. O mapa com contexto de uso de cada documento está no
[`AGENTS.md`](../AGENTS.md) (seção "Documentação de referência").

## Ativos e operacionais (raiz)

| Arquivo | Conteúdo |
|---|---|
| [`TODO.md`](TODO.md) | Plano de auditoria de otimizações (Fases 1–6) com progresso por fase |
| [`PENDENCIAS.md`](PENDENCIAS.md) | Pendências conhecidas e limitações registradas |
| [`INSTALACAO-MSIX.md`](INSTALACAO-MSIX.md) | Erros de MSIX: causas raiz, evidências e receita de instalação verificada |
| [`CONVENCAO-NOMES.md`](CONVENCAO-NOMES.md) | Checklist de uniformidade para renomeação/rebranding de projetos |
| [`SMOKE-UI.md`](SMOKE-UI.md) | Roteiro de smoke test visual a executar no app instalado |

## `desempenho/` — medições e otimizações

| Arquivo | Conteúdo |
|---|---|
| [`DESEMPENHO-E-TAMANHO.md`](desempenho/DESEMPENHO-E-TAMANHO.md) | Medições de CPU/RAM/partida/tamanho, experimentos (FDD, GC) e decisões |
| [`DESEMPENHO-PROFILING-2026-12-10.md`](desempenho/DESEMPENHO-PROFILING-2026-12-10.md) | Profiling em runtime: abertura/digitação/busca/autosave, evidências e recomendações P0–P3 |
| [`ANALISE-ESTATICA-2026-12-11.md`](desempenho/ANALISE-ESTATICA-2026-12-11.md) | Fase 2 do TODO: analisadores, dependências, padrões perigosos, complexidade |
| [`PROFILING-MEMORIA-2026-12-11.md`](desempenho/PROFILING-MEMORIA-2026-12-11.md) | Fase 3 do TODO: leak confirmado (PropertyChanged sem unsubscribe), heap dump, armazenamento |
| [`TESTES-AVANCADOS-2026-12-12.md`](desempenho/TESTES-AVANCADOS-2026-12-12.md) | Fase 4 do TODO: fuzz headless 252 casos + fuzz E2E 11 cenários |
| [`VALIDACAO-POS-OTIMIZACAO-2026-12-12.md`](desempenho/VALIDACAO-POS-OTIMIZACAO-2026-12-12.md) | Fase 6 do TODO: validação pós-otimização, sem regressão de desempenho |
| [`LATENCIA-ABA-2026-12-18.md`](desempenho/LATENCIA-ABA-2026-12-18.md) | Criação de aba: transições do strip removidas e latência medida (UIA, seleção lógica, quadros) |

## `auditorias/` — auditorias e QA

| Arquivo | Conteúdo |
|---|---|
| [`AUDITORIA-ARQUITETURA-E-PLANO.md`](auditorias/AUDITORIA-ARQUITETURA-E-PLANO.md) | Auditoria completa da arquitetura e plano original |
| [`QA-2026-10-30.md`](auditorias/QA-2026-10-30.md) | QA profundo: codificações, arquivos grandes (limites), stress, integridade, segurança |
| [`RACE-AUDIT-2026-10-30.md`](auditorias/RACE-AUDIT-2026-10-30.md) | Auditoria de corridas: R1/R2 (snapshot ressuscitado), R5 (tmp órfão) |
| [`REVISAO-AUDITORIA-CLAUDE-2026-10-30.md`](auditorias/REVISAO-AUDITORIA-CLAUDE-2026-10-30.md) | Revisão cruzada de auditoria externa: achados M/H corrigidos |
| [`AUDITORIA-CERTIFICADOS-2026-11-02.md`](auditorias/AUDITORIA-CERTIFICADOS-2026-11-02.md) | Certificados: decisões, stores, rejeição de major bump isolado |
| [`QA-2026-11-17.md`](auditorias/QA-2026-11-17.md) | Auditoria da single-instancing: 7 achados corrigidos + bateria completa |

## `correcoes/` — registros de correções e features

| Arquivo | Conteúdo |
|---|---|
| [`ASSOCIACAO-ARQUIVOS-2026-11-10.md`](correcoes/ASSOCIACAO-ARQUIVOS-2026-11-10.md) | Associação `.txt`: causa raiz do C00CE014, rota de ativação por arquivo, evidência E2E |
| [`ATALHOS-TOOLTIP-2026-11-11.md`](correcoes/ATALHOS-TOOLTIP-2026-11-11.md) | Tooltip "Ctrl+N" flutuante: causa raiz e correção |
| [`JANELA-UNICA-ABAS-2026-11-17.md`](correcoes/JANELA-UNICA-ABAS-2026-11-17.md) | Single-instancing com abas: design, armadilhas (argv vazio, chave órfã), E2E |
| [`TEMA-PINCEIS-ESTAVEIS-2026-11-20.md`](correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md) | Tema: causa raiz (pincéis trocados vs `{ThemeResource}`), pincéis estáveis, matriz 5×5 |
| [`TEMA-ABAS-SELECAO-2026-12-18.md`](correcoes/TEMA-ABAS-SELECAO-2026-12-18.md) | Abas: pill de 4 cantos, Selection mais escura que Hover, hover do "x" visível, "+" alinhado, foco ao trocar de aba |
| [`FIXES-2026-12-08.md`](correcoes/FIXES-2026-12-08.md) | Tab no editor, restauração de janela minimizada, associação de tipos de texto |
| [`FIX-LEAK-MEMORIA-2026-12-11.md`](correcoes/FIX-LEAK-MEMORIA-2026-12-11.md) | Leak de memória: causa raiz, correção e armadilha de build do XamlCompiler |
| [`JANELA-SNAP-MAXIMIZAR-2026-12-24.md`](correcoes/JANELA-SNAP-MAXIMIZAR-2026-12-24.md) | Snap/maximizar pela barra de título não redimensionava o conteúdo: bug do WinAppSDK 1.8.1 (#10374), upgrade para 1.8.12 e regressão `window-snap.ps1` |

## `arquivados/` — registros históricos

| Arquivo | Conteúdo |
|---|---|
| [`PLANO-CORRECOES-E-CHECKLIST.md`](arquivados/PLANO-CORRECOES-E-CHECKLIST.md) | Checklist de execução com evidências por item (100% concluído) |
| [`SMOKE-TESTES-2026-10-22.md`](arquivados/SMOKE-TESTES-2026-10-22.md) | Registro da tentativa de 22/10 e dos bloqueios da época |
| [`SMOKE-TESTES-2026-10-28.md`](arquivados/SMOKE-TESTES-2026-10-28.md) | Registro de 28–29/10: testes, build, MSIX, instalação e lançamento |
| [`VISTORIA-2026-11-19.md`](arquivados/VISTORIA-2026-11-19.md) | Vistoria técnica da janela Codex → GLM (19–20/11) |

## Assets

- [`smoke-fotos/`](smoke-fotos/) — capturas de tela por data usadas como
  evidência pelos registros acima (paths estáveis; não mover).
- [`assets/readme/`](assets/readme/) — capturas do app (1184×615, um por tema,
  recortadas nos limites visíveis da janela) exibidas no `README.md` da raiz;
  regenerar com um script de captura não destrutivo (instância viva, abas de
  amostra em `%TEMP%`, estado restaurado).
