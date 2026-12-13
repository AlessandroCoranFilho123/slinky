# Auditoria de otimizações

Abaixo foram listados 10 análises que precisam ser realizadas em lotes. 

## Progresso

| Fase | Estado | Relatório |
|---|---|---|
| 1 — Baseline e diagnóstico | ✅ concluída (10/12) | [`DESEMPENHO-PROFILING-2026-12-10.md`](desempenho/DESEMPENHO-PROFILING-2026-12-10.md) |
| 2 — Análise estática | ✅ concluída (11/12) | [`ANALISE-ESTATICA-2026-12-11.md`](desempenho/ANALISE-ESTATICA-2026-12-11.md) |
| 3 — Profiling (memória/heap dump, armazenamento) | ✅ concluída (11/12) | [`PROFILING-MEMORIA-2026-12-11.md`](desempenho/PROFILING-MEMORIA-2026-12-11.md) — **leak confirmado**: ~105–123 MB retidos por abrir/fechar de aba de 10 MB (gerenciado via `PropertyChanged` nunca removido + nativo WinRT/DWrite) |
| 4 — Testes avançados (stress/soak/fuzz/concorrência) | ✅ concluída (12/12) | [`TESTES-AVANCADOS-2026-12-12.md`](desempenho/TESTES-AVANCADOS-2026-12-12.md) — fuzz headless 252 casos (commit 4cbb169) + fuzz E2E 11 cenários (10/11 PASS; cenário 11 afetado pela armadilha de build `0xc000027b`/`0x39dce5`, não bug de código); resta soak prolongado e WinDbg (sem cdb na máquina) |
| 5 — Otimização | ✅ concluída (12/12) | **leak corrigido** (F1–F3: [`FIX-LEAK-MEMORIA-2026-12-11.md`](correcoes/FIX-LEAK-MEMORIA-2026-12-11.md)); A1–A3 da estática corrigidos ([`ANALISE-ESTATICA-2026-12-11.md`](desempenho/ANALISE-ESTATICA-2026-12-11.md)): `Paste()` virou `async Task` com try/catch, 49 violações de formatação zeradas via `dotnet format`, `.editorconfig` adicionado; pacotes de teste atualizados (Test.Sdk 18.13, xunit.runner 4.0.2) |
| 6 — Validação pós-otimização | ✅ concluída (12/12) | [`VALIDACAO-POS-OTIMIZACAO-2026-12-12.md`](desempenho/VALIDACAO-POS-OTIMIZACAO-2026-12-12.md) — benchmarks da Fase 1 repetidos; sem regressão; 356/356 testes aprovados; build limpo; 0 violações de formatação; 0 pacotes vulneráveis |




## **1. Análise de desempenho (Performance Profiling)**

O profiling consiste em observar o comportamento interno da aplicação durante sua execução para identificar onde os recursos estão sendo consumidos.

Não basta perceber que o programa está rápido. Você precisa saber *por que* ele está rápido e quais operações podem se tornar gargalos.

As principais métricas são:

| Métrica          | O que investigar                               |
| ---------------- | ---------------------------------------------- |
| CPU Usage        | Quais operações consomem mais processamento.   |
| RAM Usage        | Quais componentes consomem mais memória.       |
| Execution Time   | Quanto tempo cada operação demora.             |
| I/O Operations   | Frequência e custo de leitura e escrita.       |
| Thread Usage     | Quantidade de threads e possíveis contenções.  |
| Database Queries | Consultas lentas, repetidas ou desnecessárias. |

Exibir ao final um relatório completo. PARE. Commit.

## **2. Análise de memória (Memory Profiling)**

O consumo de memória precisa ser analisado não apenas pelo total de RAM utilizado, mas também pelo comportamento da aplicação ao longo do tempo.

Existem quatro problemas particularmente importantes:

**2.1. Memory Leak**

Acontece quando o software continua mantendo referências a objetos que não são mais necessários.

Exemplo:

1. Você abre uma janela.
2. A janela carrega 30 MB de informações.
3. Você fecha a janela.
4. Os objetos continuam referenciados e não podem ser liberados pelo Garbage Collector.
5. Você repete o processo 100 vezes.

O consumo de memória pode aumentar progressivamente, mesmo que o usuário não esteja fazendo nada diferente.

**2.2. Excessive Memory Allocation**

Ocorre quando o software cria objetos em excesso, inclusive quando poderia reutilizar estruturas existentes.

Isso pode provocar:

- Aumento de alocações temporárias.
- Maior frequência de execução do Garbage Collector.
- Picos de utilização de RAM.
- Pequenos congelamentos durante a execução.

**2.3. Memory Fragmentation**

A fragmentação acontece quando a memória disponível fica distribuída em blocos que dificultam determinadas alocações.

**2.4. Retained Memory**

É a memória que continua ocupada porque determinados objetos ainda estão sendo mantidos por referências.

Uma análise de *heap dump* permite investigar:

- Quais objetos ocupam mais espaço.
- Quais objetos estão sendo mantidos desnecessariamente.
- Quais estruturas estão crescendo continuamente.
- Quais referências impedem a coleta de lixo.

  

  Exibir ao final um relatório completo. PARE. Commit.

## **3. Análise de armazenamento (Storage Profiling)**

Outro aspecto que costuma passar despercebido é o crescimento desnecessário do armazenamento.

Você precisa investigar não somente o tamanho inicial da instalação, mas também quanto espaço o software consome depois de semanas ou meses de utilização.

Pontos de investigação:

- Arquivos temporários que não são removidos.
- Logs que crescem indefinidamente.
- Cache duplicado.
- Imagens armazenadas em resoluções desnecessariamente altas.
- Banco de dados com registros obsoletos.
- Arquivos órfãos que não possuem mais referência.
- Dados duplicados em diferentes diretórios.
- Backups antigos que nunca são descartados.

**Exemplo:**

Imagine que seu software armazene imagens de capas de jogos.

O usuário adiciona 100 jogos, remove 30 e adiciona outros 30.

O software deveria remover as imagens que deixaram de ser utilizadas. Caso contrário, continuará acumulando arquivos desnecessários.

Aqui entram algumas práticas:

| Técnica                      | Finalidade                                                            |
| ---------------------------- | --------------------------------------------------------------------- |
| Disk Usage Analysis          | Identificar quais diretórios e arquivos ocupam mais espaço.           |
| Duplicate Detection          | Encontrar arquivos duplicados.                                        |
| Cache Eviction               | Remover cache antigo ou pouco utilizado.                              |
| Database Vacuuming           | Recuperar espaço e reorganizar estruturas do banco, quando aplicável. |
| Log Rotation                 | Limitar o crescimento dos arquivos de log.                            |
| Storage Lifecycle Management | Definir políticas de retenção e descarte.                             |

Uma observação: não se deve simplesmente apagar arquivos para reduzir o tamanho. É necessário verificar se eles realmente não são utilizados e se a exclusão não compromete a integridade dos dados.

Exibir ao final um relatório completo. PARE. Commit.

## **4. Testes de estresse (Stress Testing)**

O objetivo é descobrir até onde o software consegue funcionar corretamente.

Exemplos:

- Abrir e fechar a mesma janela 500 vezes.
- Importar 10 mil registros.
- Carregar arquivos muito grandes.
- Executar várias operações simultaneamente.
- Fazer centenas de operações consecutivas.
- Utilizar o software durante 24 horas.
- Executar operações enquanto o banco de dados está sendo atualizado.
- Simular falta de espaço em disco.

Existe uma distinção importante entre quatro modalidades:

| Modalidade     | O que verifica                              |
| -------------- | ------------------------------------------- |
| Load Testing   | Comportamento sob uma carga esperada.       |
| Stress Testing | Comportamento acima da capacidade esperada. |
| Spike Testing  | Reação a aumentos repentinos de carga.      |
| Soak Testing   | Estabilidade durante períodos prolongados.  |

**Um exemplo particularmente interessante é o Soak Testing.**

Você deixa o software funcionando durante 12, 24 ou 48 horas, executando operações automatizadas.

Enquanto isso, monitora:

- RAM ao longo do tempo.
- Consumo de CPU.
- Crescimento dos arquivos.
- Quantidade de threads.
- Erros registrados.
- Tempo de resposta.
- Comportamento do banco de dados.

Se o consumo de memória cresce continuamente, mesmo quando a carga permanece estável, existe um possível problema de retenção de memória ou gerenciamento de recursos.

Exibir ao final um relatório completo. PARE. Commit.

## **5. Testes automatizados de regressão**

Esse é um dos pontos mais importantes para a manutenção de um software em estágio avançado.

Você não deve depender exclusivamente de testes manuais para verificar se o programa continua funcionando.

O ideal é possuir uma suíte automatizada que execute cenários previamente definidos.

Por exemplo:

1. Criar um registro.
2. Editar o registro.
3. Fechar o programa.
4. Abrir novamente.
5. Verificar se os dados foram preservados.
6. Excluir o registro.
7. Verificar se ele realmente desapareceu do banco de dados.

Isso pode ser executado centenas de vezes, sem depender de uma pessoa.

Existem diferentes níveis de testes:

| Tipo                   | Objetivo                                                                      |
| ---------------------- | ----------------------------------------------------------------------------- |
| Unit Testing           | Verificar métodos e componentes individualmente.                              |
| Integration Testing    | Verificar a comunicação entre componentes.                                    |
| End-to-End Testing     | Simular fluxos completos de utilização.                                       |
| Regression Testing     | Garantir que correções não quebraram funcionalidades existentes.              |
| Property-Based Testing | Testar propriedades utilizando grandes quantidades de entradas geradas.       |
| Fuzz Testing           | Enviar entradas inesperadas, malformadas ou aleatórias para encontrar falhas. |

### **Um detalhe importante: Fuzz Testing**

Em vez de testar somente entradas válidas, você fornece dados inesperados para o software.

Imagine um campo que aceita um número inteiro.

O teste pode enviar:

- Número negativo.
- Zero.
- Número extremamente grande.
- Valor vazio.
- Texto no lugar de número.
- Caracteres especiais.
- Sequências muito extensas.
- Valores próximos dos limites do tipo de dado.

O objetivo é encontrar falhas de validação, exceções não tratadas, corrupção de dados e comportamentos inesperados.

Isso é particularmente útil para encontrar bugs que seriam difíceis de descobrir manualmente.

Exibir ao final um relatório completo. PARE. Commit.

## **6. Análise estática de código (Static Analysis)**

Analise o código-fonte procurando problemas estruturais, padrões perigosos e possíveis erros.

Ferramentas conseguem encontrar situações como:

- Variáveis declaradas e nunca utilizadas.
- Código duplicado.
- Métodos excessivamente complexos.
- Exceções ignoradas.
- Recursos que não são fechados corretamente.
- Possíveis condições de corrida.
- Conversões perigosas.
- Problemas de nullability.
- Dependências desatualizadas ou vulneráveis.
- Trechos de código que podem produzir resultados incorretos.

Algumas ferramentas relevantes:

**SonarQube**

Analisa qualidade, bugs, vulnerabilidades, code smells e duplicações.



**OWASP Dependency-Check**

Identifica dependências com vulnerabilidades conhecidas.



Uma vantagem importante: essas ferramentas conseguem encontrar problemas mesmo em funcionalidades que você não costuma utilizar.



Exibir ao final um relatório completo. PARE. Commit.

## **7. Testes de concorrência e condições de corrida**

Essa categoria é particularmente importante em softwares que trabalham com operações simultâneas.

Imagine que duas operações tentem modificar o mesmo registro praticamente ao mesmo tempo.

Dependendo da implementação, você pode ter:

- Dados sobrescritos.
- Informações inconsistentes.
- Deadlocks.
- Condições de corrida (*race conditions*).
- Problemas de sincronização.
- Operações executadas fora da ordem esperada.

Exemplo:

O usuário clica em excluir um registro enquanto outra operação está atualizando esse mesmo registro.

O software precisa garantir que as operações sejam tratadas de maneira consistente.

Para encontrar esses problemas, são utilizados testes de concorrência, simulação de múltiplas threads e análise de sincronização.

Em Java, ferramentas como JFR, Java Mission Control e testes automatizados com múltiplas threads podem ajudar bastante.



Exibir ao final um relatório completo. PARE. Commit.

## **8. Testes de banco de dados e integridade**

Mesmo que a interface funcione perfeitamente, o banco de dados pode possuir problemas que ainda não foram percebidos.

Alguns exemplos:

- Índices ausentes.
- Índices desnecessários.
- Consultas SQL ineficientes.
- Registros órfãos.
- Relacionamentos inconsistentes.
- Transações que não são revertidas corretamente.
- Operações que deixam dados parcialmente atualizados.
- Crescimento descontrolado de tabelas.

Você deve investigar principalmente:

**Integridade referencial:** garantir que relacionamentos entre tabelas continuem válidos.

**Consistência transacional:** garantir que operações relacionadas sejam concluídas integralmente ou revertidas.

**Query Performance:** identificar consultas que demoram mais do que deveriam.

**Database Growth:** acompanhar a evolução do tamanho do banco.

Uma boa prática é testar também situações de interrupção: o que acontece se o programa fechar inesperadamente durante uma gravação?

O banco precisa continuar íntegro.



Exibir ao final um relatório completo. PARE. Commit.

## **9. Benchmarking: medir antes e depois das otimizações**

Existe uma diferença entre melhorar o desempenho e simplesmente modificar o código esperando que ele fique melhor.

O benchmarking permite comparar resultados objetivos.

Por exemplo:

**Exemplo hipotético de otimização**

Tempo para carregar 10.000 registros

**Antes**

## **2,8 s**

**Depois**

## **0,7 s**

**Melhoria de desempenho**

# **75%**

Valores ilustrativos, não resultados de um software real.

Você pode fazer isso com:

- Tempo de inicialização.
- Tempo de carregamento de telas.
- Tempo de consultas ao banco.
- Consumo médio e máximo de RAM.
- Alocações de memória.
- Consumo de CPU.
- Tamanho da instalação.
- Tempo de resposta das operações.

Um cuidado: benchmarks precisam controlar fatores como aquecimento da JVM, compilação JIT, coleta de lixo e condições do ambiente. Uma medição isolada não é suficiente para concluir que houve melhoria.

Exibir ao final um relatório completo. PARE. Commit.

## **10. Testes de resiliência e recuperação**

Essa categoria verifica como o software reage quando algo dá errado fora do seu controle.

Em vez de testar apenas o funcionamento normal, você provoca falhas intencionalmente.

Exemplos:

| Situação simulada                  | O que verificar                                  |
| ---------------------------------- | ------------------------------------------------ |
| Sem conexão com internet           | O programa continua funcionando quando possível? |
| Banco indisponível                 | Apresenta erro controlado?                       |
| Disco cheio                        | Evita corromper arquivos?                        |
| Arquivo de configuração inválido   | Consegue identificar o problema?                 |
| Processo encerrado inesperadamente | Os dados permanecem íntegros?                    |
| API externa indisponível           | O software consegue se recuperar?                |
| Resposta inválida de uma API       | A aplicação trata corretamente?                  |
| Arquivo importado corrompido       | A importação falha sem comprometer outros dados? |

Uma técnica relacionada é o *Fault Injection*, na qual você introduz falhas artificialmente para verificar se o software consegue lidar com elas.



Exibir ao final um relatório completo. PARE. Commit.

# Sequência de execução

1. **Fase 1 — Baseline e diagnóstico**

   - Registrar consumo atual de RAM, CPU e disco.
   - Medir inicialização e operações principais.
   - Identificar dependências e arquitetura.
   - Estabelecer métricas de referência.

   Estabelecer o estado atual. Exibir ao final um relatório completo. PARE. Commit.

2. **Fase 2 — Análise estática**

   - Executar linters.
   - Executar analisadores de código.
   - Identificar vulnerabilidades.
   - Analisar dependências.
   - Verificar complexidade e duplicações.

   Encontrar problemas no código. Exibir ao final um relatório completo. PARE. Commit.

3. **Fase 3 — Profiling**

   - Analisar memória.
   - Analisar CPU.
   - Identificar operações lentas.
   - Investigar alocações excessivas.
   - Investigar possíveis memory leaks.

   Encontrar gargalos internos. Exibir ao final um relatório completo. PARE. Commit.

4. **Fase 4 — Testes automatizados avançados**

   - Regressão.
   - Stress testing.
   - Soak testing.
   - Fuzz testing.
   - Testes de concorrência.
   - Testes de integridade.

   Encontrar bugs difíceis de reproduzir. Exibir ao final um relatório completo. PARE. Commit.

5. **Fase 5 — Otimização**

   - Corrigir gargalos identificados.
   - Reduzir alocações desnecessárias.
   - Otimizar consultas.
   - Melhorar gerenciamento de arquivos.
   - Revisar cache.
   - Melhorar inicialização.

   Melhorar eficiência. Exibir ao final um relatório completo. PARE. Commit.

6. **Fase 6 — Validação pós-otimização**

   - Repetir os benchmarks.
   - Executar toda a regressão.
   - Comparar métricas anteriores e posteriores.
   - Verificar efeitos colaterais.
   - Confirmar estabilidade.

   Validar os resultados. Exibir ao final um relatório completo. PARE. Commit.

## **12. Uma prática que eu considero indispensável: observabilidade**

Existe uma diferença entre testar o software e conseguir entender o comportamento dele durante toda a sua vida útil.

É aqui que entra a observabilidade.

O ideal é que o software consiga registrar informações suficientes para investigar problemas sem depender de reproduzi-los manualmente.

Três pilares são fundamentais:

- **Logs:** registram acontecimentos, erros e operações relevantes.
- **Metrics:** registram valores numéricos, como consumo de memória, tempo de resposta e quantidade de operações.
- **Traces:** permitem acompanhar o caminho percorrido por uma operação entre diferentes componentes.

Por exemplo, quando uma tela demora 4 segundos para carregar, você deveria conseguir descobrir se o problema aconteceu durante a consulta ao banco, processamento dos dados ou renderização da interface.

Isso reduz consideravelmente o tempo necessário para investigar bugs difíceis.

# **13. Adicional

Um destaque adicional é o **Mutation Testing**, utilizando o PIT.

Ele verifica a qualidade real dos seus testes introduzindo pequenas alterações artificiais no código.

Por exemplo:

Seu código possui:

```
if (idade >= 18) {
    return true;
}
```

O PIT pode modificar temporariamente a condição para:

```
if (idade > 18) {
    return true;
}
```

Se seus testes continuarem passando, significa que provavelmente não existe um teste capaz de detectar essa alteração.

Isso revela uma deficiência na suíte de testes que a cobertura de código tradicional pode não mostrar.

Site: https://pitest.org/