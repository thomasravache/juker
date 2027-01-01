# Guia de testes do Juker

Como escrever e rodar testes no Juker usando o harness da SPEC-0003. As ferramentas estão no ADR-0011, a estratégia
de integração no ADR-0012 e as regras de arquitetura (ARQ-01..ARQ-09) na SPEC-0001, seção 3, e na
SPEC-0007, seção 6.

## Comandos

Rode na raiz do repositório. O runner é o Microsoft.Testing.Platform (`global.json`), então a sintaxe VSTest
(`dotnet test Juker.slnx --filter …`) não funciona.

| Gate | Comando |
|---|---|
| `test` (todos) | `dotnet test --solution Juker.slnx -c Release` |
| `test_integration` | `dotnet test --solution Juker.slnx -c Release --filter-trait "Category=Integration"` |
| `arch_test` (G3) | `dotnet test --project tests/Juker.ArchitectureTests -c Release` |
| `test_e2e` | `dotnet test --project tests/Juker.E2ETests -c Release` |
| `smoke_test` | `dotnet test --project tests/Juker.E2ETests -c Release --filter-trait "Category=Smoke"` |
| Listar sem executar | acrescente `--list-tests` (e `--no-build` se já compilou) |
| Um teste | `dotnet test --project <projeto> --filter-method "*NomeDoMetodo*"` |

Os testes de integração precisam do Docker (a imagem `postgres:18` é baixada na primeira execução).

O Microsoft.Testing.Platform termina com o código 8 quando nenhum teste roda num projeto. **Toda execução aceita
zero testes** (SPEC-0027): o `tests/Directory.Build.targets` acrescenta `--ignore-exit-code 8` a
`TestingPlatformCommandLineArguments` em todos os projetos de `tests/`. Assim, os filtros por categoria
(`test_integration`, `--filter-trait "Category=Unit"`) podem esvaziar os projetos que só têm testes de outra
categoria. Falhas de teste continuam terminando com código diferente de zero.

A opção `--ignore-exit-code` aparece uma única vez: repetida, a plataforma rejeita a execução com o código 5. Ela
aceita uma lista separada por ponto e vírgula (`--ignore-exit-code 2;8`), e o `tests/Directory.Build.targets`
garante o 8 sem repetir a opção:

- se o projeto já ignora o código 8 em `TestingPlatformCommandLineArguments`, nada muda;
- se o projeto já ignora outros códigos, o 8 entra na mesma lista (`--ignore-exit-code 2` vira `2;8`);
- senão, a opção é acrescentada com o 8.

No `.csproj`, escreva a opção separada dos códigos por espaço (`--ignore-exit-code <códigos>`). As formas
`--ignore-exit-code=2` e `--ignore-exit-code:2` não são reconhecidas: recebem uma segunda opção com o 8 e a execução
termina com o código 5.

Não passe `--ignore-exit-code` na linha de comando do `dotnet test`: somada à do projeto, ela fica repetida.

A proteção contra um projeto de teste que perdeu seus testes é estática. O teste de convenção
`TestProjectsConventionsTests` (SPEC-0027:UT-03, no `arch_test`) conta os `[Fact]`/`[Theory]` de cada projeto
`tests/**` da `Juker.slnx` e falha listando:

- o projeto **sem** `JukerAllowZeroTests` que não tem nenhum teste;
- o projeto com `<JukerAllowZeroTests>true</JukerAllowZeroTests>` que tem testes.

Ou seja, `JukerAllowZeroTests` só serve para os projetos de UT ainda vazios. A spec que acrescentar os primeiros
testes num deles remove a propriedade no mesmo commit. A propriedade não muda mais os argumentos do
`dotnet test`; o `tests/Directory.Build.props` só define o padrão (`false`). Para conferir os argumentos, rode
`dotnet msbuild <projeto> -getProperty:TestingPlatformCommandLineArguments`. O `tests/Directory.Build.targets`
também importa um `Directory.Build.targets` da raiz, se um dia existir.

## Projetos

| Projeto | Nível | Conteúdo |
|---|---|---|
| `tests/Juker.Modules.<Módulo>.UnitTests` | Unit | handlers, domínio e validação do módulo, sem infraestrutura |
| `tests/Juker.BuildingBlocks.UnitTests` | Unit | `src/BuildingBlocks/*` |
| `tests/Juker.Web.UnitTests` | Unit | componentes das telas com bUnit, e o JavaScript delas com Jint |
| `tests/Juker.IntegrationTests` | Integration | host real, Postgres real e HTTP externo gravado |
| `tests/Juker.ArchitectureTests` | Architecture/Unit | ARQ-01..ARQ-09, convenção de traits, política de tokens do design e regras de texto das telas |
| `tests/Juker.TestKit` | — | fixtures compartilhadas de integração (biblioteca, sem testes) |
| `tests/Juker.Fakes` | — | dublês em memória dos contratos dos módulos (biblioteca, sem testes) |
| `tests/Juker.E2ETests` | E2E/Smoke | jornadas no app inteiro (AppHost no ambiente `E2E`) com Playwright |
| `tests/Juker.TestKit.E2E` | — | fixtures de E2E: AppHost, navegadores, API de teste e axe-core (biblioteca, sem testes) |

Os fixtures dos próprios testes do harness ficam fora da solução: `tests/Juker.ArchitectureTests/Fixtures/**`,
`tests/Juker.IntegrationTests/Fixtures/**` e `tests/fixtures/**` (ex.: `tests/fixtures/E2EHarnessSelfTest`).

Ao criar um projeto de teste novo:

1. Adicione o projeto à `Juker.slnx`, na pasta `/tests/`.
2. Adicione um `ProjectReference` com `ReferenceOutputAssembly="false"` no `tests/Juker.ArchitectureTests/Juker.ArchitectureTests.csproj`.
   Sem isso, o `arch_test` não compila o projeto e a suíte de arquitetura falha dizendo qual referência falta.
3. Não use `JukerAllowZeroTests`, a menos que o projeto nasça sem testes. Nesse caso, remova a propriedade junto
   com os primeiros testes (o `arch_test` falha enquanto as duas coisas não baterem).

## Convenções obrigatórias

Todo `[Fact]`/`[Theory]` tem, no método ou na classe:

```csharp
[Trait("Category", "Integration")]              // Unit | Integration | E2E | Smoke | Architecture
public sealed class QueueEndpointsTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0012:IT-03")]          // SPEC-NNNN:(CH|UT|IT|CT|E2E)-NN
    public async Task Pedido_entra_no_fim_da_fila() { … }
}
```

O `TestConventions` (UT-01) reflete todos os assemblies de teste da solução e falha listando os métodos fora da
convenção. Um teste pode ter mais de um `Spec`.

Também valem para testes:

- Nada de `Thread.Sleep`/`Task.Delay` (RS0030). Espere por uma condição, avance o `FakeTimeProvider` ou drene o
  outbox (`DrainOutboxAsync`, da SPEC-0004).
- Nada de retry de teste nem de dependência entre testes.
- Asserções com AwesomeAssertions. FluentAssertions, MediatR e MassTransit são proibidos (ARQ-06).
- Nada de EF Core InMemory/Sqlite nem mock de `HttpClient`/`HttpMessageHandler` (ARQ-08).

A única foto de API pública (`*.approved.txt`) é a do `Juker.SharedKernel`, em `tests/Juker.ArchitectureTests/PublicApi/`
(ADR-0026). Membro público novo no `Juker.Infrastructure` ou nos TestKits não pede aprovação.

## Testes do JavaScript com Jint

O que decide num arquivo de `wwwroot/js` é função pura e exportada, sem página, rede nem relógio. O Jint roda essas funções
dentro do `Juker.Web.UnitTests`, sem navegador nem Node, lendo o arquivo do repositório:

```csharp
var engine = new Engine(options => options.EnableModules(pastaDosScripts));
var script = engine.Modules.Import("./live.js");
engine.Invoke(script.Get("shouldSwap"), null, "<p>A</p>", false).AsBoolean().Should().BeTrue();
```

- No Jint não existe `document`, `fetch` nem `setTimeout`. O arquivo que mexe na página só começa a trabalhar dentro de
  `if (typeof document !== 'undefined')`: sem isso, a importação falha.
- O que mexe na página é provado no navegador, com Playwright.
- Exemplo: `Js/LiveScript.cs` e `Js/LiveScriptTests.cs` (SPEC-0048).

## Testes de integração com o `Juker.TestKit`

### `PostgresFixture`

É uma fixture de assembly (`[assembly: AssemblyFixture(typeof(PostgresFixture))]` em
`tests/Juker.IntegrationTests/Harness/AssemblyFixtures.cs`): **um container `postgres:18` por execução**, com senha
gerada a cada execução e `max_connections=500`, para muitos hosts de teste ao mesmo tempo.

Na subida, a fixture cria o banco `juker_template` com:

1. as extensões `pg_trgm` e `unaccent`;
2. as migrations reais de todos os `DbContext` da solução (`Database.Migrate()`, nunca `EnsureCreated`).

Depois ela marca o modelo como template (sem conexões). Cada classe pede o próprio banco, clonado do modelo com
`CREATE DATABASE … TEMPLATE juker_template`. O clone leva menos de 1 s (na prática, dezenas de milissegundos).

A subida tem que ficar abaixo de 10 s com a imagem em cache (SPEC-0003, seção 5). A fixture registra o tempo numa
mensagem de diagnóstico do xUnit (`PostgresFixture: container postgres:18 pronto em … ms; juker_template … pronto
em … ms`). O terminal do `dotnet test` não mostra essa mensagem. Para ver o valor, gere o log de diagnóstico da
plataforma e procure por `PostgresFixture`:

```bash
dotnet test --project tests/Juker.IntegrationTests -c Release --diagnostic --diagnostic-verbosity Information \
  --diagnostic-output-directory artifacts/diag
grep -h PostgresFixture artifacts/diag/*.diag
```

Uso numa classe de teste:

```csharp
[Trait("Category", "Integration")]
public sealed class CatalogSearchTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task Busca_ignora_acentos()
    {
        var connectionString = await db.CreateDatabaseAsync();
        …
    }
}
```

As classes rodam em paralelo e os testes de uma mesma classe rodam em sequência. Cada teste cria os próprios
dados, com um bar (`VenueId`/slug) único. A base interna `TestDataBuilder<T>` do TestKit gera slugs únicos.

### Como a fixture encontra os `DbContext`

A fixture e o `MigrationsGuard` procuram subclasses concretas de `DbContext` nos assemblies `Juker.*` carregados
no processo e nos `Juker.*` que eles referenciam (a partir do `Juker.Host`, todos os módulos). Cada contexto é
instanciado, nesta ordem, por:

1. um `IDesignTimeDbContextFactory<TContext>` no mesmo assembly (**o jeito recomendado**: é o mesmo que o
   `dotnet ef migrations add` usa e carrega as opções do módulo). A fábrica precisa configurar o Npgsql com uma
   **connection string** (`UseNpgsql("Host=…")`), nunca com um `NpgsqlDataSource`. A fixture troca a conexão por
   `Database.SetConnectionString(...)` para migrar o `juker_template`, e isso não funciona quando o contexto foi
   montado sobre um data source;
2. um construtor que recebe `DbContextOptions<TContext>` (Npgsql);
3. um construtor sem parâmetros com `OnConfiguring`.

Cada módulo guarda o histórico das migrations no próprio schema
(`o.MigrationsHistoryTable("__EFMigrationsHistory", "<schema do módulo>")`), para que os módulos não disputem a
mesma tabela no `juker_template`.

### `MigrationsGuard`

`MigrationsGuard.AssertNoPendingModelChanges()` falha se algum `DbContext` tiver mudança no modelo sem migration
(`HasPendingModelChanges`). A mensagem cita cada contexto. O `SPEC-0003:IT-05` roda o guard para a solução. Se
ele falhar, crie a migration no projeto do módulo:

```bash
dotnet ef migrations add <Nome> --project src/Modules/<Módulo>/Juker.Modules.<Módulo> \
  --output-dir Infrastructure/Persistence/Migrations
```

Os arquivos criados entram no repositório sem nenhuma edição. O `.editorconfig` trata toda pasta `Migrations` como
código gerado: os analisadores e o `dotnet format` a ignoram, e o `#pragma` de lá não precisa de comentário.

### `JukerApiFactory`

É um `WebApplicationFactory<Program>` com o host real:

- o banco da factory é clonado do `juker_template` quando o host é construído (`ConnectionStrings:juker`) e some no
  `DisposeAsync` da factory que o criou. Quem recebe `ConnectionStrings:juker` pronta, pelo `UseSetting`, não cria nem
  apaga banco;
- o ambiente é `Testing`;
- o `TimeProvider` é substituído pelo `FakeTimeProvider` exposto em `factory.Time` (começa em 2030-01-01 12:00 UTC,
  que é 09:00 em São Paulo; à frente do relógio da máquina, para o cliente HTTP não jogar fora cookie com validade);
- `Outbox:DispatcherEnabled=false`, e os eventos são entregues pelo `DrainOutboxAsync` (SPEC-0004);
- `Database:MigrateOnStartup=false`, porque o banco dele já nasce migrado, e `DailyJobs:Enabled=false`: as tarefas diárias
  só rodam quando o teste pede (SPEC-0034);
- os esquemas de autenticação são os reais (SPEC-0009). Não existe handler de teste que libere tudo.

```csharp
await using var factory = new JukerApiFactory(db);
factory.ConfigureServices(services => services.AddSingleton<IIdGenerator>(fakeIds));   // antes de criar o cliente
using var client = factory.CreateClient();

factory.Time.Advance(TimeSpan.FromMinutes(5));
```

`ConfigureServices` troca ou acrescenta serviços do host (dublês, emissores de credencial de teste para os esquemas
reais). Roda depois dos registros do host e pode ser chamado mais de uma vez: vale o último registro. Chame antes do
primeiro `CreateClient()` ou `Services`. Chamar depois lança `InvalidOperationException`.

Outros atalhos (SPEC-0034):

- `UseSetting(chave, valor)` muda uma configuração do host e vale mais que os padrões da factory. Como o
  `ConfigureServices`, só antes de o host existir.
- `RunAdminAsync(args, input)` roda um comando de `juker admin` e devolve `ExitCode`, `Output` e `Error`. Os argumentos vão
  sem o `admin`, e as linhas de log não aparecem em `Output` nem em `Error`.
- `RunDailyJobsAsync()` roda todas as tarefas diárias uma vez, na ordem do registro. Se alguma falhou, lança no fim, com o
  nome dela.

```csharp
factory.UseSetting("Secao:Chave", "valor");                        // antes de criar o cliente

var result = await factory.RunAdminAsync(["dobro", "--n", "4"]);
result.ExitCode.Should().Be(0);
result.Output.Trim().Should().Be("8");

await factory.RunDailyJobsAsync();
```

**Teste que sobe o host sem o `JukerApiFactory`** (um `WebApplicationFactory` próprio ou um processo) põe
`Database:MigrateOnStartup` e `DailyJobs:Enabled` como `false`, a não ser que seja sobre elas. As duas são verdadeiras por
padrão: sem isso, o host abre o banco ao subir e deixa um temporizador ligado no relógio do teste.

### Acesso e origem (`Juker.TestKit.Access`)

Os esquemas de autenticação do teste são os reais, então o cliente HTTP entra como o navegador entra: com o código da sessão
no cookie (SPEC-0009).

- `client.UseSession(política, código)` manda o cookie da política (`AccessPolicies.Guest`, `Staff` ou `Tv`), com o nome que
  ele tem no endereço do cliente. O código vem do módulo ou do dublê dele.
- `client.FromSite(secFetchSite, origin)` manda os cabeçalhos que dizem de que site veio o pedido. Nulo tira o cabeçalho.
- `services.AddAccessProbes()` acrescenta as rotas de prova (`/admin/_prova`, `/b/{slug}/_prova`, `/api/v1/tv/_prova`…), que
  passam por todos os middlewares do host e respondem quem entrou. Pede os módulos ou os dublês registrados.

```csharp
factory.ConfigureServices(services => services.AddJukerFakes().AddAccessProbes());

var token = ((FakeSessions)factory.Services.GetRequiredService<ISessionsModule>()).Open(guest);
using var client = factory.CreateClient().UseSession(AccessPolicies.Guest, token);
using var otherSite = factory.CreateClient().FromSite("cross-site", origin: null);   // um POST dele recebe 403
```

Fora de `/api/**`, a recusa sem corpo sai na página de erro, com o mesmo status (SPEC-0007).

### Páginas e arquivos estáticos

- Compare o HTML depois de `WebUtility.HtmlDecode`: o Razor escreve os acentos como entidade (`&#xE3;`).
- **Arquivo de `wwwroot`: confira o corpo, não só o 200.** O host de teste roda do build, sem publicar. Se o `Program.cs`
  perder o `UseStaticWebAssets()` de `E2E` e `Testing`, o arquivo responde 200 com o corpo vazio. E sem
  `ReloadStaticAssetsAtRuntime=false` todo `Cache-Control` vira `no-cache`. O `StaticFilesTests` (SPEC-0007:IT-04) compara cada
  arquivo com o do repositório; arquivo novo entra nele sozinho.
- Apagou um arquivo de `wwwroot` depois de compilar? Limpe `bin` e `obj` do projeto: a lista do build ainda cita o arquivo.

### Dublês dos módulos (`Juker.Fakes`)

O projeto tem um dublê em memória para cada contrato de módulo, escrito à mão (ADR-0026) e sem biblioteca de mock. Ele
entra no lugar do registro que existir, como singleton:

- `services.AddJukerFakes()` troca os oito contratos: serve para testar telas e o host;
- `services.AddJukerFake<FakeVenues>()` troca um só: serve para testar um módulo de verdade, que não pode ser trocado junto.

```csharp
await using var factory = new JukerApiFactory(db);
factory.ConfigureServices(services => services.AddJukerFakes());

var venues = (FakeVenues)factory.Services.GetRequiredService<IVenuesModule>();
venues.Add(new VenueInfo(venue, "rock", "Bar do Rock"), new VenueRules { ComandaMin = 1, ComandaMax = 300 });
```

| Dublê | Contrato | Preparação |
|---|---|---|
| `FakeVenues` | `IVenuesModule` | `Add(venue, rules)`; repetir o bar troca as regras |
| `FakeStaffAccounts` | `IStaffAccounts` | `Add(staff, userName, password)` |
| `FakeSessions` | `ISessionsModule` | `Open(guest)` devolve o código de sessão |
| `FakeCatalog` | `ICatalogModule` | `Add(media)` ou `Add(media, genres)`, `AddExternal(media)` para a que veio de fora, `SetHousePlaylist(venue, videoIds)` e `SetOldestCheck(date)` |
| `FakeExternalCatalog` | `IExternalCatalog` | `SetResults(text, items)`; `IsConfigured` e `IsAvailable` tiram a chave e o fornecedor |
| `FakeQueue` | `IQueueModule` | pelo próprio contrato (`AddAsync`, `StartAsync`…) |
| `FakeComandaBlocks` | `IComandaBlocks` | pelo próprio contrato |
| `FakePlayback` | `IPlaybackModule` | `Report(venue, position, problem)`: a TV falou agora e fica no ar por 15 segundos |

- Prepare o bar primeiro: menos o próprio `FakeVenues`, o `FakeStaffAccounts` e o `FakeCatalog`, os dublês leem as regras
  da noite no `IVenuesModule` registrado, e bar que não existe lança exceção.
- O relógio é o `TimeProvider` do host. O que vale "até a virada da noite" some quando o teste passa da virada.
- A `FakeQueue` toca por ordem de chegada. A ordem justa, o limite por comanda, a duração máxima, a janela de repetição
  e a recusa da música que outra comanda já pediu são do módulo de verdade (SPEC-0018).
- No `FakePlayback`, a posição é a da música que toca na fila: comece uma antes do `Report`. `SkipAsync` só começa a
  próxima com a TV no ar e sem problema.

### `FakeHttpServer`

É um servidor WireMock.Net que responde com as gravações de `tests/Juker.TestKit/Recordings/*.json`
(mapeamentos estáticos do WireMock, copiados para a saída dos testes). Aponte o cliente HTTP tipado para `BaseUrl`:

```csharp
using var youtube = new FakeHttpServer();
// configure o HttpClient tipado do Catalog com BaseAddress = youtube.BaseUrl
```

Uma requisição sem gravação correspondente recebe 404. Nenhum teste chama a API real.

`Requests` tem os endereços pedidos, na ordem de chegada. As gravações `youtube-csv-*` são escritas à mão, com vídeos
inventados (SPEC-0016): o `README.md` da pasta diz como mexer nelas, e o script abaixo não as toca.

Para testar uma resposta que demora, `HoldAnswers()` segura todas dali em diante, e cada `ReleaseAnswer()` solta uma: a que
espera ou, se nenhuma espera, a próxima. O pedido entra em `Requests` antes de a resposta sair, então o teste espera por ele,
adianta o `FakeTimeProvider` e só depois solta.

Para regravar as respostas da YouTube Data API (quando o contrato mudar), use uma chave real, fora do CI:

```bash
YOUTUBE_API_KEY=... tools/recordings/refresh-youtube.sh
```

O script grava um mapeamento por chamada em `tests/Juker.TestKit/Recordings/` e remove a chave das URLs e das
respostas. Revise o diff antes de commitar.

## Testes E2E com o `Juker.TestKit.E2E`

Estratégia no ADR-0013 e harness na SPEC-0025. O app sobe inteiro pelo `Aspire.Hosting.Testing` (o `Juker.AppHost`,
com o Postgres em container) e o Playwright dirige navegadores reais. Pré-requisitos: Docker e os navegadores do
Playwright com as bibliotecas do sistema, instalados uma vez por máquina:

```bash
npx -y playwright@1.63.0 install chromium webkit
sudo npx -y playwright@1.63.0 install-deps chromium webkit   # bibliotecas do sistema (Linux)
```

O WebKit é opcional na máquina de desenvolvimento. Sem ele, o teste que pede `BrowserKind.WebKit` é pulado com o motivo
"WebKit não instalado nesta máquina; o CI roda este teste."; no CI (variável `CI` preenchida), ele falha. O Chromium é
obrigatório em qualquer lugar. O pulo acontece dentro de `NewGuestPageAsync`: o teste não precisa de código para isso,
mas o que cobre os dois navegadores tem um caso para cada um (`[Theory]`), para o pulo de um não esconder o outro.

### Regras

- **Jornada pela interface, pré-condições pela API de teste.** O que o teste verifica é feito na tela, como o usuário
  faria. O que só prepara o cenário (criar um bar, avançar o relógio, emitir uma credencial) vai pelo
  `TestControlClient` (`app.Control`), nunca pela tela.
- **Seletores por papel e rótulo.** `GetByRole`, `GetByLabel` e `GetByText` primeiro; `data-testid` só quando não
  houver alternativa semântica. CSS e XPath ficam de fora.
- **Sem espera fixa.** Nada de `Thread.Sleep`/`Task.Delay` (RS0030 e o teste de convenção `FixedWaitConventionTests`,
  SPEC-0025:UT-01, que lê o IL dos testes e de todos os métodos do `Juker.TestKit.E2E`, inclusive `async` e lambdas).
  Espere por condição: auto-wait do Playwright, `Assertions.Expect(...)`, ou um `PeriodicTimer` com prazo.
- **Sem retry de teste.** Teste instável é defeito e ganha uma spec `lite`.
- **Cada teste cria os próprios dados** (bar com slug único, `e2e-<guid>`); nada é limpo.
- **Uma classe por vez.** Nenhuma classe do `Juker.E2ETests` roda ao mesmo tempo que outra
  (`Harness/AssemblyFixtures.cs`), porque o servidor e o relógio dele são um só.
- **O relógio só anda para a frente, e para todos.** Teste que adianta o relógio muda a hora dos testes seguintes da
  mesma execução. Adiante só o necessário e não conte com uma hora exata.
- **Acessibilidade:** chame `AssertNoA11yViolationsAsync(page)` (axe-core, WCAG A/AA) em toda tela nova.
- **Page objects** por tela em `tests/Juker.E2ETests/Pages/<Área>/`, herdando de `PageObject`. O teste descreve a
  jornada; o page object tem os cliques e os seletores.

### Fixtures

| Tipo | Uso |
|---|---|
| `AspireAppFixture` | `IClassFixture`: `HostUrl` e `Control`. O AppHost sobe no primeiro uso, serve todas as classes e é desligado uma vez, no fim da execução, pela fixture de assembly `AppHostShutdown`; execução só com testes `Unit` não o sobe. O host roda com `ASPNETCORE_ENVIRONMENT=E2E`. `StopHostAsync()` e `StartHostAsync()` derrubam e sobem o host, com o Postgres no ar |
| `PlaywrightFixture` | `IClassFixture`: `NewGuestPageAsync(BrowserKind.Chromium \| BrowserKind.WebKit)` (390×844, pt-BR, America/Sao_Paulo), `NewTvPageAsync()` (Chromium, 1920×1080), `NewAdminPageAsync(mobile)` (Chromium, 1280×800 ou 390×844), `AssertNoA11yViolationsAsync(page)`. Cada navegador abre no primeiro uso |
| `TestControlClient` | `AdvanceClockAsync(TimeSpan)`; `AdvanceClockToAsync(TimeOnly)`, que adianta até a próxima vez em que forem essas horas em São Paulo; `RunAdminAsync(args, input)`, que roda um comando de administração dentro do servidor, com o relógio de teste; `ConnectTvAsync(slug, ct)`, que devolve uma `TestTv`; e `AddRequestAsync(slug, comanda, title, ct)`, que pede a música com esse título inteiro e devolve o pedido |
| `TestTv` | A TV do bar sem página nem player: `SyncAsync(new TvBeat(…), ct)` manda uma batida e devolve a `TvAnswer`, com os campos da resposta. Status diferente de 200 vira `HttpRequestException` com ele |

O relógio do **servidor** começa às 20:00 de São Paulo: logo depois de `/health/ready` responder, a fixture o adianta
até as próximas 20:00, e dali em diante ele anda junto com o real. Só o "agora" anda; os temporizadores do servidor
seguem o tempo real, então adiantar o relógio não dispara tarefa diária. Com `JUKER_E2E_BASE_URL`, nenhum relógio é
adiantado.

O YouTube falso do host também é um só. `app.IsVideoQuotaOver = true` faz tudo responder 403 `quotaExceeded`; desligue num `finally`.

O teste que chama `StopHostAsync()` sobe o host de novo no `DisposeAsync`, mesmo quando falha: as outras classes usam o mesmo. O
`StartHostAsync()` devolve o host pronto, no mesmo endereço e na hora de teste, que a queda apagaria. Até ele voltar, deixe as páginas
sem rede (`SetOfflineAsync`) e espere acabar o que já estava a caminho: o proxy do Aspire segura o pedido feito com o host parado e o
entrega antes de o relógio ser acertado. `PageNetwork`, em `Rehearsal`, faz isso.

Com a `TestTv`, o teste faz a música começar e acabar sem abrir a tela da TV. Cada bar tem uma TV só: conectar outra derruba
a anterior, que passa a receber 401. O servidor ignora fim avisado antes de 5 s de música, então adiante o relógio antes:

```csharp
var tv = await app.Control.ConnectTvAsync(slug, cancellationToken);
var request = await app.Control.AddRequestAsync(slug, 12, "Evidências", cancellationToken);
await tv.SyncAsync(new TvBeat(), cancellationToken);                   // começa "Evidências"
await app.Control.AdvanceClockAsync(TimeSpan.FromSeconds(5));
await tv.SyncAsync(new TvBeat(request, "ended"), cancellationToken);   // acaba, e a resposta traz a próxima
```

### Player falso (`FakePlayer`)

A tela da TV toca pelo player do YouTube, e nenhum teste sai para a internet: o `FakePlayer` entra no lugar do `iframe_api`
de uma página só e barra todo outro endereço de fora (SPEC-0021). Instale antes de abrir `/tv`:

```csharp
var page = await browsers.NewTvPageAsync();
var player = await FakePlayer.InstallAsync(page, FakePlayerMode.SoundBlocked);   // sem o modo, é Ready
```

| Modo | O que o player faz |
|---|---|
| `Ready` | abre e toca |
| `SoundBlocked` | só toca depois do primeiro clique ou tecla na tela conectada; dali em diante toca sempre, também depois de recarregar |
| `NeverOpens` | nunca abre: a tela avisa em 15 s |

O que cada vídeo faz vai escrito no código dele, que o teste põe no catálogo. `FakePlayer.VideoId(FakeVideo.Stalls, seconds: 40)`
devolve algo como `trv040-kfqz`; as 4 letras são sorteadas, porque o catálogo é um só para todos os testes. Código fora desse
formato é um vídeo normal, de 180 s.

| `FakeVideo` | Código | O que acontece |
|---|---|---|
| `Normal` | `nor` | toca até o fim |
| `Refused` | `blq` | dá o erro 150 |
| `Stalls` | `trv` | para na metade; carregado de novo, vai até o fim |
| `RepeatsEnd` | `rep` | diz "acabou" por 1 s, já com o próprio endereço, e então toca |

- `GetLoadsAsync()` devolve os vídeos que a página mandou carregar, na ordem, contando os de antes de uma recarga dela.
- `EndVideoAsync()` faz o vídeo que toca acabar agora.
- O tempo é o real. Use vídeo de 8 s ou mais: o servidor ignora fim antes de 5 s de música. Não adiante o relógio do
  navegador com `page.Clock` com música tocando: a chamada em andamento passaria do limite de 5 s. Só vale para um prazo longo
  sem vídeo, como o do arquivo que não chega: espere a batida anterior com `UntilBeatAsync` e salte com `FastForwardAsync`.
- `tests/Juker.E2ETests/Tv` tem o resto: `TvBar` cria o bar, a equipe e as músicas, e `TvTab` é a aba da TV, com o player e a
  conversa com o Juker anotada.
- O que o player falso supõe sobre o de verdade está escrito no `FakePlayerScript` e se confere na TV do bar (SPEC-0043).

O relógio do **servidor** avança por `app.Control.AdvanceClockAsync(...)`; o do **navegador** (debounce, timers do
cliente), pela API `page.Clock` do Playwright.

Com o relógio do navegador parado (`page.Clock.InstallAsync` e `PauseAtAsync`, antes de abrir a página):

- Só `RunForAsync(4_000)` anda o relógio e dispara os temporizadores que venceram. Exceção: um `setTimeout(0)` às vezes dispara
  sozinho entre dois comandos do Playwright. Dois toques seguidos, que não podem ter nada no meio, saem num script só.
- A rede continua em tempo real. Espere o pedido ou a resposta chegar e só então ande o relógio: andar antes pode fazer a
  pergunta desistir por demora.
- `AbortSignal.timeout` também obedece a esse relógio: um salto maior que o prazo cancela a chamada em andamento.
- O axe usa temporizadores: abra a página com o relógio andando para chamar `AssertNoA11yViolationsAsync`.

O page object `Pages/Live/LivePage.cs` (SPEC-0048) tem isso pronto para uma página com trecho ao vivo.

```csharp
[Trait("Category", "E2E")]
public sealed class PedirMusicaTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    [Theory]
    [InlineData(BrowserKind.Chromium)]
    [InlineData(BrowserKind.WebKit)]
    [Trait("Spec", "SPEC-0012:E2E-01")]
    public async Task Cliente_pede_uma_musica(BrowserKind kind)
    {
        await app.Control.AdvanceClockAsync(TimeSpan.FromMinutes(1));   // pré-condição pela API de teste
        var page = await browsers.NewGuestPageAsync(kind);
        var search = await new SearchPage(page).OpenAsync(app.HostUrl);   // jornada pela interface
        await search.PedirAsync("Evidências");
        await browsers.AssertNoA11yViolationsAsync(page);
    }
}
```

### Diagnóstico de falha

Toda página nasce com trace e vídeo ligados. Quando o teste **falha**, `trace.zip`, `video.webm` e `screenshot.png`
ficam em `TestResults/playwright/<teste>/`, na saída do projeto de teste (`bin/<config>/net10.0/`, ou sob o
`--artifacts-path`); quando passa, nada fica gravado. Com mais de uma página no teste, as seguintes recebem o sufixo
`-2`, `-3`… Abra o trace com `npx -y playwright@1.63.0 show-trace <caminho>/trace.zip`.

O resultado do teste chega por um gancho interno do TestKit aplicado no assembly de teste
(`PlaywrightDiagnosticsHook.cs`: `[assembly: Juker.TestKit.E2E.PlaywrightDiagnostics]`). Um projeto novo que use a
`PlaywrightFixture` precisa desse arquivo e de um `InternalsVisibleTo` no `Juker.TestKit.E2E.csproj`; sem eles, a
fixture falha ao criar a primeira página dizendo o que falta. O autoteste do diagnóstico (SPEC-0025:IT-03) fica em
`tests/fixtures/E2EHarnessSelfTest`, fora da solução.

### API de teste do host (`/_test/*`)

Só existe no ambiente `E2E`: o `Program.cs` chama `AddE2ETestingSupport()` (troca o `TimeProvider` pelo
`ControllableTimeProvider`) e `MapTestEndpoints()` apenas quando o ambiente é `E2E`. Em `Staging` e `Production`,
`/_test/*` responde 404 e o `TimeProvider` é o `TimeProvider.System` (SPEC-0025:IT-02).

| Rota | Resposta |
|---|---|
| `POST /_test/clock/advance` `{ "seconds": 900 }` | 204; o relógio do host avança (nunca volta). `seconds` vai de 1 a 31.536.000 (um ano); fora disso, 400 `BAD_REQUEST` |
| `POST /_test/cli` `{ "args": ["venue", "--slug", "rock"], "input": "" }` | 200 `{ "exitCode": 0, "output": "…", "error": "" }`, também quando a saída é 1. `input` é opcional; sem `args`, 400 `BAD_REQUEST` |
| `POST /_test/tv` `{ "slug": "rock" }` | 200 `{ "token": "…" }`, o código do cookie de uma TV nova, que toma o lugar da anterior. Bar que não existe, 404 |
| `POST /_test/requests` `{ "slug": "rock", "comanda": 12, "title": "Evidências" }` | 200 `{ "requestId": "…" }`: pedido de um aparelho novo da comanda, da música com esse título inteiro. Bar que não existe, 404; título que não existe, 404 `MEDIA_NOT_FOUND`; mais de uma música com ele, 409 `AMBIGUOUS_TITLE`; pedido recusado, o status e o código da fila. Usa a busca do catálogo, que devolve até 20 músicas: prefira títulos que não apareçam dentro de muitos outros |
| `GET /_test/ping` | 200, HTML mínimo (página de teste do harness) |
| `GET /_test/live` | 200, a página de exemplo: um trecho ao vivo, os formulários com `data-once` e `data-confirm` e cada componente em cada tipo (SPEC-0048) |
| `GET /_test/live/trecho` | só o pedaço que muda, ou o que o estado mandar |
| `POST /_test/live`, formulário com `nome` | 303 para a página; sem nome, 422 com a página e "Preencha o nome." |
| `POST /_test/live/estado` `{ "text": "B", "status": 200 }` | 204; escolhe o texto da página e o que o trecho responde dali em diante: 200, 303, 401, 500 ou 502. Outro status ou sem `text`, 400 `BAD_REQUEST`. O estado é um só no servidor: cada teste começa gravando o dele |

A página de exemplo, em `src/Juker.Host/Testing/Live/`, é também o molde de uma tela com trecho ao vivo.

As rotas não pedem senha, então só a própria máquina chega nelas (SPEC-0033): pedido de outro endereço ou com
`X-Forwarded-For` recebe 404 antes de a rota rodar.

Para acrescentar um atalho de pré-condição, a spec que precisa dele mapeia a rota dentro de
`E2ETestingSupport.MapTestEndpoints` (`src/Juker.Host/Testing/E2ETestingSupport.cs`), no grupo `/_test`, e o método
correspondente no `TestControlClient`. Nunca registre nada de teste fora desse ponto condicional.

### Smoke contra um ambiente implantado

Com `JUKER_E2E_BASE_URL` definido, o `AspireAppFixture` não sobe o AppHost: `HostUrl` é a URL informada e `Control`
lança `InvalidOperationException` (não existe `/_test/*` fora do `E2E`). Rode só os `Smoke`:

```bash
JUKER_E2E_BASE_URL=https://<domínio> \
  dotnet test --project tests/Juker.E2ETests -c Release --filter-trait "Category=Smoke"
```

Um teste `Smoke` só usa `HostUrl`, nunca `Control`, e só lê páginas públicas, sem entrar em bar nenhum: hoje, `/` e
`/privacidade`. O `/health/ready` não serve, porque o pacote o fecha para quem vem de fora. Sem a variável, os mesmos `Smoke`
rodam contra o AppHost local.

### Ensaio geral

As jornadas inteiras, com a TV, o painel e os celulares juntos (SPEC-0036), ficam em `tests/Juker.E2ETests/Rehearsal`:

| Jornada | O que ensaia | Comando |
|---|---|---|
| Sexta-feira | uma noite inteira, com quatro celulares, até a virada | `dotnet test --project tests/Juker.E2ETests -c Release --filter-class "*FridayNightTests"` |
| Noite ruim | o host cai duas vezes no meio da música | `dotnet test --project tests/Juker.E2ETests -c Release --filter-class "*OutageNightTests"` |
| Jornada curta | entrar, pedir, tocar e pular | `dotnet test --project tests/Juker.E2ETests -c Release --filter-class "*ShortJourneyTests"` |

Cada uma tem 5 min, conferidos a cada passo pelo `Journey`, e a saída do teste mostra quando cada passo começou.

A jornada curta pede "Evidências" do artista "Ensaio Geral". O catálogo é um só, outros testes importam a mesma música, e a busca
mostra 20 resultados: a suíte já cria umas 11. Teste novo que só precisa de uma música qualquer usa outro título.

#### Contra o pacote

Com a solução já compilada, porque o `dotnet test` de dentro usa `--no-build`:

```bash
dotnet build Juker.slnx -c Release
dotnet test --project tests/Juker.IntegrationTests -c Release --no-build --filter-class "*RehearsalTests"
```

O `RehearsalTests` monta o pacote de `deploy/` em `https://localhost`, numa porta livre, cria um bar para cada teste pelo comando do
pacote e roda contra ele a jornada curta e as medidas de `PackageMeasureTests`. No fim, desfaz tudo. A saída traz os números:

| Medida | Limite |
|---|---|
| peso da página de entrada | 133.120 bytes; acima dele, falha e mostra os 5 arquivos mais pesados |
| JavaScript do cliente em Entrar, Buscar e Fila | 35.840 bytes; idem |
| trecho da Fila com 3 pedidos | nenhum |
| tempo até a entrada responder ao toque, na rede lenta | nenhum; a meta é 3 s, e passar dela não reprova |

Para apontar um teste para um pacote que já está no ar, crie o bar com `docker compose exec -T juker dotnet Juker.Host.dll admin …`
e use as quatro variáveis:

| Variável | Valor |
|---|---|
| `JUKER_E2E_BASE_URL` | o endereço, como `https://localhost:20443`. Sem ela, a jornada curta usa o AppHost e as medidas são puladas |
| `JUKER_E2E_VENUE` | o slug de um bar que aceita a comanda 12, com "Evidências" e mais 3 músicas do artista "Ensaio Geral" e nenhuma playlist da casa |
| `JUKER_E2E_USER` | alguém da equipe desse bar |
| `JUKER_E2E_PASSWORD` | a senha que o comando `staff` mostrou |

```bash
JUKER_E2E_BASE_URL=https://localhost:20443 JUKER_E2E_VENUE=ensaio JUKER_E2E_USER=gil JUKER_E2E_PASSWORD=… \
  dotnet test --project tests/Juker.E2ETests -c Release --filter-class "*ShortJourneyTests"
```

Um bar novo para cada teste: a jornada e as medidas contam com a fila vazia. Faltou uma variável, o teste falha com o nome dela. O
navegador só aceita o certificado interno do Caddy quando o endereço é `https` e o host é exatamente `localhost`.

## Suíte de arquitetura

Em `tests/Juker.ArchitectureTests`, com ArchUnitNET sobre os assemblies compilados da `Juker.slnx`
(`ArchitectureSubject.Solution()`: `src/**` como produção e `tests/**` como teste). Os fixtures e o AppHost do
Aspire ficam de fora.

| Regra | O que falha |
|---|---|
| ARQ-01 `ModuleBoundaries` | um módulo usando um tipo de outro módulo fora do `.Contracts` dele |
| ARQ-02 `ContractsAreLeaves` | um `.Contracts` usando código Juker que não seja `Juker.SharedKernel` ou outro `.Contracts` (nem `Juker.Infrastructure`, nem internos de módulo). O `IIntegrationEvent` fica no `Juker.SharedKernel` (SPEC-0004, emendada) |
| ARQ-03 `DbContextOwnership` | `DbContext` fora de módulo, mais de um por módulo, ou o `DbContext` de um módulo usado por outro módulo ou pelo Web |
| ARQ-04 `DomainPurity` | um namespace `…Domain…` usando EF Core, ASP.NET Core, Npgsql ou `…Infrastructure…` |
| ARQ-05 `WebBoundaries` | `Juker.Web*` usando código Juker que não seja `.Contracts` ou `Juker.SharedKernel` (internos de módulo, `Juker.Infrastructure`, `Juker.Host`) |
| ARQ-06 `ForbiddenDependencies` | qualquer uso (produção ou teste) de MediatR, MassTransit ou FluentAssertions, em qualquer versão |
| ARQ-07 `MediaProviderIsolation` | tipo com `YouTube` no nome, ou dependência de um, fora de `Juker.Modules.Catalog.Infrastructure`. O player da TV é JavaScript e não passa por esta regra |
| ARQ-08 `TestingPolicy` | teste usando EF Core InMemory/Sqlite ou bibliotecas de mock HTTP, uma subclasse de `HttpMessageHandler` escrita à mão, ou `HttpMessageHandler` como argumento genérico de biblioteca de mock (`Substitute.For<HttpMessageHandler>()`, `Mock<HttpMessageHandler>`). Usar o handler do TestServer (`server.CreateHandler()`) é permitido |
| ARQ-09 `ComponentContracts` | componente ou layout (tudo o que herda de `ComponentBase`) que depende de interface de `.Contracts`. Só a rota chama os módulos; o componente recebe o modelo pronto. Tipo de dado do `.Contracts` pode |

Cada regra tem dois testes. Um prova que ela detecta a violação do fixture `Juker.ArchitectureTests.Violations`, e o
outro prova que a solução real passa. Uma violação traz a regra, o tipo que viola e o motivo, citando a dependência.

### Regras de texto das telas (SPEC-0007)

`ScreenCodePolicy` lê os arquivos como texto e falha com arquivo e linha. Vale também dentro de comentário.

| Onde | O que não pode |
|---|---|
| `.razor` em `src/` | `@rendermode`, `@onclick=` e parecidos, atributo `on…` (`onclick=`) ou `style`, `<style>`, `<script>` sem `src`, `<AntiforgeryToken` |
| `.razor`, `.cs`, `.js` e `.css` em `src/Web/` | `blazor.web.js`, `MarkupString` (também no `BannedSymbols.txt`), `insertAdjacentHTML`, `outerHTML`, `data:` logo depois de aspas ou de `(`, e `innerHTML` fora de `js/live.js` |
| `.js` em `src/Web/` | "youtube" fora de `js/tv/youtube.js`, inclusive num `import` |

### Política de tokens do design (ADR-0014, regra 7)

`DesignTokenPolicy` varre `.razor`, `.razor.css` e `.css` em `src/` (ignorando `bin/` e `obj/`). A política falha,
com arquivo e linha, quando encontra:

- cor literal (`#fff`, `#ff007a`, `rgb(`, `hsl(`, `oklch(`…), inclusive em atributos entre aspas (`fill="#ff007a"`,
  `stroke='#fff'`), em parâmetros de componente (`Color="#ff007a"`) e colada em outro texto (`shadow-[0_0_20px_#ff4b89]`,
  `1px#ff4b89`). O valor de `href`, `xlink:href`, `src`, `action` e `formaction` (como `href="#add"`) é âncora, não cor;
- valor arbitrário do Tailwind com cor (`bg-[#fff]`);
- `font-family`.

A exceção é o arquivo de tokens `src/Web/Juker.Web/wwwroot/css/juker.css`. Cores e fontes vêm dos tokens do design
system do Stitch.

#### Navegação por fragmento em `.razor`

A política lê o arquivo como texto e não sabe se um trecho é C# ou marcação. Fora dos atributos de âncora, de
`url(arquivo#…)` e das entidades HTML (`&#169;`), um `#` é tratado como cor quando o nome que vem a seguir (até o primeiro
caractere que não seja letra nem dígito) tem 3, 4, 6 ou 8 caracteres, todos hexadecimais, sem importar maiúsculas (`#add`,
`#ABC`, `#cafe-menu`, `/fila#add`). Por exemplo, `Navigation.NavigateTo("#add")` num bloco `@code` e `id="#abc"` falham. Para
navegar por fragmento sem acionar a política:

- prefira um link: `<a href="#add">` é âncora e passa;
- num bloco `@code`, monte o fragmento a partir de uma constante com o id, sem `#` seguido de letras no literal:
  `Navigation.NavigateTo($"#{AddSectionId}")`, com `private const string AddSectionId = "add";`;
- ou mova a lógica para o code-behind (`.razor.cs`), que a política não varre;
- ou escolha ids cujo começo não seja hexadecimal (`#adicionar`, `#secao-add`), lembrando que `#cafe-menu` ainda
  casa porque `cafe` é hexadecimal e o hífen fecha a palavra.

O `id` de um elemento não leva `#` (`id="add"`): o `#` só entra na referência ao fragmento.
