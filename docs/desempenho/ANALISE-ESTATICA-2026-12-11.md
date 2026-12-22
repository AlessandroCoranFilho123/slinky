# Análise estática — SlinkyNotes 1.0.15 (2026-12-11)

Fase 2 do plano [`docs/TODO.md`](../TODO.md): linters, analisadores, dependências,
complexidade, duplicação e padrões perigosos. Nenhum código de produção foi
alterado nesta fase — é um relatório de diagnóstico; as correções entram na
Fase 5 (Otimização) ou antes, por decisão do dono.

Escopo: 30 arquivos `.cs` de produção, **4.608 LOC** (sem `obj/`), XAML à parte
(já auditado por [`docs/correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md`](../correcoes/TEMA-PINCEIS-ESTAVEIS-2026-11-20.md)).

---

## 1. Resumo executivo

| Verificação | Resultado | Veredito |
|---|---|---|
| Build Release x64 (app) + Release (testes), `--no-incremental`, com analisadores e `EnforceCodeStyleInBuild` | **0 avisos / 0 erros** (nullable ativo) | Ótimo |
| `dotnet format --verify-no-changes` | **~49 violações de whitespace** em 2 arquivos (`App.xaml.cs`, `TextFileCodec.cs`) | Ruim (cosmético) |
| `dotnet list package --vulnerable --include-transitive` (app + testes) | **0 pacotes vulneráveis** (advisories NuGet/GitHub) | Ótimo |
| `dotnet list package --outdated` | WindowsAppSDK 1.8.x→2.7.2 (major **rejeitado por política**), Test.Sdk 18.12→18.13, xunit.runner 4.0.1→4.0.2 | Ok |
| Padrões perigosos (`async void`, `.Wait()`, `GC.Collect`, `Thread.Sleep`, `unsafe`) | 1 achado real: `NotePage.Paste()` é `async void` público disparado fire-and-forget | **Corrigir (M)** |
| Censo de `catch` (48 em produção) | 7 `catch { }` inline — todos limpeza best-effort de temporários; resto com comentário/retorno/`LastError`/diálogo | Ok |
| Duplicação (janela de 5 linhas normalizadas, cru) | Sem duplicação relevante entre arquivos | Ok |
| Suíte de regressão headless | **104/104 aprovados** (115 ms) | Ótimo |

Estado geral: código pequeno, analisadores limpos, sem dependências vulneráveis.
Os achados são 1 de robustez (clipboard), higiene de formatação e observações
estruturais que a Fase 5 já vai tocar de qualquer forma.

---

## 2. Método (comandos reproduzíveis)

```bash
dotnet build SlinkyNotes/SlinkyNotes.csproj -c Release -p:Platform=x64 --no-incremental \
  -p:EnforceCodeStyleInBuild=true -v minimal
dotnet build Tests/SlinkyNotes.Tests.csproj -c Release --no-incremental -v minimal
dotnet format SlinkyNotes/SlinkyNotes.csproj --verify-no-changes --no-restore
dotnet format Tests/SlinkyNotes.Tests.csproj --verify-no-changes --no-restore
dotnet list SlinkyNotes/SlinkyNotes.csproj package --vulnerable --include-transitive
dotnet list SlinkyNotes/SlinkyNotes.csproj package --outdated
dotnet test Tests/SlinkyNotes.Tests.csproj -c Release --no-build
```

Mais greps de padrões (`async void`, `.Result`/`.Wait()`/`GetAwaiter().GetResult()`,
`GC.Collect`/`Thread.Sleep`/`unsafe`, censo de `catch` com contexto) e script de
métricas (LOC/arquivo, métodos ≥60 linhas por contagem de chaves, janelas
duplicadas de 5 linhas normalizadas).

---

## 3. Resultados por verificação

### 3.1 Compiladores e analisadores

- `dotnet build` Release (`--no-incremental`) com analisadores Roslyn padrão do
  SDK + `EnforceCodeStyleInBuild=true`: **0 avisos, 0 erros** no app (x64) e nos
  testes. `<Nullable>enable</Nullable>` ativo nos dois projetos — nullability
  verificada pelo compilador sem ressalvas.
- A CI (`.github/workflows/tests.yml`) já compila Release, portanto o "build
  limpo" é gate contínuo. O que a CI **não** tem é gate de formatação (§3.2).

### 3.2 Formatação (`dotnet format --verify-no-changes`)

**49 violações WHITESPACE**, todas em 2 arquivos; sem risco funcional
(`TextFileCodec.cs` compila igual no app e nos testes linked):

| Arquivo | Linhas | Problema |
|---|---|---|
| `SlinkyNotes/TextFileCodec.cs` | 195–240 (~39) | Bloco inteiro (`LooksLikeBinary`, `EncodingLabel`, `LineEndingLabel`) com **um nível extra de indentação** (8 espaços onde o resto da classe usa 4); doc comment de 196–197 fora do padrão |
| `SlinkyNotes/App.xaml.cs` | 13, 17, 263–270 (10) | Linha 17 em branco com espaços dentro do doc header; bloco do `ContentDialog` de crash (263–270) com indentação 4 níveis menor que o contexto |

Causa raiz estrutural: **não existe `.editorconfig`** no repositório. Por isso
`EnforceCodeStyleInBuild` não avalia `ide0055` (indentação) e a deriva se
acumula. Recomendação R2 (§5).

### 3.3 Dependências

- **Vulneráveis**: 0 nos dois projetos (`dotnet list package --vulnerable
  --include-transitive`; base de advisories do nuget.org). Equivalente ao
  OWASP Dependency-Check não disponível localmente (§6).
- **Desatualizadas**:

| Pacote | Atual | Mais recente | Decisão |
|---|---|---|---|
| `Microsoft.WindowsAppSDK.{WinUI,Runtime,DWrite}` | 1.8.x | 2.7.2 | **Rejeitado** — política do repositório: linha 1.8.x obrigatória; major bump isolado do DWrite já foi recusado em 18/11 (Runtime esperado 1.8.25090401 na CI) |
| `Microsoft.NET.Test.Sdk` | 18.12.0 | 18.13.0 | Minor seguro, sem risco de runtime do app |
| `xunit.runner.visualstudio` | 4.0.1 | 4.0.2 | Patch seguro |

- `<Reference>` direto a `Microsoft.Windows.AppLifecycle.Projection.dll`
  (`foundation/1.8.250906002`) está em sincronia com os pacotes 1.8.x — ok.

### 3.4 Padrões perigosos

#### A1 — `NotePage.Paste()` é `async void` público (Médio)

`NotePage.xaml.cs:350`:

```csharp
public async void Paste()
{
    var dataPackageView = Clipboard.GetContent();
    ...
    var text = await dataPackageView.GetTextAsync();
    NoteEditor.SelectedText = text;
}
```

Chamado por `MainWindow.xaml.cs:976`
(`PasteMenuItem_Click => GetActiveNotePage()?.Paste();`) — **fire-and-forget**.
`Clipboard.GetContent()` e `GetTextAsync()` são APIs WinRT notoriamente
propensas a exceção sob contenção (a área de transferência é recurso
compartilhado; lançam "clboard" aleatoriamente quando outro processo escreve).
Exceção dentro de `async void` não pode ser capturada pelo chamador — vai direto
ao `App_UnhandledException` (crash.log + diálogo de erro) e, se a UI já estiver
instável, encerra.

Os outros 15 `async void` do código são **event handlers** (padrão WinUI —
`*_Click`, `*_Tick`, `*_Closing`, `*_Invoked`), com o handler global
`App.UnhandledException` (`App.xaml.cs:46`) registrando em `crash.log`. O
comentário em `Note.cs:25` mostra que a equipe conhece o risco. `Paste()` é o
único `async void` que não é handler.

Correção barata (Fase 5): envolver o corpo em `try/catch` (clipboard é
best-effort, igual aos outros serviços) ou mudar para `async Task` com
try/catch no chamador. Comportamento visível idêntico.

#### `.Wait()` em `App.xaml.cs:83` — verificado seguro (Info)

`alvo.RedirectActivationToAsync(redirectArgs).AsTask().Wait();` roda **dentro de
`Task.Run`** (não bloqueia a STA), com `Semaphore` + timeout de 10 s
(`WaitOne(TimeSpan.FromSeconds(10))`) e fallback que assume a janela se o alvo
morreu. É exatamente o padrão documentado em
[`docs/correcoes/JANELA-UNICA-ABAS-2026-11-17.md`](../correcoes/JANELA-UNICA-ABAS-2026-11-17.md) e
validado por E2E (`Tests/automation/single-instance.ps1`). Sem ação.

#### Outros greps — limpos

- `GC.Collect`, `Thread.Sleep`, `unsafe`: **0 ocorrências** em produção.
- `.Result` / `.GetAwaiter().GetResult()`: **0 ocorrências**.

### 3.5 Censo de `catch` (48 em produção)

| Categoria | Qtd | Exemplos | Avaliação |
|---|---|---|---|
| `catch { }` inline em limpeza de temporário (`DeleteAsync` best-effort) | 7 | `MainWindow:445`, `RecoveryService:70,123`, `SessionService:70,116,143`, `Note:243-245` | Intencional e documentado (auditoria de corridas R5 já cobriu tmp órfão) |
| `catch` com retorno de valor padrão | 9 | `RecentFilesService:43,124`, `RecoveryService:170`, `App:172`, `ExternalOpenQueuePolicy:32`, `SessionStateCodec:23`, `RecoverySnapshot:38`, `TextFileCodec:166`, `SessionService:194` | Padrão "best-effort, dados auxiliares" — correto |
| `catch` com comentário de política | 22 | `RecentFilesService:85,107,140,156`, `SessionService:61,79,137,151`, `RecoveryService:142`, `Note:314,347,394,425`, `WindowIconService:21`, `EditorDiag:276,312`, `App:86,246,273`, `ExternalOpenQueue:87,102`, `MainWindow:76` | Correto |
| `catch (Exception ex)` com superfície para o usuário | 7 | `MainWindow:695,896,1129` (diálogos), `Note:143,171,212,265` (`LastError`) | Correto |
| `catch (Exception ex)` com log de diagnóstico | 3 | `EditorDiag:162,175,196` | Correto (código de diagnóstico) |

Nenhum swallow silencioso em caminho crítico sem comentário.

### 3.6 Tamanho, complexidade e duplicação

Maiores arquivos de produção:

| Arquivo | LOC | Papel |
|---|---|---|
| `MainWindow.xaml.cs` | 1.293 | Janela + abas + sessão + diálogos + impressão + aceleradores + single-instancing |
| `Views/NotePage.xaml.cs` | 520 | Editor |
| `Models/Note.cs` | 434 | Modelo + I/O + autosave/recovery |
| `Diagnostics/EditorDiag.cs` | 318 | Diagnóstico (compila no Release) |
| `App.xaml.cs` | 280 | Ciclo de vida + single-instance + crash log |

Métodos longos (contagem naive de chaves, ≥60 linhas): construtor/`OnLaunched`
de `MainWindow` (~125), `App.OnLaunched` (~97), `SessionService.LoadAndClearAsync`
(~69). (O detector marca também os records `DecodedText`/`PrintPageLayout` —
falso positivo do método de medida.)

Duplicação: janela deslizante de 5 linhas normalizadas entre arquivos não
encontrou blocos repetidos reais (só cabeçalhos de `using`). Análise de nível
SonarQube não rodou localmente (§6).

Observação (Info): `EditorDiag.cs` (318 LOC de diagnóstico) compila no Release.
É intencional (smoke UI usa UIA sobre o app instalado), mas vale registrar como
superfície extra em produção; `#if DEBUG` o removeria se o smoke migrar para
build próprio.

---

## 4. Achados consolidados

| # | Severidade | Achado | Evidência | Ação recomendada |
|---|---|---|---|---|
| A1 | **Média** | `Paste()` `async void` fire-and-forget: exceção de clipboard crasha o app | `NotePage.xaml.cs:350`, `MainWindow.xaml.cs:976` | try/catch (clipboard best-effort) ou `async Task` + catch no chamador |
| A2 | Baixa | 49 violações de formatação em 2 arquivos | `dotnet format --verify-no-changes` | Rodar `dotnet format` (sem mudança semântica) |
| A3 | Baixa | Sem `.editorconfig` → deriva de estilo e `EnforceCodeStyleInBuild` cego p/ indentação | ausência do arquivo; §3.2 | Adicionar `.editorconfig` + `dotnet format --verify-no-changes` na CI |
| A4 | Observação | `MainWindow.xaml.cs` concentra 1.293 LOC (28% do código) | §3.6 | Sem ação imediata: as correções P0/P1 do profiling já mexem nesse arquivo; extrair serviços no mesmo movimento |
| A5 | Observação | Majors WindowsAppSDK 2.7.2 disponíveis | §3.3 | Manter rejeição (política da linha 1.8.x); minors/patches dos pacotes de teste aplicáveis |
| A6 | Observação | `EditorDiag` no Release; 15 `async void` handlers cobertos pelo handler global | §3.4/§3.6 | Nenhuma; registrar |

---

## 5. Recomendações (para a Fase 5 e higiene)

1. **R1 (com A1)** — blindar `Paste()` (e revisar `Cut()`/`DeleteSelection()`
   pelo mesmo critério de clipboard): try/catch com comentário "clipboard é
   best-effort". ~5 linhas, risco zero.
2. **R2** — adicionar `.editorconfig` (indent 4, file-scoped namespace, CRLF)
   e rodar `dotnet format` uma vez para zerar as 49 violações; depois, gate
   `dotnet format --verify-no-changes` na CI (barato, roda em ~10 s).
3. **R3** — atualizar `Microsoft.NET.Test.Sdk` 18.13 e `xunit.runner.visualstudio`
   4.0.2 (sem impacto no app).
4. **R4** — na Fase 5, aproveitar as correções de performance P0/P1
   ([`docs/desempenho/DESEMPENHO-PROFILING-2026-12-10.md`](DESEMPENHO-PROFILING-2026-12-10.md))
   para também quebrar `MainWindow.xaml.cs` em serviços coesos — mesmo arquivo,
   mesmo risco de merge, dois objetivos.

---

## 6. Limitações

- **SonarQube e OWASP Dependency-Check não estão instalados** nesta máquina
  (Windows 10, só PowerShell 5.1). Equivalentes usados: analisadores Roslyn do
  SDK + `EnforceCodeStyleInBuild` (qualidade/estilo) e `dotnet list package
  --vulnerable` (advisories do nuget.org — mesma base do OWASP para ecossistema
  .NET).
- Detecção de duplicação foi um script cru (janela de 5 linhas normalizadas) —
  detecta cópias literais, não clones "quase iguais".
- Mutation testing (§13 do plano; PIT é Java) tem equivalente .NET em
  Stryker.NET — não instalado; fica como pendência opcional da Fase 4.
- Análise limitada a C#; XAML foi auditado separadamente na auditoria de tema.

---

*Fase 2 concluída em 11/12/2026. Próxima fase do plano: Fase 3 — Profiling
(boa parte já coberta por [`docs/desempenho/DESEMPENHO-PROFILING-2026-12-10.md`](DESEMPENHO-PROFILING-2026-12-10.md);
resta aprofundar memória — heap dump/leaks — e armazenamento).*
