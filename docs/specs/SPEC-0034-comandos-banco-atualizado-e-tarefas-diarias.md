---
id: SPEC-0034
title: Comandos, banco atualizado e tarefas diárias
tier: full
type: foundation
user_facing: false
security: [acesso]
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: [SPEC-0032, SPEC-0033]
consumes_contract: []
contract_version: 1
touches: ["src/Juker.Host/Cli/**", "src/Juker.Host/Testing/**", "src/BuildingBlocks/Juker.Infrastructure/Cli/**", "src/BuildingBlocks/Juker.Infrastructure/Jobs/**", "src/BuildingBlocks/Juker.Infrastructure/InfrastructureRegistration.cs", "src/BuildingBlocks/Juker.Infrastructure/Juker.Infrastructure.csproj", "tests/Juker.TestKit/JukerApiFactory.cs", "tests/Juker.TestKit/Admin/**", "tests/Juker.TestKit.E2E/**", "tests/Juker.BuildingBlocks.UnitTests/Jobs/**", "tests/Juker.BuildingBlocks.UnitTests/Cli/**", "tests/Juker.IntegrationTests/Cli/**", "tests/Juker.IntegrationTests/BuildingBlocks/OutboxTestHost.cs", "tests/Juker.E2ETests/Harness/**", "docs/testing.md"]
adrs: [ADR-0004, ADR-0025]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:18b65c3d616b8e0b8ad9caa852aa1660c6a2077be26ceb6f89bca777931b24b2;emendas=0
---

# SPEC-0034 — Comandos, banco atualizado e tarefas diárias

## 1. Visão Geral
O Juker ganha comandos para quem instala, sem tela: é assim que o bar e a equipe vão nascer. Ele também passa a atualizar os próprios dados quando liga, antes de atender alguém, e a fazer uma limpeza sozinho todo dia às 05:15. Para quem está no bar, nada muda ainda.

## 2. Motivação & Escopo
**Motivação:** no piloto há um bar só, criado por quem instala; um comando resolve em um minuto o que uma tela de cadastro levaria dias para fazer. E hoje ninguém atualiza o banco fora dos testes: o primeiro módulo com tabela não funcionaria no ar.

**Objetivos (dentro do escopo):**
- Comandos de administração no mesmo executável, com saída e erros separados e código de saída claro.
- Banco atualizado na subida e antes de cada comando, sem dois processos se atrapalharem.
- Tarefas diárias dos módulos, uma de cada vez, sem que a falha de uma pare as outras.
- Atalhos nos testes para rodar comando e tarefa, no host em memória e no E2E.

**Não-objetivos (fora do escopo):**
- Criar comando ou tarefa de verdade: `venue` e `staff` são da SPEC-0011, e cada módulo traz os seus.
- Mexer no `Program.cs`: os encaixes já estão lá (SPEC-0033).
- Cópia do banco e script de atualização (SPEC-0035).
- Avisar alguém quando uma tarefa falha: por enquanto, só o log.

## 3. Dependências
- **Implementações necessárias:** SPEC-0033 (encaixes `AdminCli` e `PrepareDatabaseAsync`, trava de `/_test/**`, erro `BAD_REQUEST` e os módulos de teste `outbox_test` e `plain_test`) e SPEC-0032 (pacote `System.CommandLine` 2.0.16).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — sem conta, chave ou serviço de fora.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O `Program.cs` já chama `AdminCli.IsRequested(args)`, `AdminCli.RunAsync(app, args)` e `app.PrepareDatabaseAsync()`, nessa ordem e logo depois do `Build()`, mas os três estão vazios. Valem o ADR-0004 (um schema e um `DbContext` por módulo) e o ADR-0025 (o Juker aplica as próprias migrations ao subir).

**Decisão:**
- Comandos com `System.CommandLine`. O executor fica no kit, e o terminal, a rota de teste e o `JukerApiFactory` usam o mesmo.
- Quatro padrões da biblioteca saem: `EnableDefaultExceptionHandler`, que escreve a pilha na tela; `ShowHelp` e `ShowTypoCorrections`, do `ParseErrorAction`, que põem ajuda e sugestões junto de um erro; e `ResponseFileTokenReplacer`, que leria `--name "@BarDoRock"` como nome de arquivo.
- As migrations rodam com um `pg_advisory_lock`, numa conexão só para ele, do primeiro ao último módulo. A trava do EF não basta: dois processos num banco vazio brigam para criar o schema. O limite de 30 s do Npgsql não vale para essa espera. No fim, `pg_advisory_unlock`: fechar a conexão só a devolve ao pool, com a trava ainda presa.
- As tarefas rodam num `BackgroundService` que espera com `Task.Delay` e o `TimeProvider` do host e só calcula o próximo horário no fim da rodada.
- O log do console inteiro vai para o stderr, também no servidor (`ConsoleLoggerOptions.LogToStandardErrorThreshold`): o stdout fica só com o resultado. `AdminCli.RunAsync` descarta o `app` antes de voltar, porque sem isso as últimas linhas de log se perdem.

**Justificativa:** um executável só não fica em versão diferente do servidor, e quem instala não tem um passo a mais para esquecer.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** programa separado para administrar (mais um arquivo para publicar e manter em dia); migrations por script antes de subir (passo que alguém esquece); agendador de tarefas como biblioteca ou no servidor (mais uma peça para uma rodada por dia).

**ADRs:** ADR-0004 e ADR-0025.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — um bar, uma rodada de limpeza por dia e comandos dados à mão.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** N/A — nenhum dado de pessoa é lido ou gravado aqui.
- **Disponibilidade e resiliência:** subir de novo não muda nada — IT-01; vários processos ao mesmo tempo não se atrapalham — IT-02; tarefa que falha não derruba o servidor nem as outras — UT-06.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** `juker admin <comando> [opções]` roda no mesmo executável do servidor, sem abrir porta, e termina com 0 ou 1.
Cada módulo registra os próprios comandos e tarefas diárias; esta spec não cria nenhum.
Ao subir, o Juker aplica as migrations de todos os módulos antes de atender; se não consegue, não sobe.
As tarefas diárias rodam 1 minuto depois da subida e todo dia às 05:15 de São Paulo.
Nos testes, `RunAdminAsync` roda um comando e `RunDailyJobsAsync` roda as tarefas.

```csharp
// Juker.Infrastructure.Cli — Command é o de System.CommandLine
public sealed record AdminConsole(TextReader In, TextWriter Out, TextWriter Error);
public interface IAdminCommand { Command Create(AdminConsole console); }
public static IServiceCollection AddAdminCommand<T>(this IServiceCollection services) where T : class, IAdminCommand;
// Juker.Infrastructure.Jobs
public interface IDailyJob { string Name { get; } Task RunAsync(CancellationToken cancellationToken); }
public static IServiceCollection AddDailyJob<T>(this IServiceCollection services) where T : class, IDailyJob;
// Juker.TestKit (JukerApiFactory) e Juker.TestKit.E2E (TestControlClient); cada projeto com o seu AdminResult
public sealed record AdminResult(int ExitCode, string Output, string Error);
public Task<AdminResult> RunAdminAsync(string[] args, string input = "");
public Task RunDailyJobsAsync();                                              // só no JukerApiFactory
public void UseSetting(string key, string value);                             // só no JukerApiFactory: configuração do teste, posta antes de o host subir

// Exemplo: o comando `dobro` dos testes. O que ele usar vem pelo construtor. Registro: AddAdminCommand<DoubleCommand>()
internal sealed class DoubleCommand : IAdminCommand
{
    public Command Create(AdminConsole console)
    {
        var n = new Option<int>("--n") { Description = "Número de 1 a 10", Required = true };
        n.Validators.Add(r => { if (r.GetValueOrDefault<int>() is < 1 or > 10) r.AddError("--n vai de 1 a 10."); });
        var command = new Command("dobro", "Mostra o dobro do número") { n };
        command.SetAction(async (parse, cancellationToken) =>
        {
            await console.Out.WriteLineAsync((parse.GetValue(n) * 2).ToString(CultureInfo.InvariantCulture));
            return 0;
        });
        return command;
    }
}
```

**Comandos**

| Caso | Saída | stdout | stderr |
|---|---|---|---|
| deu certo | 0 | o resultado | vazio, ou aviso do comando |
| `--help` e `<comando> --help` | 0 | a ajuda | vazio |
| sem comando | 1 | a lista de comandos | livre |
| comando desconhecido, opção que não existe, opção obrigatória que falta ou valor recusado | 1 | vazio | o erro |
| regra que recusou: o comando escreve o texto em `Error` e devolve 1 | 1 | o que o comando escreveu | o texto |
| exceção que ninguém tratou | 1 | o que o comando já escreveu | "Algo deu errado: {mensagem}" |

- `juker` é o executável do host: `dotnet Juker.Host.dll admin …` ou, no código, `dotnet run --project src/Juker.Host -- admin …`, com `ConnectionStrings__juker` apontando para o banco.
- `AdminCli.IsRequested` é verdadeiro quando o primeiro argumento é `admin`. Os comandos recebem o que vem depois dele; `RunAdminAsync` e a rota de teste também recebem os argumentos sem o `admin`.
- Antes de qualquer comando, `--help` incluído, `AdminCli.RunAsync` atualiza o banco. Se isso falha, o comando não roda e a falha sai como "Algo deu errado: {mensagem}", com saída 1.
- Cada execução tem um escopo de DI próprio, descartado no fim; os comandos e o que eles usam vêm dele. Comando que devolve outro número diferente de 0 sai com 1.
- A pilha da exceção vai para o log, nunca para `Error`. No terminal, as linhas de log também saem no stderr, e a tabela não as conta; em `RunAdminAsync` e na rota de teste, elas não aparecem em `Output` nem em `Error`.
- Os textos da biblioteca (opção que falta, comando desconhecido, ajuda) saem na língua da máquina, e nenhum teste confere a frase. Valor recusado por validação própria usa o texto em português do comando. Letra numa `Option<int>` também recebe o erro da biblioteca; quem quer o próprio texto lê a opção como `string` e converte.
- Valor que começa com `@` é texto comum.

**Banco atualizado (`PrepareDatabaseAsync`)**
- Aplica as migrations de cada módulo na ordem do registro, que é a do `ModuleCatalog`. A porta só abre depois do último.
- Outro processo já está atualizando: espera ele acabar, sem limite de tempo próprio, e segue.
- Abre o banco sempre que a chave é verdadeira, mesmo sem módulo com tabela.

| Falha | `InvalidOperationException` com |
|---|---|
| o banco não responde | "Não foi possível conectar ao banco: {mensagem}" |
| a migration de um módulo falha | "Não foi possível atualizar o banco do módulo venues: {mensagem}", com o schema no lugar de `venues` |

Na subida, a falha termina o processo com código diferente de 0 e a mensagem no stderr. Os módulos anteriores ficam atualizados e os seguintes nem começam. A senha do banco nunca aparece.

**Tarefas diárias**
- Primeira rodada 1 minuto depois da subida; as outras, todo dia às 05:15 de `America/Sao_Paulo`.
- Uma de cada vez, na ordem do registro, cada uma num escopo de DI próprio. Uma rodada nunca começa com outra em andamento.
- Falhou: registro de erro com o `Name` da tarefa e a exceção; as outras rodam e o servidor segue. Desligar o host cancela a tarefa em andamento, sem registro de erro.
- Rodar de novo no mesmo dia tem que dar o mesmo resultado: cada tarefa cuida disso.

**Configuração**

| Chave | Padrão | No `JukerApiFactory` | Quando é falsa |
|---|---|---|---|
| `Database:MigrateOnStartup` | verdadeira | falsa, porque o banco dele nasce migrado | não abre o banco nem aplica nada |
| `DailyJobs:Enabled` | verdadeira | falsa | nenhuma tarefa roda sozinha |

**Testes**
- `RunDailyJobsAsync` roda todas as tarefas uma vez, na ordem; se alguma falhou, lança no fim, com o `Name` dela.
- `UseSetting` depois de o host existir lança `InvalidOperationException`: "UseSetting deve ser chamado antes de o host ser criado (CreateClient/Services)."
- `/_test/cli`, só em E2E e com a trava da SPEC-0033, por POST: `{ "args": ["venue","--slug","rock"], "input": "" }` responde 200 `{ "exitCode": 0, "output": "…", "error": "" }`, também quando a saída é 1. `input` é opcional. Sem `args`, a própria rota devolve 400 `BAD_REQUEST`, porque a SPEC-0007 deixa o tratamento geral só para `/api/**`.
- `TestControlClient.RunAdminAsync` usa essa rota, dentro do servidor do E2E: o comando vê o relógio de teste.
- Adiantar o relógio do E2E não dispara tarefa: o temporizador segue o tempo real.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. O registro do executor, das tarefas e do log fica no `AddJukerInfrastructure`. `System.Console` só entra em `src/Juker.Host/Cli`, com a supressão do RS0030 e o motivo no próprio arquivo. O `docs/testing.md` ganha: `RunAdminAsync`, `RunDailyJobsAsync` e `UseSetting`; as duas chaves, que ficam falsas em todo teste que sobe o host sem o `JukerApiFactory` e não é sobre elas; a linha de `/_test/cli`; e as regras da SPEC-0033 para `/_test/**` (só da própria máquina, sem `X-Forwarded-For`, `seconds` de 1 a 31.536.000).

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas. O nome dos dois executores do kit também é livre.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Servidor do E2E continua subindo | AppHost com banco vazio | pronto e com as páginas abertas | CH-01 |
| Próximo horário | cinco instantes, antes, em cima e depois das 05:15 | o 05:15 seguinte | UT-01 |
| Códigos de saída | dez jeitos de chamar | 0 só quando deu certo ou pediu ajuda | UT-02 |
| Argumento recusado | desconhecido, faltando ou fora da faixa | stdout vazio e o erro no stderr | UT-02 |
| Entrada, resultado e aviso | texto na entrada e valor com `@` | cada um no seu lugar | UT-03 |
| Comando que quebra | exceção "disco cheio" | "Algo deu errado: disco cheio", saída 1 e pilha no log | UT-04 |
| Escopo por execução | duas execuções | serviço novo em cada uma, descartado no fim | UT-05 |
| Tarefa que falha | a segunda de três | as três rodam; erro no log com o nome | UT-06 |
| Servidor desligando | no meio da primeira tarefa | as outras não rodam; nenhum erro no log | UT-06 |
| Banco vazio | dois módulos de teste, sem a chave | tabelas criadas antes da primeira resposta | IT-01 |
| Banco em dia | segunda subida | nada muda | IT-01 |
| Chave do banco falsa | banco vazio | sobe sem criar nada | IT-01 |
| Vários processos ao mesmo tempo | quatro hosts num banco vazio | todos sobem; cada migration aplicada uma vez | IT-02 |
| Migration que falha | tabela já criada à mão | não sobe; mensagem com o módulo; os seguintes nem começam | IT-03 |
| Banco fora do ar | porta fechada | não sobe; mensagem sem a senha | IT-03 |
| Comando num processo de verdade | porta do servidor já ocupada | funciona; resultado no stdout e log no stderr | IT-04 |
| Comando com o banco fora do ar | porta fechada | saída 1 e a mensagem | IT-04 |
| Horário das tarefas | sem a chave, relógio falso, dois dias | 1 minuto depois da subida e às 05:15 | IT-05 |
| Chave das tarefas falsa | relógio falso, dois dias | nenhuma roda | IT-05 |
| Atalhos do `JukerApiFactory` | comando e tarefas postos pelo teste | resultado completo; tarefa que falha faz o teste falhar | IT-06 |
| Configuração tarde demais | `UseSetting` depois de o host existir | `InvalidOperationException` com o texto da seção 6 | IT-06 |
| Rota de comando | saída 0, saída 1 e corpo sem `args` | 200, 200 e 400 | IT-07 |
| Rota de comando fora do E2E ou de outra máquina | `Staging`, `Production`, `X-Forwarded-For` e `203.0.113.7` | 404 e o comando não roda | IT-07 |
| Comando no E2E | `TestControlClient` no AppHost | 0 com a ajuda; 1 com o erro | IT-08 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | mandar um comando pela internet para o servidor do bar, em `Production` | 404 e nada roda; em E2E, da própria máquina, 200 | v5.0.0-8.2.1 | IT-07 |
| AB-02 | acesso | mandar um comando ao servidor de teste de outra máquina ou passando por um proxy | 404 e nada roda; direto da própria máquina, 200 | regra do produto | IT-07 |
| AB-03 | acesso | derrubar o banco para ler a senha dele na mensagem de erro | a mensagem não tem a senha; com o banco no ar, o mesmo comando funciona | v5.0.0-16.5.1 | IT-03, IT-04 |

### 6.3 Propriedades
Nenhuma — são poucos casos, todos escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- **CH-01** — Dado o `Juker.AppHost` no ambiente E2E, com o banco vazio, quando rodam os testes que já existem em `HarnessTests`, então o servidor fica pronto e as páginas abrem, antes e depois desta spec. Eles ganham também a tag `SPEC-0034:CH-01`.

### 7.2 Testes Unitários
UT-02 e UT-03 usam comandos de prova: `dobro` (opção obrigatória `--n`, de 1 a 10, com o erro "--n vai de 1 a 10."), `recusa` (escreve "Não achei esse bar." em `Error` e devolve 1), `sete` (devolve 7) e `eco` (repete a entrada e o `--name` no resultado e escreve "eco pronto" em `Error`).
- **UT-01** — Dado os instantes 2030-01-01 07:00:00, 08:14:59 e 08:15:00, 2030-01-02 02:00:00 e 2030-12-31 12:00:00 UTC, quando o próximo horário é calculado, então dão 2030-01-01 08:15 nos dois primeiros, 2030-01-02 08:15 nos dois seguintes e 2031-01-01 08:15 UTC no último, sempre 05:15 em São Paulo.
- **UT-02** — Dado os comandos de prova, quando rodam `dobro --n 4`, `--help` e `dobro --help`, então a saída é 0, com `8` e com a ajuda no stdout; quando rodam `recusa`, `sete`, `dobo`, `dobro`, `dobro --n 11`, `dobro --x 1` e nenhum argumento, então é 1: em `dobo` e nos três `dobro` o stdout fica vazio e o stderr não, em `dobro --n 11` ele traz "--n vai de 1 a 10.", e sem argumento o stdout lista os quatro comandos.
- **UT-03** — Dado o `eco` com a entrada "linha 1", quebra de linha e "linha 2", quando roda com `--name "@BarDoRock"`, então `Output` traz as duas linhas e `@BarDoRock`, e `Error` traz só "eco pronto".
- **UT-04** — Dado um comando que escreve `parte 1` e lança `InvalidOperationException("disco cheio")`, quando roda, então a saída é 1, `Output` tem `parte 1`, `Error` é só "Algo deu errado: disco cheio" e o log ganha um erro com a exceção.
- **UT-05** — Dado um comando que usa um serviço descartável registrado por escopo, quando roda duas vezes, então cada execução recebe um serviço novo, descartado quando ela termina.
- **UT-06** — Dado três tarefas que anotam começo, fim e o serviço de escopo que receberam, com a segunda lançando exceção, quando a rodada acontece, então as três rodam na ordem do registro, sem sobrepor, cada uma com o seu serviço, e o log tem um erro só, com o nome da segunda; e com a rodada cancelada no meio da primeira, as outras não rodam e o log não ganha erro.

### 7.3 Testes de Integração
- **IT-01** — Dado um banco sem os schemas `outbox_test` e `plain_test` e o host com esses dois módulos, quando ele sobe sem a chave `Database:MigrateOnStartup`, então as tabelas dos dois existem quando `/health/live` responde; uma segunda subida deixa o histórico igual; e, em outro banco, com a chave falsa, o host sobe e os schemas não existem.
- **IT-02** — Dado quatro hosts com os mesmos dois módulos e um banco vazio, quando sobem ao mesmo tempo, então os quatro respondem 200 em `/health/live` e cada migration aparece uma vez no histórico do seu módulo.
- **IT-03** — Dado uma tabela do `plain_test` já criada à mão, quando o host sobe com `outbox_test` e depois `plain_test`, então a criação do host falha com uma mensagem que começa com "Não foi possível atualizar o banco do módulo plain_test: " e o `outbox_test` está atualizado; na ordem inversa, em outro banco igual, o schema `outbox_test` não existe; e com o banco numa porta fechada ela começa com "Não foi possível conectar ao banco: " e não tem a senha.
- **IT-04** — Dado o `Juker.Host` rodando como processo, com um banco de teste e `ASPNETCORE_URLS` numa porta já ocupada, quando recebe `admin --help`, então sai com 0, com a ajuda no stdout e a linha de log do banco (seção 8) só no stderr; com `admin nada`, sai com 1 e stdout vazio; e com o banco numa porta fechada, `admin --help` sai com 1 e o stderr traz "Algo deu errado: Não foi possível conectar ao banco: ", sem a senha.
- **IT-05** — Dado o host sem a chave `DailyJobs:Enabled`, o relógio falso em 2030-01-01 12:00 UTC e duas tarefas que anotam a hora, quando o relógio anda 59 s, mais 1 s, e depois até 2030-01-02 08:14:59 e 08:15:00 UTC, então nada roda nos dois pontos anteriores à hora, e as duas rodam às 12:01:00 do dia 1 e às 08:15:00 do dia 2, na ordem do registro; com a chave falsa, nenhuma roda.
- **IT-06** — Dado um `JukerApiFactory` com `UseSetting("Teste:Chave", "valor")`, o comando `dobro` e duas tarefas, a primeira com falha, postos por `ConfigureServices`, quando `RunAdminAsync(["dobro", "--n", "4"])` é chamado, então volta 0, `8` em `Output` e `Error` vazio; e quando `RunDailyJobsAsync()` é chamado, então as duas rodam e ele lança uma exceção com o nome da primeira; a configuração do host tem `Teste:Chave` igual a `valor`; e `UseSetting` chamado depois de o host existir lança `InvalidOperationException` com o texto da seção 6.
- **IT-07** — Dado o host em E2E com o `dobro`, quando `/_test/cli` recebe `dobro --n 4`, `dobro --n 11` e um corpo sem `args`, então responde 200 com `exitCode` 0 e `8`, 200 com `exitCode` 1 e o texto em `error`, e 400 `BAD_REQUEST`; em `Staging` e em `Production`, e em E2E com `X-Forwarded-For` ou vindo de `203.0.113.7`, responde 404 e o comando não roda.
- **IT-08** — Dado o `Juker.AppHost` no ambiente E2E (categoria `E2E`), quando `Control.RunAdminAsync(["--help"])` e `Control.RunAdminAsync(["nada"])` são chamados, então voltam 0 com a ajuda em `Output` e 1 com o erro em `Error`.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — aqui não há tela; as jornadas são provadas na SPEC-0021, SPEC-0023 e SPEC-0024.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade.

**Dublês e dados de teste:** comandos e tarefas de prova escritos nos testes; os módulos do fixture `TestModules.Outbox`, da SPEC-0033. IT-01 a IT-07 ficam em `tests/Juker.IntegrationTests/Cli`. No IT-01 e no IT-05 o host nasce de um `WebApplicationFactory<ModuleDescriptor>` sem as duas chaves, para provar o padrão. O IT-04 roda o `Juker.Host.dll` da pasta de saída dos testes num `Process` próprio, porque o `DotnetWithEnvironment` junta stdout e stderr. No IT-05, um `TimeProvider` de teste repassa tudo a um `FakeTimeProvider` e avisa cada temporizador criado: o teste espera esse aviso antes de adiantar o relógio, senão a rodada seguinte se perde. Quem sobe o host em `Production`, inclusive o processo do IT-04, informa `Juker:PublicUrl=https://juker.test` e `Juker:Contact=teste`, que a SPEC-0009 e a SPEC-0024 passam a exigir.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela nova; as migrations são as de cada módulo.
- **Compatibilidade:** o host passa a precisar do banco no ar para subir. O log do servidor sai do stdout e vai para o stderr.
- **Observabilidade:** uma linha de informação cada vez que o banco é conferido, com quantas migrations foram aplicadas (também quando é 0), e uma por tarefa terminada, com nome e duração; erro no log para comando que quebra e tarefa que falha.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: comandos**
- [x] CH-01 com a tag `SPEC-0034:CH-01`, passando antes de qualquer mudança
- [x] Red: UT-02 a UT-05 com a tag `SPEC-0034:<ID>`, falhando porque o executor não existe
- [x] Green: `AdminConsole`, `IAdminCommand`, `AddAdminCommand`, o executor e o log no stderr
- [x] Refactor e validação (G2/G3)

**Fase 2: banco atualizado**
- [x] Red: IT-01 a IT-04, falhando porque os encaixes estão vazios
- [x] Green: `PrepareDatabaseAsync`, `AdminCli` e a chave do banco no `JukerApiFactory`
- [x] Refactor e validação (G2/G3)

**Fase 3: tarefas diárias**
- [x] Red: UT-01, UT-06 e IT-05, falhando porque nada roda sozinho
- [x] Green: `IDailyJob`, `AddDailyJob`, o executor, o serviço em segundo plano e a chave das tarefas no `JukerApiFactory`
- [x] Refactor e validação (G2/G3)

**Fase 4: atalhos de teste e documentação**
- [x] Red: IT-06, IT-07 e IT-08, falhando porque os atalhos e a rota não existem
- [x] Green: `RunAdminAsync`, `RunDailyJobsAsync`, `UseSetting`, `/_test/cli`, `TestControlClient` e `docs/testing.md`
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [x] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 11/14: unit_venues exit 0 (verde: duration: 518ms); unit_sessions exit 0 (verde: duration: 308ms); unit_catalog exit 0 (verde: duration: 357ms); unit_queue exit 0 (verde: duration: 308ms); unit_playback exit 0 (verde: duration: 319ms); unit_kit exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 30s 288ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 1s 814ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — 8b14b8d | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:08.00); suítes afetadas 11/14: unit_venues exit 0 (duration: 465ms); unit_sessions exit 0 (duration: 313ms); unit_catalog exit 0 (duration: 294ms); unit_queue exit 0 (duration: 312ms); unit_playback exit 0 (duration: 295ms); unit_kit exit 0 (duration: 1s 059ms); it_produto exit 0 (duration: 5s 172ms); harness exit 0 (duration: 1m 31s 626ms); e2e exit 0 (duration: 27s 237ms); arquitetura exit 0 (duration: 1s 812ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — 5883255 | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 1s 857ms) — 5883255 | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 5883255 (0 blocker, 0 major, 3 minor) — 5883255 | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:15.55); test exit 0 (duration: 1m 59s 187ms); test_integration exit 0 (duration: 1m 56s 094ms); test_e2e exit 0 (duration: 23s 888ms); arch_test exit 0 (duration: 2s 102ms); security_scan exit 0 ([90m11:41AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 665e17b | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — a54c513 (árvore suja) | 2026-12-25 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T14:36:05Z | review | minor | desligamento-sem-teste | Nenhum teste desliga o host com uma tarefa diária no meio (DailyJobService.cs:17): o UT-06 cancela só o DailyJobRunner. O código está certo; falta o caso que descarta o host e confere o cancelamento |  |  |  |
| ACH-02 | 2026-12-25T14:36:05Z | review | minor | segredo-sem-teste | Connection string ausente ou malformada não tem teste automático (DatabaseUpdater.cs:41-54): sem o catch, a mensagem do Npgsql poderia citar um pedaço da senha. Conferido à mão com cinco textos malformados: a senha não aparece |  |  |  |
| ACH-03 | 2026-12-25T14:36:05Z | review | minor | args-do-comando-na-configuracao | Program.cs:9 (já existia, fora do touches) entrega os argumentos do comando ao CreateBuilder: 'juker admin nada -x=1' termina com 134 e a pilha, em vez de saída 1 e só o erro. Só com opção curta e sinal de igual; até corrigir, não criar opção curta |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O servidor atualiza o próprio banco antes de atender, mesmo com mais de uma cópia subindo junto, e não sobe se a atualização falhar. O dono do servidor roda comandos com `juker admin`, com resultado, erro e código de saída separados. Os módulos já podem registrar tarefas diárias, que rodam 1 minuto depois da subida e às 05:15 de São Paulo. Os testes têm atalhos para rodar comandos e tarefas.

### Como foi feito
Testes em `64444f4`, `618b263` (esqueleto), `f5a9b5f`, `8356bf0` e `8b14b8d`; código em `65e4419`, `d1e58c8`, `7eb6542` e `5883255`.

- `AdminCommandRunner` é o executor único do terminal, da rota de teste e do `JukerApiFactory`.
- `DatabaseUpdater` usa uma trava do Postgres em conexão própria, sem limite de tempo, solta mesmo quando a migration falha.
- Cada tarefa diária roda no seu escopo: uma que falha não para as outras.
- O log do console vai inteiro para o stderr, e o stdout fica só com o resultado do comando.
- O `touches` ganhou `OutboxTestHost.cs`: esse host de teste usa relógio falso e precisava das tarefas desligadas. O contrato não mudou.
- Connection string ausente ou malformada tem mensagem própria, para a do Npgsql não citar pedaços da senha.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | O servidor fica pronto e as páginas abrem, antes e depois desta spec. Eles ganham também a tag `SPEC-0034:CH-01` | PASS | `HarnessTests.cs`; CI 51801422221 do PR 28 |
| UT-01 | Dão 2030-01-01 08:15 nos dois primeiros, 2030-01-02 08:15 nos dois seguintes e 2031-01-01 08:15 UTC no último, sempre 05:15 em São Paulo | PASS | `DailyScheduleTests.cs`; CI 51801422221 do PR 28 |
| UT-02 | A saída é 0, com `8` e com a ajuda no stdout; quando rodam `recusa`, `sete`, `dobo`, `dobro`, `dobro --n 11`, `dobro --x 1` e nenhum argumento, então é 1: em `dobo` e… | PASS | `AdminCommandRunnerTests.cs`; CI 51801422221 do PR 28 |
| UT-03 | `Output` traz as duas linhas e `@BarDoRock`, e `Error` traz só "eco pronto" | PASS | `AdminCommandRunnerTests.cs`; CI 51801422221 do PR 28 |
| UT-04 | A saída é 1, `Output` tem `parte 1`, `Error` é só "Algo deu errado: disco cheio" e o log ganha um erro com a exceção | PASS | `AdminCommandRunnerTests.cs`; CI 51801422221 do PR 28 |
| UT-05 | Cada execução recebe um serviço novo, descartado quando ela termina | PASS | `AdminCommandRunnerTests.cs`; CI 51801422221 do PR 28 |
| UT-06 | As três rodam na ordem do registro, sem sobrepor, cada uma com o seu serviço, e o log tem um erro só, com o nome da segunda; e com a rodada cancelada no meio da… | PASS | `DailyJobRunnerTests.cs`; CI 51801422221 do PR 28 |
| IT-01 | As tabelas dos dois existem quando `/health/live` responde; uma segunda subida deixa o histórico igual; e, em outro banco, com a chave falsa, o host sobe e os schemas… | PASS | `DatabasePreparationTests.cs`; CI 51801422221 do PR 28 |
| IT-02 | Os quatro respondem 200 em `/health/live` e cada migration aparece uma vez no histórico do seu módulo | PASS | `DatabasePreparationTests.cs`; CI 51801422221 do PR 28 |
| IT-03 | A criação do host falha com uma mensagem que começa com "Não foi possível atualizar o banco do módulo plain_test: " e o `outbox_test` está atualizado; na ordem… | PASS | `AdminProcessTests.cs`, `DatabasePreparationTests.cs`; CI 51801422221 do PR 28 |
| IT-04 | Sai com 0, com a ajuda no stdout e a linha de log do banco (seção 8) só no stderr; com `admin nada`, sai com 1 e stdout vazio; e com o banco numa porta fechada,… | PASS | `AdminProcessTests.cs`; CI 51801422221 do PR 28 |
| IT-05 | Nada roda nos dois pontos anteriores à hora, e as duas rodam às 12:01:00 do dia 1 e às 08:15:00 do dia 2, na ordem do registro; com a chave falsa, nenhuma roda | PASS | `DailyJobsHoursTests.cs`; CI 51801422221 do PR 28 |
| IT-06 | Volta 0, `8` em `Output` e `Error` vazio; e quando `RunDailyJobsAsync()` é chamado, então as duas rodam e ele lança uma exceção com o nome da primeira; a configuração… | PASS | `FactoryShortcutsTests.cs`; CI 51801422221 do PR 28 |
| IT-07 | Responde 200 com `exitCode` 0 e `8`, 200 com `exitCode` 1 e o texto em `error`, e 400 `BAD_REQUEST`; em `Staging` e em `Production`, e em E2E com `X-Forwarded-For` ou… | PASS | `CommandRouteTests.cs`; CI 51801422221 do PR 28 |
| IT-08 | Voltam 0 com a ajuda em `Output` e 1 com o erro em `Error` | PASS | `AdminCommandTests.cs`; CI 51801422221 do PR 28 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — quatro hosts sobem juntos no mesmo banco sem erro e a espera passa do limite por comando (IT-02)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Ficam registrados: falta teste para o desligamento no meio de uma tarefa (ACH-01) e para a connection string malformada (ACH-02), os dois conferidos só por leitura ou à mão; e `juker admin` com opção curta seguida de `=` termina com a pilha do erro (ACH-03), a corrigir numa spec que mexa no `Program.cs`. Até lá, os comandos não têm opção curta.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 28, com merge commit.

### Pendências
Nenhuma spec nova. Ficam registrados: falta teste para o desligamento no meio de uma tarefa (ACH-01) e para a connection string malformada (ACH-02), os dois conferidos só por leitura ou à mão; e `juker admin` com opção curta seguida de `=` termina com a pilha do erro (ACH-03), a corrigir numa spec que mexa no `Program.cs`. Até lá, os comandos não têm opção curta.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
