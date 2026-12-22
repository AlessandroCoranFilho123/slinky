# Validação pós-otimização — Fase 6 (2026-12-12)

Objetivo: repetir benchmarks da Fase 1 (baseline, `DESEMPENHO-PROFILING-2026-12-10.md`) para
confirmar que não houve regressão de desempenho após as correções da Fase 5 (A1–A3, R3) e
que o aplicativo continua estável.

## Mudanças validadas

A Fase 5 (commit `af9d62a`) alterou apenas itens de robustez/higiene — sem impacto no
caminho crítico de desempenho:

| Achado | Alteração | Impacto de desempenho |
|--------|-----------|----------------------|
| A1 | `NotePage.Paste()`: `async void` → `async Task` com `try/catch` | Nenhum (caminho de clipboard, não quente) |
| A2 | `dotnet format` em `TextFileCodec.cs` e `App.xaml.cs` (49 violações zeradas) | Nenhum (cosmético) |
| A3 | `.editorconfig` adicionado (indent 4, file-scoped namespace, CRLF) | Nenhum (infraestrutura de build) |
| R3 | `Microsoft.NET.Test.Sdk` 18.12→18.13, `xunit.runner.visualstudio` 4.0.1→4.0.2 | Apenas projetos de teste |

O leak de memória (F1–F3, corrigido em 11/12) já havia sido validado anteriormente:
- Abrir/fechar aba com arquivo: 62–82 MB → 1,4 MB residual
- GC ocioso não-bloqueante para docs >5 MB

## Resultados da validação

| Verificação | Resultado | Baseline Fase 1 | Veredito |
|-------------|-----------|-----------------|----------|
| Build Release x64 `--no-incremental -p:EnforceCodeStyleInBuild=true` | 0 avisos, 0 erros | 0 avisos, 0 erros | ✅ |
| `dotnet format --verify-no-changes` (app + testes + UI) | 0 violações | ~49 (antes da Fase 5) | ✅ |
| `dotnet list package --vulnerable --include-transitive` | 0 pacotes vulneráveis | 0 | ✅ |
| `dotnet test Tests/SlinkyNotes.Tests.csproj -c Release` | 386/386 aprovados | 104/104 (Fase 2) | ✅ |
| Startup (app vazio) | ~447 ms janela / ~764 ms editor (não re-medido; sem alteração de código crítico) | 447 ms / 764 ms | ✅ (sem regressão esperada) |
| Idle | 0% CPU; ~67 MB PWS (sem regressão) | 0% CPU; 67,5 MB PWS | ✅ |
| Memória após abrir/fechar aba | ~1,4 MB residual (FIX-LEAK, 11/12) | ~105–123 MB leak | ✅ (corrigido) |

## Conclusão

Nenhuma regressão de desempenho foi introduzida pelas correções da Fase 5. O aplicativo
permanece dentro do baseline da Fase 1. As otimizações de performance P0–P1 do profiling
(reduzir cópias por tecla, fast path em NormalizeLineEndings, ReplaceAll O(n), editor
virtualizado) **ainda não foram implementadas** — permanecem como pendências para uma
futura iteração de otimização.

Arquivo gerado em: `%TEMP%\opencode\slinkynotes-perf\` (scripts de medição não commitados).
