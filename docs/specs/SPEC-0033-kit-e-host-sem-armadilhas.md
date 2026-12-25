---
id: SPEC-0033
title: Kit e host sem armadilhas
tier: full
type: foundation
user_facing: false
security: [acesso]
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: [SPEC-0031]
consumes_contract: []
contract_version: 1
touches: ["src/BuildingBlocks/**", "src/Juker.Host/**", "src/Aspire/Juker.ServiceDefaults/**", "tests/Juker.BuildingBlocks.UnitTests/**", "tests/fixtures/**", "tests/Juker.IntegrationTests/BuildingBlocks/**", "tests/Juker.IntegrationTests/Tooling/**", "tests/Juker.IntegrationTests/Testing/**", "tests/Juker.IntegrationTests/Host/**", "tests/Juker.ArchitectureTests/PublicApi/**"]
adrs: [ADR-0004, ADR-0006, ADR-0022, ADR-0023]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:50e21b1ccd8eb21f8713848d48dfef7c46c061775395a1485a61853487d4d42e;emendas=0
---

# SPEC-0033 — Kit e host sem armadilhas

## 1. Visão Geral
Acerta a base do Juker antes das telas. Um bar nunca enxerga dado de outro, nem por engano de quem programa. Quando algo dá errado, quem está no celular vê uma mensagem simples, sem segredo do sistema. E as portas que só servem para teste ficam trancadas para quem vem de fora.

## 2. Motivação & Escopo
**Motivação:** o código de base tem defeitos que hoje não aparecem, porque nenhum módulo tem tabela nem rota. O primeiro módulo de verdade esbarra em todos. Consertar uma vez, aqui, evita que cada spec conserte de um jeito.

**Objetivos (dentro do escopo):**
- Separação entre bares pronta para usar: um bar por requisição e filtro que não apaga outro filtro.
- Outbox desligado por padrão, sem tabela, sem consulta e sem evento perdido em silêncio.
- Módulo mal configurado derruba a subida com o erro verdadeiro; os logs do EF voltam.
- Erro de API sempre no mesmo formato e sem detalhe interno.
- Encaixes vazios no `Program.cs`, para a SPEC-0009 e a SPEC-0034 mexerem só nas próprias pastas.
- `/_test/**` só para quem está na própria máquina.

**Não-objetivos (fora do escopo):**
- Corrigir os oito defeitos do outbox listados no ADR-0023: é trabalho da primeira spec que precisar de evento.
- Página HTML de erro (SPEC-0007), sessões e negar por padrão (SPEC-0009), comandos, migrations na subida e tarefas diárias (SPEC-0034).
- Atualizar a seção `/_test/*` do `docs/testing.md`: a SPEC-0034 muda a mesma seção e leva as regras daqui.

## 3. Dependências
- **Implementações necessárias:** SPEC-0031 (`ConfigureServices` no `JukerApiFactory`, pasta `Migrations` como código gerado e foto de API só do `Juker.SharedKernel`).
- **Contratos consumidos:** N/A — usa a implementação da spec acima.
- **Pré-requisitos externos:** N/A — sem conta, chave ou serviço de fora.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Os defeitos, com o arquivo (em `src/`) e o efeito:
- `BuildingBlocks/Juker.Infrastructure/Conventions/TenantQueryFilterConvention.cs`: o filtro por bar não tem nome e apaga, calado, o filtro do próprio módulo;
- `BuildingBlocks/Juker.Infrastructure/InfrastructureRegistration.cs`: ninguém registra `ITenantContext`, e a primeira requisição de um módulo com banco falha;
- no mesmo arquivo, `GetSchemaForContext` engole o erro do construtor e o módulo grava no schema `public`;
- no mesmo arquivo, `UseApplicationServiceProvider(null)` cala os logs do EF;
- `BuildingBlocks/Juker.Infrastructure/ModuleDbContext.cs` e `Outbox/OutboxProcessor.cs`: todo módulo ganha as tabelas do outbox e é consultado a cada 500 ms;
- `BuildingBlocks/Juker.Infrastructure/Conventions/SnakeCaseNamingConvention.cs`: `Settings_MaxQueue` vira `settings__max_queue`;
- `Juker.Host/Program.cs`: erro inesperado responde 500 sem corpo e sem código;
- `Juker.Host/Testing/E2ETestingSupport.cs`: em E2E, `/_test/**` atende qualquer máquina, e `seconds` enorme dá 500.

**Decisão:**
- `TenantScope` entra no DI com `TryAdd`, um por escopo, e `ITenantContext` devolve o mesmo objeto. Quem registrou um `ITenantContext` antes do kit fica com o seu, como os testes do outbox fazem.
- O filtro por bar usa os filtros com nome do EF Core 10. O schema e o `UsesOutbox` são lidos uma vez, ao registrar o módulo. O `OutboxSaveChangesInterceptor` só toca na tabela do outbox quando a opção está ligada.
- Os erros passam por `UseExceptionHandler` com um `IExceptionHandler` do host, em `src/Juker.Host/Errors/`. Duas armadilhas do .NET 10: o log some quando o `IExceptionHandler` trata a exceção, então ele mesmo escreve o log; e `RouteHandlerOptions.ThrowOnBadRequest` só vem ligado em desenvolvimento, então o host liga sempre e usa o status da `BadHttpRequestException`.
- A trava de `/_test/**` é um middleware, para recusar antes de a rota rodar e de alguém ler o corpo.
- Com os logs de volta, um host não pode criar o próprio provedor interno do EF: depois de 20 no mesmo processo, o EF dá erro, e os testes sobem mais do que isso.

**Justificativa:** os defeitos estão no caminho de todos os módulos; consertados no kit e no host, valem para os cinco.

**Desvio do padrão existente:** `ValidateOnBuild` fica desligado também em desenvolvimento, onde o .NET o liga sozinho. Os módulos entram um por vez e o host precisa subir sem os que faltam. A SPEC-0036 liga de volta.

**Alternativas descartadas:** deixar trocar de bar no meio da requisição (abre brecha para misturar dados); apagar o outbox (ADR-0023); confiar só no proxy para fechar `/_test/**` (não vale quando alguém publica a porta direto).

**ADRs:** ADR-0004, ADR-0006, ADR-0022 e ADR-0023.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** com o bar vazio, módulo sem outbox não recebe nenhuma consulta — IT-01.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** o log do EF não leva valor de parâmetro das consultas — IT-04.
- **Disponibilidade e resiliência:** módulo mal configurado falha na subida, e não na primeira requisição — UT-04.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** cada requisição fica presa a um bar só, e consulta sem bar falha em vez de misturar dados.
O módulo só tem outbox se pedir; sem pedir, levantar um evento é erro na hora.
Falha inesperada responde 500 `UNEXPECTED` e JSON inválido responde 400 `BAD_REQUEST`, sem detalhe interno.
O `Program.cs` ganha encaixes que não fazem nada até a SPEC-0009 e a SPEC-0034.
`/_test/**` só responde à própria máquina, e o ambiente E2E não sobe com endereço público.

```csharp
// Juker.SharedKernel: os dois novos no fim, sem mudar o número dos outros
public enum ErrorType { Validation, NotFound, Conflict, Forbidden, BusinessRule, Unauthorized, TooManyRequests, Unavailable }
// Juker.Infrastructure
public sealed class TenantScope : ITenantContext { public VenueId? VenueId { get; } public void Use(VenueId venue); }
public abstract class ModuleDbContext : DbContext { protected virtual bool UsesOutbox => false; }   // os outros membros ficam iguais
```

**Bar da requisição**
- `TenantScope` e `ITenantContext` são o mesmo objeto, um por escopo de DI. Começa sem bar.
- `Use` com o mesmo bar não faz nada. Com outro bar lança `InvalidOperationException` "Esta requisição já está no bar X.", com o id do bar atual no lugar de X, e o bar atual continua valendo.
- O filtro lê o bar na hora da consulta: `Use` pode vir depois de o `DbContext` ser criado.
- Consulta a entidade de bar, sem bar no escopo, lança `TenantNotResolvedException` sem abrir conexão.
- O filtro se chama `"Tenant"`. `IgnoreQueryFilters(["Tenant"])` tira só ele. O filtro do próprio módulo precisa de nome e vale junto; sem nome, a montagem do modelo falha com `InvalidOperationException`.

**Outbox por opção**
- `UsesOutbox` é fixo por classe e falso por padrão. Ligado, tudo segue como hoje; o `OutboxTestDbContext` liga.
- Desligado: `outbox_messages` e `inbox_messages` não existem no modelo nem nas migrations, e o dispatcher e o `DrainOutboxAsync` pulam o módulo.
- Desligado, `Raise` seguido de `SaveChanges` lança `InvalidOperationException` antes de abrir conexão, e nada é gravado: "O módulo venues levantou um evento, mas o outbox dele está desligado (UsesOutbox).", com o schema do módulo no lugar de `venues`.

**Módulo com banco**
- `AddModuleDbContext<T>()` pede um construtor público que receba as opções do EF e o `ITenantContext`. Se ele falha, a exceção original derruba a subida, com o tipo e a mensagem dela. Se ele não existe, `InvalidOperationException` com o nome da classe.
- Os logs do EF vão para o log do host. O `appsettings.json` põe `Microsoft.EntityFrameworkCore` em `Warning`, para não escrever cada SQL.
- Nomes no banco: `Settings_MaxQueue` vira `settings_max_queue` e `VenueId` vira `venue_id`. Nenhuma tabela, coluna ou índice do modelo tem `__`.

**Respostas de erro**

| Situação | Status | `code` | `title` |
|---|---|---|---|
| exceção que ninguém tratou | 500 | `UNEXPECTED` | "Algo deu errado. Tente de novo." |
| corpo ausente, JSON malformado, tipo errado ou valor de enum desconhecido | 400 | `BAD_REQUEST` | "Dados inválidos." |
| `Result` com `TooManyRequests` | 429 | o do erro | o texto do erro |
| `Result` com `Unavailable` | 503 | o do erro | o texto do erro |

- As duas primeiras saem em `application/problem+json`, iguais em todos os ambientes, sem mensagem da exceção, nome de classe, pilha nem caminho de arquivo. A SPEC-0007 troca a resposta por página nos endereços fora de `/api/**`.
- A exceção que ninguém tratou deixa um registro de erro no log, com a pilha. O 400 não deixa registro de erro.
- Os outros `ErrorType` e os status que o ASP.NET dá sozinho (404, 405, 413 e 415) não mudam.
- Enum em JSON é texto em `camelCase`, na entrada e na saída: `SkippedByStaff` é `"skippedByStaff"`. Número no lugar do texto é valor desconhecido.

**Encaixes no `Program.cs`.** O que já existe fica; os novos entram nesta ordem:

| Ordem | Chamada | Onde mora | O que faz nesta spec |
|---|---|---|---|
| 1 | `builder.AddJukerSecurity()`, depois de `AddJukerModules` | `src/Juker.Host/Security` | nada; a SPEC-0009 preenche |
| 2 | `if (AdminCli.IsRequested(args)) return await AdminCli.RunAsync(app, args);`, logo depois de `builder.Build()` | `src/Juker.Host/Cli` | `IsRequested` é sempre falso; a SPEC-0034 preenche |
| 3 | `await app.PrepareDatabaseAsync();` | `src/Juker.Host/Cli` | nada; a SPEC-0034 preenche |
| 4 | tratamento de erro e, só em E2E, a trava de `/_test/**` | livre | o que está nesta seção |
| 5 | `app.UseJukerSecurity()`, antes de qualquer `Map…` | `src/Juker.Host/Security` | nada; a SPEC-0009 preenche |

- `AddJukerSecurity` estende `WebApplicationBuilder`; `UseJukerSecurity` e `PrepareDatabaseAsync` estendem `WebApplication`. `AdminCli.RunAsync(WebApplication app, string[] args)` devolve `Task<int>`, o código de saída do processo.
- Com os encaixes vazios, o host sobe e atende como hoje.
- `UseDefaultServiceProvider`: `ValidateScopes` só em `Development` e `ValidateOnBuild = false` sempre, com um comentário que cita a SPEC-0036.
- `/_test/**`, `/_diag/**` e `/health/**` declaram `AllowAnonymous`.

**Rotas de teste (só em E2E)**

| Conexão | `X-Forwarded-For` | Resposta de `/_test/**` |
|---|---|---|
| `127.0.0.1`, `::1`, `::ffff:127.0.0.1` ou sem endereço (servidor de teste em memória) | ausente | a da rota |
| outro endereço, como `203.0.113.7` e `172.18.0.1` | ausente | 404 |
| qualquer | presente | 404 |

- O 404 vale para qualquer método, corpo e endereço sob `/_test`, e a rota não roda.
- E2E com `Juker:PublicUrl` preenchida: o host não sobe e lança `InvalidOperationException` "O ambiente E2E não pode ter Juker:PublicUrl: ele abre rotas de teste sem senha."
- `/_test/clock/advance` aceita `seconds` de 1 a 31.536.000 (um ano), com ou sem fração. Fora disso: 400 `BAD_REQUEST`, com "Informe de 1 a 31.536.000 segundos." em `errors.seconds`, e o relógio não anda.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. Nos testes:
- `tests/fixtures/TestModules.Outbox` ganha um segundo `DbContext`, sem outbox, no schema `plain_test`, com migration própria e uma entidade de bar que tem o filtro `"Removed"`. É o "módulo sem outbox" dos testes.
- Quem sobe o host sem o `JukerApiFactory` (`ComposedModulesRegistrationTests`, `DiagnosticsModulesTests`, `HostEnvironmentFactory` e os testes novos) já define `Database:MigrateOnStartup=false` e `DailyJobs:Enabled=false` e, em `Production`, `Juker:PublicUrl=https://juker.test` e `Juker:Contact=teste`. São chaves das SPEC-0034, SPEC-0009 e SPEC-0024, que não mexem nesses arquivos; hoje não mudam nada neles.
- `Juker.SharedKernel.approved.txt` ganha os dois valores de `ErrorType`.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Módulo com outbox | módulo de teste com a opção ligada | entrega, repetição e transação como hoje | CH-01 |
| Rotas de teste como hoje | 900 segundos em E2E; Staging e Production | 204 e relógio 15 min à frente; 404 | CH-02 |
| Status de `ErrorType` | os oito valores | 400, 401, 403, 404, 409, 422, 429 e 503 | UT-01 |
| Bar escolhido | `Use` uma vez e de novo com o mesmo bar | o bar fica; a repetição não muda nada | UT-02 |
| Troca de bar | `Use` com outro bar | erro com o id do bar atual, que continua valendo | UT-02, IT-03 |
| Nomes no banco | `Settings_MaxQueue`, `VenueId` e um índice | `settings_max_queue`, `venue_id` e índice sem `__` | UT-03 |
| Filtro do módulo sem nome | entidade de bar | a montagem do modelo falha | UT-03 |
| Construtor que falha | módulo que lança "schema faltando" | a subida falha com essa mensagem | UT-04 |
| Construtor que não existe | módulo sem o construtor pedido | a subida falha com o nome da classe | UT-04 |
| Evento sem outbox | `Raise` e `SaveChanges` | erro com o nome do módulo; nenhuma conexão aberta | UT-05 |
| Módulo sem outbox no banco | dispatcher ligado, dois módulos | sem as duas tabelas e sem nenhuma consulta a ele | IT-01 |
| Dois bares e o filtro do módulo | bar A no escopo; depois sem um dos filtros | só os itens de A que valem; sem `"Tenant"`, os que valem dos dois bares | IT-02 |
| Consulta sem bar | escopo vazio | `TenantNotResolvedException` | IT-02 |
| Duas requisições ao mesmo tempo | bar A e bar B | cada uma vê só o seu | IT-03 |
| Log do EF | consulta que falha; consulta que dá certo | erro no log, sem o valor do parâmetro; nada no log | IT-04 |
| Muitos hosts no mesmo processo | 25 provedores de serviço | todos usam o módulo sem erro | IT-04 |
| Exceção que ninguém tratou | rota que lança, em `Production` e `Development` | 500 `UNEXPECTED`; um erro no log | IT-05 |
| JSON inválido | cinco corpos ruins, nos dois ambientes | 400 `BAD_REQUEST`; nenhum erro no log | IT-05 |
| Enum em JSON | `"skippedByStaff"` | aceito e devolvido igual | IT-05 |
| Host sem um módulo | serviço com dependência que ninguém registrou, em `Development` | o host sobe | IT-06 |
| Serviço de requisição fora dela | `TenantScope` pedido na raiz | erro em `Development`; entregue em `Production` | IT-06 |
| Ordem dos encaixes | `Program.cs` | a ordem da tabela | IT-07 |
| Rota de teste pela própria máquina | loopback, sem cabeçalho | 204 | IT-08 |
| Rota de teste por fora | outro endereço ou `X-Forwarded-For` | 404 e relógio parado | IT-08 |
| E2E com endereço público | `Juker:PublicUrl` preenchida e ausente | não sobe, com a mensagem; sobe | IT-09 |
| Limite do relógio | 1 e 31.536.000; 0, 0,5, -1, 31.536.001 e 1e300 | 204; 400 e relógio parado | IT-10 |
| Rotas anônimas declaradas | `/_test/**`, `/_diag/**` e `/health/**` | todas com `AllowAnonymous` | IT-11 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | uma rota esquece de dizer o bar e consulta os itens | nenhum item, só erro; com o bar no escopo, vêm os dele | v5.0.0-8.2.2 | IT-02 |
| AB-02 | acesso | trocar para outro bar no meio da requisição | 500, sem o id do bar na resposta; sem a troca, 200 com os itens do bar | v5.0.0-8.2.2 | IT-03 |
| AB-03 | acesso | adiantar o relógio do servidor de outra máquina ou passando pelo proxy | 404 e o relógio não anda; da própria máquina, 204 | regra do produto | IT-08 |
| AB-04 | acesso | pôr no ar, com endereço público, o ambiente que tem rotas sem senha | o host não sobe; sem o endereço, sobe | regra do produto | IT-09 |
| AB-05 | acesso | provocar um erro para ler detalhe interno na resposta | só a mensagem simples, com a pilha guardada no log; o pedido certo recebe 200 | v5.0.0-16.5.1 | IT-05 |

### 6.3 Propriedades
Nenhuma — as regras são tabelas curtas, com todos os casos escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
Testes que já existem. Ganham também a tag `SPEC-0033:CH-NN` e passam antes e depois, sem mudar nenhuma verificação.
- **CH-01** — Dado o `OutboxTestDbContext` com `UsesOutbox` ligado, quando rodam os testes de outbox e de separação entre bares de `tests/Juker.IntegrationTests/BuildingBlocks` e o `TenantFilterTests`, então passam.
- **CH-02** — Dado o host em E2E, Staging e Production, quando rodam os testes de `TestEnvironmentTests`, então 900 segundos dão 204 e adiantam 15 minutos em E2E, e `/_test/**` dá 404 nos outros dois.

### 7.2 Testes Unitários
- **UT-01** — Dado um erro de cada `ErrorType`, quando vira resposta HTTP, então o status é: `Validation` 400, `Unauthorized` 401, `Forbidden` 403, `NotFound` 404, `Conflict` 409, `BusinessRule` 422, `TooManyRequests` 429 e `Unavailable` 503, com o `code` e o texto do erro.
- **UT-02** — Dado um `TenantScope` novo, quando `Use` recebe o bar A, o bar A outra vez e o bar B, então `VenueId` começa nulo, vira A, continua A, e a terceira chamada lança o texto da seção 6 com o id de A e deixa A valendo.
- **UT-03** — Dado o modelo de um módulo com a propriedade `Settings` mapeada por `OwnsOne`, que tem `MaxQueue`, e um índice sobre `VenueId`, quando os nomes do banco são lidos, então são `settings_max_queue` e `venue_id`, e nenhum nome tem `__`; e a mesma entidade com um filtro sem nome lança `InvalidOperationException` ao montar o modelo.
- **UT-04** — Dado um módulo cujo construtor lança `InvalidOperationException("schema faltando")` e outro sem o construtor pedido, quando `AddModuleDbContext` os registra, então o primeiro lança a mesma exceção, com "schema faltando", e o segundo lança `InvalidOperationException` com o nome da classe.
- **UT-05** — Dado um módulo de teste sem outbox, no schema `unit_test`, com um endereço de banco que não existe, quando o modelo é lido e um item que levantou evento é salvo com `SaveChanges` e com `SaveChangesAsync`, então o modelo não tem as duas tabelas, as duas chamadas lançam o texto da seção 6 com `unit_test` e nenhuma conexão é aberta.

### 7.3 Testes de Integração
- **IT-01** — Dado os módulos `outbox_test` e `plain_test` com as migrations aplicadas e o dispatcher ligado a cada 50 ms, quando um evento do `outbox_test` é gravado, então ele é entregue, `plain_test` não tem `outbox_messages` nem `inbox_messages` e, depois da subida, nenhum SQL no log do EF cita `plain_test`.
- **IT-02** — Dado dois itens no bar A e dois no bar B do `plain_test`, um deles removido em cada bar, quando o escopo usa o bar A, então a consulta traz 1 item; com `IgnoreQueryFilters(["Tenant"])`, 2, um de cada bar; com `IgnoreQueryFilters(["Removed"])`, os 2 de A; e um escopo sem bar lança `TenantNotResolvedException`.
- **IT-03** — Dado uma rota de prova que escolhe o bar do endereço, espera a outra requisição escolher o dela e só então consulta o `plain_test`, quando os bares A e B são pedidos ao mesmo tempo, então cada resposta traz só os itens do próprio bar; e uma rota que chama `Use` com A e depois com B responde 500 `UNEXPECTED`, sem o id de A no corpo.
- **IT-04** — Dado o host com os níveis de log do `appsettings.json`, quando uma consulta com o parâmetro `segredo-123` falha porque a tabela não existe, então o log do host tem um erro de uma categoria que começa com `Microsoft.EntityFrameworkCore`, sem `segredo-123`, e uma consulta que dá certo não deixa registro; e 25 provedores de serviço criados em sequência no mesmo processo usam o módulo sem erro.
- **IT-05** — Dado o host em `Production` e em `Development`, com uma rota que lança `InvalidOperationException("senha=abc123")` e outra que recebe e devolve um enum e um número, quando são chamadas, então a primeira responde a linha `UNEXPECTED` da tabela, sem `abc123`, sem o nome da exceção e sem pilha, e deixa um único erro no log, com a exceção; a segunda responde `BAD_REQUEST` para corpo vazio, `{`, enum `"nada"`, enum `1` e número `"x"`, sem erro no log, 415 para `text/plain` e 200 com `"skippedByStaff"` para o corpo certo.
- **IT-06** — Dado o host em `Development` com um serviço cuja dependência ninguém registrou, quando sobe, então `/health/live` responde 200; e `TenantScope` pedido direto em `factory.Services` lança `InvalidOperationException` em `Development` e é entregue em `Production`.
- **IT-07** — Dado o texto de `src/Juker.Host/Program.cs`, quando as chamadas dos encaixes são procuradas, então aparecem uma vez cada e na ordem da tabela da seção 6.
- **IT-08** — Dado o host em E2E, quando `/_test/clock/advance` com 60 segundos é chamado em cada linha da tabela de conexões, então responde 204 nas da própria máquina e 404 nas outras, com o relógio parado; de `203.0.113.7`, `/_test/ping` e um corpo malformado também dão 404.
- **IT-09** — Dado o ambiente E2E, quando o host sobe com `Juker:PublicUrl` igual a `https://juker.test`, então a subida falha com a mensagem da seção 6; sem a chave, `/health/live` responde 200.
- **IT-10** — Dado o host em E2E, quando `/_test/clock/advance` recebe 1 e 31.536.000, então responde 204 e o relógio anda isso; com 0, 0,5, -1, 31.536.001 e 1e300, responde 400 `BAD_REQUEST` com o texto em `errors.seconds` e o relógio não anda.
- **IT-11** — Dado o host em E2E e em `Development`, quando as rotas do `EndpointDataSource` são lidas, então toda rota de `/_test/**`, `/_diag/**` e `/health/**` tem `IAllowAnonymous`, e cada um dos três grupos tem ao menos uma.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — aqui não há tela; as jornadas são provadas na SPEC-0021, SPEC-0023 e SPEC-0024.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade.

**Dublês e dados de teste:** o fixture `TestModules.Outbox`, com os dois módulos de teste. As rotas de prova ficam só nos testes, em `/api/_prova/**` e com `AllowAnonymous()`, para seguirem valendo depois das SPEC-0009 e SPEC-0007. Entram por um `IStartupFilter` que chama `next(app)` e depois `app.UseEndpoints(…)`: assim passam por todos os middlewares do `Program.cs`. O endereço da conexão vem de `factory.Server.SendAsync`, que preenche `Connection.RemoteIpAddress`. O log é lido por um `ILoggerProvider` de teste.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** nenhum módulo real tem tabela ainda. A migration que já existe no módulo de teste não muda.
- **Compatibilidade:** `seconds` igual a 0, que antes era aceito, passa a dar 400; a SPEC-0031 já não manda 0. Módulo que levanta evento precisa ligar `UsesOutbox`: hoje, só o de teste.
- **Observabilidade:** erro do EF e exceção que ninguém tratou passam a aparecer no log do host.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: bares, outbox e módulo com banco**
- [x] CH-01 com a tag `SPEC-0033:CH-01`, passando antes de qualquer mudança
- [x] Red: UT-01 a UT-05 e IT-01 a IT-04 com a tag `SPEC-0033:<ID>`, falhando porque `TenantScope` e `UsesOutbox` não existem, o filtro não tem nome e os logs do EF não chegam
- [x] Green: `ErrorType`, `TenantScope`, filtro com nome, `UsesOutbox`, leitura do schema, nomes no banco e logs do EF
- [x] Refactor e validação (G2/G3)

**Fase 2: erros e montagem do host**
- [x] Red: IT-05 e IT-06, falhando porque o 500 sai sem corpo e o host de desenvolvimento não sobe com dependência que falta
- [x] Green: tratamento de erro, enum em texto e `UseDefaultServiceProvider`
- [x] Refactor e validação (G2/G3)

**Fase 3: encaixes e rotas de teste**
- [x] CH-02 com a tag `SPEC-0033:CH-02`, passando antes de mexer
- [x] Red: IT-07 a IT-11, falhando porque os encaixes, a trava, o limite e o `AllowAnonymous` não existem
- [x] Green: encaixes em `Security` e `Cli`, trava de `/_test/**`, limite do relógio e as chaves nos testes que sobem o host por conta própria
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 11/14: unit_venues exit 0 (verde: duration: 455ms); unit_sessions exit 0 (verde: duration: 293ms); unit_catalog exit 0 (verde: duration: 298ms); unit_queue exit 0 (verde: duration: 294ms); unit_playback exit 0 (verde: duration: 293ms); unit_kit exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 32s 464ms); e2e exit 0 (verde: duration: 26s 410ms); arquitetura exit 0 (verde: duration: 1s 691ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — 9e7d43f | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:09.09); suítes afetadas 12/14: unit_venues exit 0 (duration: 461ms); unit_sessions exit 0 (duration: 295ms); unit_catalog exit 0 (duration: 299ms); unit_queue exit 0 (duration: 299ms); unit_playback exit 0 (duration: 327ms); unit_kit exit 0 (duration: 978ms); it_produto exit 0 (duration: 4s 993ms); pacote exit 0 (duration: 375ms); harness exit 0 (duration: 1m 29s 653ms); e2e exit 0 (duration: 26s 381ms); arquitetura exit 0 (duration: 1s 544ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — c7285d0 | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 1s 553ms) — c7285d0 | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em c7285d0 (nenhum blocker nem major; 4 minor) — c7285d0 | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:07.92); test exit 0 (duration: 1m 40s 541ms); test_integration exit 0 (duration: 1m 43s 136ms); test_e2e exit 0 (duration: 22s 571ms); arch_test exit 0 (duration: 1s 565ms); security_scan exit 0 ([90m2:44AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 0a065af | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 115f461 (árvore suja) | 2026-12-25 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T05:39:37Z | review | minor | enum-json-lista | ErrorHandlingExtensions.cs:16: enum em JSON aceita lista separada por vírgula e soma os valores; o certo é 400. Corrigir na SPEC-0020, a primeira com enum em JSON |  |  |  |
| ACH-02 | 2026-12-25T05:39:37Z | review | minor | trava-soquete-unix | TestRoutesGuard.cs:34: em E2E, com soquete Unix e ForwardedHeaders ligado, X-Forwarded-For 127.0.0.1 passa; ninguém usa soquete Unix no projeto |  |  |  |
| ACH-03 | 2026-12-25T05:39:37Z | review | minor | nomes-complexproperty | SnakeCaseNamingConvention.cs:29: ComplexProperty do EF não vira snake_case; nenhuma spec usa |  |  |  |
| ACH-04 | 2026-12-25T05:39:37Z | review | minor | filtro-reload | TenantQueryFilterConvention.cs:25: Entry(x).Reload() ignora o filtro por bar, por regra do EF; não há uso em src; candidato ao BannedSymbols.txt |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Cada requisição fica presa a um bar só, e consulta sem bar dá erro em vez de misturar dados. O módulo só tem outbox se pedir. Erro inesperado e JSON inválido saem sempre no mesmo formato, sem detalhe interno. O log do banco chega ao log do servidor, sem o valor dos parâmetros. O `Program.cs` tem os encaixes que a segurança e os comandos vão preencher, e as rotas de teste só respondem à própria máquina.

### Como foi feito
Testes em `566233d`, `382bda2` (esqueleto), `260f8e6`, `9e7d43f` e `c7285d0`; migration de teste gerada em `67a4579`; código em `a730423`, `2bc2919`, `c5715c4` e `fb4a830`; merge `0a065af`.

- `TenantScope` e `ITenantContext` são o mesmo objeto por escopo; o filtro `Tenant` lê o bar na hora da consulta e nada do bar fica no modelo em cache.
- Um `IExceptionHandler` escreve o log e o `problem+json` direto, sem depender do `Accept`.
- A trava das rotas de teste é mais rígida que a tabela da seção 6: recusa também `X-Original-For`. Sem isso, com a opção de cabeçalhos encaminhados do ASP.NET ligada, alguém de fora passaria por máquina local. O IT-08 cobre o caso.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | Passam | PASS | `TenantFilterTests.cs`, `OutboxDrainTests.cs`, `OutboxExactlyOnceTests.cs`, `OutboxLatencyTests.cs`, `OutboxRetryTests.cs`, `OutboxTransactionTests.cs`, `TenantIsolationTests.cs`; CI 51734093596 do PR 26 |
| CH-02 | 900 segundos dão 204 e adiantam 15 minutos em E2E, e `/_test/**` dá 404 nos outros dois | PASS | `TestEnvironmentTests.cs`; CI 51734093596 do PR 26 |
| UT-01 | O status é: `Validation` 400, `Unauthorized` 401, `Forbidden` 403, `NotFound` 404, `Conflict` 409, `BusinessRule` 422, `TooManyRequests` 429 e `Unavailable` 503, com… | PASS | `ResultHttpExtensionsTests.cs`; CI 51734093596 do PR 26 |
| UT-02 | `VenueId` começa nulo, vira A, continua A, e a terceira chamada lança o texto da seção 6 com o id de A e deixa A valendo | PASS | `TenantScopeTests.cs`; CI 51734093596 do PR 26 |
| UT-03 | São `settings_max_queue` e `venue_id`, e nenhum nome tem `__`; e a mesma entidade com um filtro sem nome lança `InvalidOperationException` ao montar o modelo | PASS | `ModuleModelTests.cs`; CI 51734093596 do PR 26 |
| UT-04 | O primeiro lança a mesma exceção, com "schema faltando", e o segundo lança `InvalidOperationException` com o nome da classe | PASS | `ModuleRegistrationTests.cs`; CI 51734093596 do PR 26 |
| UT-05 | O modelo não tem as duas tabelas, as duas chamadas lançam o texto da seção 6 com `unit_test` e nenhuma conexão é aberta | PASS | `OutboxOptInTests.cs`; CI 51734093596 do PR 26 |
| IT-01 | Ele é entregue, `plain_test` não tem `outbox_messages` nem `inbox_messages` e, depois da subida, nenhum SQL no log do EF cita `plain_test` | PASS | `OutboxOptInTests.cs`; CI 51734093596 do PR 26 |
| IT-02 | A consulta traz 1 item; com `IgnoreQueryFilters(["Tenant"])`, 2, um de cada bar; com `IgnoreQueryFilters(["Removed"])`, os 2 de A; e um escopo sem bar lança… | PASS | `VenueSeparationTests.cs`; CI 51734093596 do PR 26 |
| IT-03 | Consulta o `plain_test`, quando os bares A e B são pedidos ao mesmo tempo, então cada resposta traz só os itens do próprio bar; e uma rota que chama `Use` com A e… | PASS | `VenueSeparationTests.cs`; CI 51734093596 do PR 26 |
| IT-04 | O log do host tem um erro de uma categoria que começa com `Microsoft.EntityFrameworkCore`, sem `segredo-123`, e uma consulta que dá certo não deixa registro; e 25… | PASS | `EntityFrameworkLoggingTests.cs`; CI 51734093596 do PR 26 |
| IT-05 | A primeira responde a linha `UNEXPECTED` da tabela, sem `abc123`, sem o nome da exceção e sem pilha, e deixa um único erro no log, com a exceção; a segunda responde… | PASS | `ErrorResponsesTests.cs`; CI 51734093596 do PR 26 |
| IT-06 | `/health/live` responde 200; e `TenantScope` pedido direto em `factory.Services` lança `InvalidOperationException` em `Development` e é entregue em `Production` | PASS | `ServiceProviderValidationTests.cs`; CI 51734093596 do PR 26 |
| IT-07 | Aparecem uma vez cada e na ordem da tabela da seção 6 | PASS | `ProgramSlotsTests.cs`; CI 51734093596 do PR 26 |
| IT-08 | Responde 204 nas da própria máquina e 404 nas outras, com o relógio parado; de `203.0.113.7`, `/_test/ping` e um corpo malformado também dão 404 | PASS | `TestRoutesTests.cs`; CI 51734093596 do PR 26 |
| IT-09 | A subida falha com a mensagem da seção 6; sem a chave, `/health/live` responde 200 | PASS | `TestRoutesTests.cs`; CI 51734093596 do PR 26 |
| IT-10 | Responde 204 e o relógio anda isso; com 0, 0,5, -1, 31.536.001 e 1e300, responde 400 `BAD_REQUEST` com o texto em `errors.seconds` e o relógio não anda | PASS | `TestRoutesTests.cs`; CI 51734093596 do PR 26 |
| IT-11 | Toda rota de `/_test/**`, `/_diag/**` e `/health/**` tem `IAllowAnonymous`, e cada um dos três grupos tem ao menos uma | PASS | `AnonymousRoutesTests.cs`; CI 51734093596 do PR 26 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — 25 provedores de serviço no mesmo processo sem erro (IT-04) e nenhuma consulta do dispatcher a módulo sem outbox (IT-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Quatro achados menores ficam registrados: enum em JSON aceita lista separada por vírgula, a corrigir na SPEC-0020; a trava não cobre soquete Unix, que o projeto não usa; `ComplexProperty` do EF fica fora da convenção de nomes; e `Reload` do EF ignora o filtro por bar, candidato à lista de APIs proibidas.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 26, com merge commit.

### Pendências
Nenhuma spec nova. Quatro achados menores ficam registrados: enum em JSON aceita lista separada por vírgula, a corrigir na SPEC-0020; a trava não cobre soquete Unix, que o projeto não usa; `ComplexProperty` do EF fica fora da convenção de nomes; e `Reload` do EF ignora o filtro por bar, candidato à lista de APIs proibidas.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
