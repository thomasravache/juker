# AGENTS.md — Juker

Instruções para agentes (Claude Code, Codex, Gemini e outros) e para quem contribui no Juker.

## Projeto
Jukebox colaborativa e karaokê para bares. O cliente lê o QR Code da TV, entra com o número da comanda e o código da TV
(sem cadastro), procura no catálogo do bar e pede. A fila é justa: uma música de cada comanda por rodada. A TV toca os
vídeos do YouTube e o gerente controla tudo pelo painel, no celular.

O piloto é um bar, num servidor só, mantido por uma pessoa. Entre duas soluções, vale a mais simples que funciona numa
sexta-feira de bar cheio. Nada de peça "para quando crescer": o que ficou de fora tem no ADR o gatilho para voltar.

Este arquivo descreve o alvo aprovado. A primeira noite (SPEC-0010), o que vinha logo depois dela (SPEC-0037) e os pedidos do
teste em casa (SPEC-0053) estão prontos; o que falta chega com o épico SPEC-0042 (YouTube, chave e servidor).

## Arquitetura (a regra; o motivo está no ADR)
- Monólito modular em .NET 10: um processo (`Juker.Host`) e um Postgres 18 (ADR-0001, ADR-0002, ADR-0004). O Aspire
  serve só para desenvolver e para os testes E2E.
- Um módulo só enxerga o `.Contracts` do outro e o chama direto, na hora. Não há evento entre módulos; a outbox do kit
  fica desligada (ADR-0023).
- As telas são páginas Razor estáticas, desenhadas no servidor, com JavaScript pequeno em módulos ES (ADR-0020). Não há
  WebAssembly, `@rendermode`, `@onclick`, SignalR, Node, empacotador nem Tailwind.
- A tela se atualiza perguntando ao servidor: celular a cada 4 s, painel a cada 3 s, TV a cada 2 s (ADR-0021).
- Três acessos por cookie (`Guest`, `Staff`, `Tv`): código aleatório no cookie, só o hash no banco. Rota sem política
  declarada é negada (ADR-0022).
- Toda entidade de módulo tem `VenueId` e filtro por bar (ADR-0022). Exceções: `venues` e `media`.
- O servidor decide o que toca e a TV obedece. "YouTube" aparece só em `Juker.Modules.Catalog.Infrastructure` (C#) e em
  `wwwroot/js/tv/youtube.js` (ADR-0007, ADR-0024).
- Vai para o ar num pacote Docker Compose escrito à mão (ADR-0025). A CI da `main` publica a imagem no GHCR, quando ligada, e
  nada entra no ar sozinho: a pessoa assina a versão com `publicar juker`, e o servidor confere a assinatura (ADR-0028).

## Onde fica cada coisa
| Pasta | O que tem |
|---|---|
| `src/Juker.Host` | único ponto de composição: `ModuleCatalog`, `Security/`, `Cli/` (comandos `juker admin`), `Testing/` (rotas só do E2E) |
| `src/Modules/<M>/Juker.Modules.<M>.Contracts` | tudo o que os outros módulos, as telas e o host podem usar |
| `src/Modules/<M>/Juker.Modules.<M>` | interno: `Domain/` (regra pura), `Features/<Caso>/` (um handler por caso de uso), `Infrastructure/Persistence/` (contexto e migrations), `Cli/` e `Jobs/` |
| `src/Web/Juker.Web` | telas: `Shared/`, `Guest/`, `Tv/`, `Admin/`; `wwwroot/css` e `wwwroot/js` |
| `src/BuildingBlocks` | `Juker.SharedKernel` (`Result`, `Error`, `VenueId`) e `Juker.Infrastructure` (handlers, `ModuleDbContext`, `TenantScope`, comandos e tarefas diárias) |
| `src/Aspire` | `Juker.AppHost` (sobe Postgres e host para desenvolver) e `Juker.ServiceDefaults` (saúde e telemetria) |
| `tests` | um projeto de unidade por módulo, `Juker.IntegrationTests`, `Juker.E2ETests`, `Juker.ArchitectureTests`, `Juker.Fakes` (dublês dos módulos), `Juker.TestKit` e `Juker.TestKit.E2E` |
| `deploy` | pacote de execução do bar; em `servidor/`, o que prepara o servidor e publica uma versão (`docs/operations.md`) |
| `docs/specs`, `docs/adr` | specs e decisões (só o Architect edita) |

Módulos: **Venues** (bar, regras da noite, equipe), **Sessions** (código da TV, entrada da comanda), **Catalog** (músicas,
busca, playlist da casa), **Queue** (fila justa, bloqueio de comanda), **Playback** (TV).

## Comandos (raiz do repositório)
| Objetivo | Comando |
|---|---|
| Build | `dotnet build Juker.slnx -c Release -warnaserror` |
| Testes (tudo) | `dotnet test --solution Juker.slnx -c Release` (Microsoft.Testing.Platform; Docker necessário) |
| Integração | `dotnet test --solution Juker.slnx -c Release --filter-trait "Category=Integration"` |
| Arquitetura | `dotnet test --project tests/Juker.ArchitectureTests -c Release` (regras ARQ-01..ARQ-09) |
| E2E | `dotnet test --project tests/Juker.E2ETests -c Release` (AppHost + navegadores) |
| Smoke | `JUKER_E2E_BASE_URL=<url> dotnet test --project tests/Juker.E2ETests -c Release --filter-trait "Category=Smoke"` |
| Um teste | `dotnet test --project <projeto> -c Release --filter-method "*NomeDoMetodo*"` |
| Lint | `dotnet format Juker.slnx --verify-no-changes` (corrigir: `dotnet format Juker.slnx`) |
| Rodar localmente | `dotnet run --project src/Aspire/Juker.AppHost` |
| Estado das specs | `python3 tools/sdd/spec_graph.py status` |
| CI | `docs/ci.md`; acompanhar um PR: `gh pr checks --watch` |

**Comando pesado (build, testes e `gate … --run`) roda sempre por `bash tools/ci/pesado.sh <comando>`.** O script deixa
passar um por vez na máquina, mesmo com duas worktrees trabalhando, e põe teto de memória. Exemplo:
`bash tools/ci/pesado.sh python3 tools/sdd/spec_graph.py gate SPEC-0033 G2 --run --cwd <pasta>`, com a pasta que
`python3 tools/sdd/spec_graph.py worktree SPEC-0033` mostra.
Nunca encerre um processo que você não iniciou, nem para liberar memória.

## Como se faz aqui
**Caso de uso.** A interface do `.Contracts` é implementada por uma classe fina, que define o bar com
`TenantScope.Use(venue)` e chama um handler (`ICommandHandler`/`IQueryHandler`). Regra pura fica em `Domain/`, sem banco e
sem relógio: recebe os dados e o instante. Regra que recusa devolve `Result.Failure(new Error("CODIGO", "texto que a tela
mostra", ErrorType.X))`; exceção é só para defeito.

**Tela.** Uma classe `IWebEndpoints` por área mapeia as rotas. O endpoint chama os `.Contracts`, um depois do outro, e
passa um modelo pronto para o componente: `new RazorComponentResult<QueuePage>(new { Model = model })`. Componente não injeta
módulo e não faz `await`. Ação é formulário comum: deu certo, 303; regra recusou, a mesma página com o texto do erro e 422.

**Trecho ao vivo.** Um `LiveRegion` com a URL que devolve só o pedaço que muda. Fora a TV e a busca ao digitar
(`js/guest/search.js`, ADR-0027), não existe outro mecanismo de atualização.

**Comando de administração.** Uma classe `IAdminCommand`, registrada com `AddAdminCommand<T>()`. **Tarefa diária:**
`IDailyJob` com `AddDailyJob<T>()`; pode rodar duas vezes sem efeito dobrado.

**Migration.** `dotnet ef migrations add <Nome> --project src/Modules/<M>/Juker.Modules.<M> --output-dir
Infrastructure/Persistence/Migrations`. Sempre compatível com a versão anterior; o executável aplica ao subir.

**Teste.** Regra pura em UT; o resto em IT, com `JukerApiFactory` e Postgres de verdade; jornada em E2E. Módulo de que a
spec não depende entra como dublê de `Juker.Fakes`. JavaScript que decide é função pura, testada com Jint. Rede externa, só
por servidor falso local: o `FakeHttpServer` com gravações ou, quando o teste programa a resposta, um servidor do próprio
teste. Nunca a internet. Guia: `docs/testing.md`.

## Convenções de código
- C# em inglês; texto de tela, log de operação e documentação em português do Brasil.
- Configuração comum em `Directory.Build.props` (net10.0, `Nullable`, `TreatWarningsAsErrors`, `AnalysisLevel=latest-recommended`,
  `EnforceCodeStyleInBuild`, Meziantou.Analyzer e BannedApiAnalyzers). Não repita essas propriedades nos `.csproj`.
- Pacotes: versões só em `Directory.Packages.props` (gerenciamento central estrito); `PackageReference` sem `Version`.
  Fontes só pelo `nuget.config` da raiz (nuget.org com package source mapping). Pacote novo pede ADR (ADR-0017).
- APIs proibidas (`BannedSymbols.txt`, RS0030): relógio do sistema (use `TimeProvider`), `new HttpClient()`
  (use `IHttpClientFactory`), `.Result`/`.Wait()` (use `await`), `Console` fora de `src/Juker.Host/Cli/**` (use `ILogger`);
  em projetos de teste também `Thread.Sleep`/`Task.Delay` (espere por condição).
- Regras de analisador só são desligadas no `.editorconfig`, com comentário do motivo. `#pragma warning disable` exige
  comentário de justificativa na mesma linha ou na anterior, menos em pastas `Migrations`: lá o código é gerado pelo
  `dotnet ef` e não se edita.
- Sem MediatR, MassTransit ou FluentAssertions (ADR-0002, ADR-0011); asserções com AwesomeAssertions.
- Logs estruturados (`logger.LogInformation("... {Campo}", valor)`), nunca interpolação. Nunca vão para o log: senha, código
  da TV, passe do QR, código de sessão, chave de API e endereço de rede (exceção: o registro de acesso do Caddy, SPEC-0006).

## Commits, changelog e versões
- **Conventional Commits 1.0**: `<tipo>(<escopo>)?: <descrição>` com tipos `build|chore|ci|docs|feat|fix|perf|refactor|revert|style|test`.
  Todo commit de comportamento leva o rodapé `Refs: SPEC-NNNN`; mudança sem comportamento marca `[no-spec]` no assunto.
- Ordem TDD: o commit `test(...)` vem antes do `feat|fix|refactor(...)` da mesma spec.
- **CHANGELOG.md** no formato [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/), cada entrada citando a spec.
- **SemVer** ([Versionamento Semântico](https://semver.org/lang/pt-BR/)): quebra de compatibilidade = major (`!` no commit).
- Hooks em `.githooks/` (mensagem de commit, validação de specs e lint). A ativação é decisão do fundador:
  `git config core.hooksPath .githooks`. O pre-commit é opcional (o CI repete as mesmas verificações) e roda
  `dotnet format --verify-no-changes` sobre a árvore de trabalho, não sobre o que está no stage. O lint é uma extensão do
  projeto (SPEC-0026): `spec_graph.py vendor --hooks` a mantém, menos com `--overwrite`.

<!-- sdd:start -->
## Processo de desenvolvimento (SDD)

Este projeto usa Spec-Driven Development. Vale para qualquer mudança de comportamento (feature, bug, refactor, migração), qualquer agente e qualquer modelo:

1. **Carregue a skill `gluon-spec` (antes `sdd-management`) antes de agir.** Sem ela disponível, siga `docs/specs/INDEX.md` e as regras abaixo.
2. **Não dependa da memória da conversa.** Antes de cada passo rode `python3 tools/sdd/spec_graph.py status` (ou `status SPEC-NNNN`) e execute o próximo passo indicado.
3. **Nada é implementado sem spec aprovada pelo humano (H1).** Dúvidas vão para "Questões em Aberto"; paradas, para o "Registro de Impedimentos" (`impede` / `resolve`).
4. **Testes antes do código.** Commit `test(...)` antes de `feat|fix|refactor(...)`. Mensagens em Conventional Commits com rodapé `Refs: SPEC-NNNN`.
5. **Arquitetura, padrões e bibliotecas existentes são mantidos.** Desvio só com spec `type: migration` ou ADR aprovado.
6. **Só o Architect edita `docs/specs/` e `docs/adr/`.** Subagentes reportam; não editam specs.
7. **PRs:** corpo gerado por `spec_graph.py pr SPEC-NNNN`; o CI roda `pr-check` e bloqueia o merge se algo faltar.
8. **Board:** definido em `tracker` no `docs/specs/sdd-config.yml` (`none` = só o repositório).
<!-- sdd:end -->
