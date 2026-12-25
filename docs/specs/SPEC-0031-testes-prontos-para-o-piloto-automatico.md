---
id: SPEC-0031
title: Testes prontos para o piloto automático
tier: full
type: foundation
user_facing: false
security: none
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: []
consumes_contract: []
contract_version: 1
touches: ["tests/Juker.TestKit/**", "tests/Juker.TestKit.E2E/**", "tests/Juker.E2ETests/**", "tests/Juker.IntegrationTests/**", "tests/Juker.ArchitectureTests/**", "tests/Juker.CiTests/Workflows/**", ".editorconfig", ".github/workflows/**", "docs/testing.md", "docs/ci.md"]
adrs: [ADR-0011, ADR-0012, ADR-0013, ADR-0014, ADR-0026]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:4f752bf9b4e8d4ad910e8b036ffe54ee24d2bfc448db7c0a24e79b815d4bc3b8;emendas=0
---

# SPEC-0031 — Testes prontos para o piloto automático

## 1. Visão Geral
Arruma os testes automáticos para que o Juker possa ser construído sozinho, de madrugada. Hoje alguns testes falham por causa da máquina ou da data, e não por defeito, e o trabalho para à toa. Depois desta entrega, teste que falha quer dizer defeito de verdade. Nada muda para o cliente nem para o bar.

## 2. Motivação & Escopo
**Motivação:** as próximas specs serão construídas por um agente sem ninguém por perto. Um teste que falha por falta de navegador, por data vencida ou por banco sem vaga de conexão para tudo até alguém acordar. Estas falhas falsas saem antes de qualquer regra nova entrar.

**Objetivos (dentro do escopo):**
- WebKit obrigatório no CI e opcional na máquina de desenvolvimento.
- E2E em sequência, com um só AppHost por execução e o relógio do servidor começando às 20:00 de São Paulo.
- `JukerApiFactory` e Postgres de teste prontos para sessão com validade, dublês e muitos hosts ao mesmo tempo.
- Migration aceita do jeito que o `dotnet ef` gera.
- CI sem teste de mutação agendado, sem cobrar cobertura de linha em tela e com mais tempo para o E2E.

**Não-objetivos (fora do escopo):**
- Mudar qualquer arquivo de `src/`: o limite de `seconds` no `/_test/clock/advance` é da SPEC-0033.
- Criar os dublês dos módulos (SPEC-0032) e os atalhos de comando e de tarefa diária do TestKit (SPEC-0034).
- Fazer os temporizadores do servidor andarem com o relógio de teste: só o "agora" anda; os temporizadores seguem o tempo real.
- Mexer no job `image` do CI, que já deixou de publicar a imagem.

## 3. Dependências
- **Implementações necessárias:** N/A — é a primeira spec do épico e parte do que já está na `main`.
- **Contratos consumidos:** N/A — muda só ferramentas de teste e CI.
- **Pré-requisitos externos:** `dotnet build Juker.slnx -c Release -warnaserror` passa na `main` antes de começar; Docker e o Chromium do Playwright na máquina. O WebKit não é necessário.

## 4. Decisão Arquitetural
**Contexto:** o harness (SPEC-0003 e SPEC-0025) e o CI (SPEC-0005) já existem. O que atrapalha hoje:
- `tests/Juker.E2ETests/Harness/HarnessTests.cs` abre Chromium e WebKit no mesmo teste: sem WebKit, nada é provado;
- `tests/Juker.TestKit.E2E/SharedAppHost.cs` desliga o AppHost quando a última classe o devolve: com as classes em sequência, cada uma subiria outro;
- `tests/Juker.TestKit/JukerApiFactory.cs` começa em 2026-01-01: o cliente HTTP usa o relógio da máquina e joga fora o cookie, que já nasce vencido;
- `tests/Juker.TestKit/PostgresFixture.cs` fica com o limite padrão de 100 conexões, que muitos hosts de teste esgotam;
- `.editorconfig` e `tests/Juker.IntegrationTests/Tooling/AnalyzerConfigurationTests.cs` recusam os arquivos que o `dotnet ef migrations add` cria.

**Decisão:** ajustar as ferramentas que existem, sem projeto novo e sem pacote novo.
- O pulo do WebKit usa o pulo dinâmico do xUnit v3 (`Xunit.v3.DynamicSkipToken`, que já vem em `xunit.v3.extensibility.core`) e acontece dentro da `PlaywrightFixture`.
- A sequência é `[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]` (o `CollectionBehavior` antigo não compila mais no xUnit em uso) no `Juker.E2ETests`. O AppHost único é desligado por uma fixture de assembly, que não o liga.
- A pasta `Migrations` vira código gerado numa seção do `.editorconfig` (`generated_code = true`), o que tira dela os analisadores e o `dotnet format`.

**Justificativa:** cada item tira uma falha que não aponta defeito e mantém as proteções: contrato, testes, regras de arquitetura e CI verde.

**Desvio do padrão existente:** Nenhum. O ADR-0026 já autoriza WebKit opcional fora do CI, E2E em sequência, mutação sob demanda e só uma foto de API.

**Alternativas descartadas:** exigir o WebKit na máquina (a instalação pede senha de administrador); repetir teste que falhou (esconde defeito); parar o relógio do E2E num horário fixo (relógio e temporizadores deixariam de andar juntos).

**ADRs:** ADR-0011, ADR-0012, ADR-0013, ADR-0014 e ADR-0026.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** a suíte E2E sobe o servidor e o banco uma única vez por execução — UT-03. O banco dos testes de integração aceita 500 conexões — IT-03.
- **Segurança:** com endereço externo em `JUKER_E2E_BASE_URL`, nenhum teste chama `/_test/` — CH-02.
- **Privacidade e dados pessoais:** N/A — nenhum dado de pessoa é lido ou gravado.
- **Disponibilidade e resiliência:** N/A — nada desta spec roda no servidor do bar.
- **Acessibilidade (UI):** N/A — sem tela nova; a verificação automática de acessibilidade continua igual.
- **Custo:** sai a execução semanal do teste de mutação no GitHub Actions — UT-07.

## 6. Artefato A — Contrato
**Interface:** mudam as ferramentas de teste e o CI; rotas, telas e regras do produto ficam iguais.
As próximas specs escrevem testes com o `JukerApiFactory` em 2030 e com o servidor do E2E às 20:00 de São Paulo.
Sem WebKit na máquina, o teste que pede WebKit é pulado com um motivo fixo; no CI, ele falha.
Arquivo criado por `dotnet ef migrations add` entra no repositório sem nenhuma edição.
O CI só roda mutação quando alguém pede e não cobra cobertura de linha em `src/Web/**`.

**Testes de integração (`Juker.TestKit`)**
- `JukerApiFactory.Time` começa em 2030-01-01 12:00 UTC, que é 09:00 em São Paulo. O `TestClock` dos testes do outbox acompanha.
- `public void ConfigureServices(Action<IServiceCollection> configure)` entra no lugar de `UseTestIssuers`. Pode ser chamado mais de uma vez. Roda depois dos registros do host, na ordem das chamadas, então vale o último registro.
- `ConfigureServices` depois de o host existir lança `InvalidOperationException`: "ConfigureServices deve ser chamado antes de o host ser criado (CreateClient/Services)."
- O Postgres da `PostgresFixture` sobe com `max_connections=500`.

**E2E (`Juker.TestKit.E2E` e `Juker.E2ETests`)**
- "Navegador instalado" quer dizer que existe o arquivo que o Playwright procura para ele.

| Navegador | Variável `CI` | Instalado | Resultado |
|---|---|---|---|
| WebKit | ausente ou vazia | não | teste pulado: "WebKit não instalado nesta máquina; o CI roda este teste." |
| WebKit | preenchida | não | o teste falha com o erro do Playwright |
| Chromium | qualquer | não | o teste falha com o erro do Playwright |
| qualquer | qualquer | sim | o teste roda |

- O pulo acontece em `NewGuestPageAsync(BrowserKind.WebKit)`; o teste não precisa de código para isso. Teste que cobre os dois navegadores tem um caso para cada um, para o pulo de um não esconder o outro.
- No `Juker.E2ETests` nenhuma classe roda ao mesmo tempo que outra. O AppHost sobe no primeiro uso, serve todas as classes e é desligado uma vez, no fim da execução. Execução que só tem testes `Unit` não sobe o AppHost.
- Logo depois de o servidor responder `/health/ready`, a fixture adianta o relógio dele para as próximas 20:00 de `America/Sao_Paulo`: uma chamada a `/_test/clock/advance` com os segundos que faltam, arredondados para cima. Se faltam 0 segundos, não chama. A conta parte do relógio da máquina de teste. Dali em diante o relógio anda junto com o real.
- Com `JUKER_E2E_BASE_URL` definido, a fixture não adianta relógio nenhum.
- Saem `TestControlClient.CreateVenueAsync`, `TestVenue` e `VenueSetup`, que chamavam uma rota que nunca existiu.
- O `FixedWaitScanner` também reprova qualquer método do `Juker.TestKit.E2E` que chame `Thread.Sleep` ou `Task.Delay`, usado ou não por um teste. A amostra do próprio scanner fica de fora.

**Código gerado e fotos de API**
- Arquivo de uma pasta chamada `Migrations`, em qualquer nível, compila em Release e passa no `dotnet format --verify-no-changes` como o `dotnet ef` o criou. O teste que exige comentário no `#pragma warning disable` ignora só essas pastas.
- A única foto de API (arquivo `.approved.txt`) é a do `Juker.SharedKernel`. Saem as do `Juker.Infrastructure`, `Juker.TestKit` e `Juker.TestKit.E2E`, com os testes que as comparavam: membro público novo nesses três não pede mais aprovação.

**CI**
- `mutation.yml` roda só por `workflow_dispatch`; os passos do job ficam iguais.
- O job `coverage` continua exigindo 80% das linhas mudadas em relação a `origin/main`, agora sem contar `src/Web/**`: o `diff-cover` ganha `--exclude '*/src/Web/*'`. O asterisco inicial é obrigatório, porque o diff-cover compara com o caminho absoluto.
- O job `e2e` passa de `timeout-minutes: 25` para 40, porque a suíte E2E cresce com as próximas specs.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. Na documentação:
- `docs/testing.md`: relógio de 2030, `ConfigureServices`, WebKit opcional, classes de E2E em sequência, AppHost único, relógio às 20:00, saída do `CreateVenueAsync` e da linha `/_test/venues`, uma só foto de API e o comando de migration com `--output-dir Infrastructure/Persistence/Migrations`. Ganha também o aviso: teste que adianta o relógio muda a hora dos testes seguintes da mesma execução;
- `docs/ci.md`: mutação só sob demanda (tabela, seção de custo) e cobertura sem `src/Web`;
- `AGENTS.md` (isento de `touches` no `sdd-config.yml`): só a regra do `#pragma` muda, com a exceção das pastas `Migrations`.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| CI protegido | `ci.yml` depois da mudança | dez jobs, mesmos comandos, 80% e `origin/main` | CH-01 |
| Smoke em endereço externo | `JUKER_E2E_BASE_URL` definido | passa sem AppHost e sem chamar `/_test/` | CH-02 |
| Foto que fica | API do `Juker.SharedKernel` | igual à foto aprovada | CH-03 |
| WebKit que falta fora do CI | `CI` ausente ou vazia | teste pulado com o motivo fixo | UT-01 |
| WebKit que falta no CI | `CI=true` | erro do Playwright, sem pulo | UT-01 |
| Chromium que falta | com e sem `CI` | erro do Playwright, sem pulo | UT-01 |
| Relógio do E2E | 19:59:00, 20:00:00, 20:00:01 e 05:59:00 em São Paulo | 60, 0, 86.399 e 50.460 segundos | UT-02 |
| Um AppHost por execução | duas classes em sequência | 1 subida e 1 desligamento, no fim | UT-03 |
| Execução sem E2E | nenhuma classe pede o AppHost | 0 subidas e fim sem erro | UT-03 |
| Classes em sequência | assembly `Juker.E2ETests` | paralelismo desligado | UT-04 |
| Espera fixa no TestKit | método com `Task.Delay` no `Juker.TestKit.E2E` | apontado pelo scanner | UT-05 |
| `#pragma` em migration | arquivo em pasta `Migrations` | ignorado | UT-06 |
| `#pragma` fora de migration | `Features/MigrationsHelper.cs` sem comentário | reprovado | UT-06 |
| Mutação sob demanda | gatilhos do `mutation.yml` | só `workflow_dispatch` | UT-07 |
| Cobertura sem telas | comando do job `coverage` | tem `--exclude '*/src/Web/*'` | UT-08 |
| Tempo do E2E no CI | job `e2e` do `ci.yml` | `timeout-minutes: 40` | UT-08 |
| Fotos que saem | arquivos `.approved.txt` em `tests/` | só o do `Juker.SharedKernel` | UT-09 |
| Cookie com validade | cookie de 12 h pelo relógio de teste | volta na chamada seguinte | IT-01 |
| Troca de serviço | duas chamadas de `ConfigureServices` | vale a segunda | IT-02 |
| Troca tarde demais | `ConfigureServices` depois de `CreateClient()` | `InvalidOperationException` com o texto da seção 6 | IT-02 |
| Muitos hosts | Postgres dos testes | `max_connections` é 500 | IT-03 |
| Migration sem edição | arquivos como o `dotnet ef` gera | compila, passa no formato e cria a tabela | IT-04 |
| Chamada que adianta o relógio | servidor pronto às 05:59:00 e às 20:00:00 | uma chamada com 50.460; nenhuma chamada | IT-05 |
| Harness no servidor real | AppHost no ambiente E2E | pronto, relógio aceito, páginas abertas | IT-06 |

### 6.2 Casos de Abuso
N/A — a spec só muda ferramentas de teste e o CI; nenhum acesso, dado, entrada ou custo novo.

### 6.3 Propriedades
Nenhuma — as regras são tabelas curtas, com todos os casos escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
Testes que já existem. Ganham também a tag `SPEC-0031:CH-NN` e passam antes e depois da mudança.
- **CH-01** — Dado o `ci.yml`, quando os testes de `CiWorkflowContractTests` o leem, então continuam lá os dez jobs, os comandos, `--fail-under=80` e `--compare-branch=origin/main`.
- **CH-02** — Dado `JUKER_E2E_BASE_URL` apontando para um servidor local que anota os pedidos, quando os testes `Smoke` rodam (`SmokeRunTests`), então passam sem subir o AppHost e nenhum pedido começa com `/_test`.
- **CH-03** — Dado a foto aprovada do `Juker.SharedKernel`, quando a API pública é extraída, então as duas são iguais.

### 7.2 Testes Unitários
- **UT-01** — Dado WebKit e Chromium, instalados e não instalados, com `CI` ausente, vazia e `true`, quando a decisão da tabela da seção 6 é tomada, então só o WebKit não instalado com `CI` ausente ou vazia é pulado, com o motivo exato, e todos os outros casos seguem para o Playwright.
- **UT-02** — Dado os horários 19:59:00, 19:59:59,500, 20:00:00, 20:00:01 e 05:59:00 em São Paulo, quando os segundos até as próximas 20:00 são calculados, então dão 60, 1, 0, 86.399 e 50.460.
- **UT-03** — Dado um AppHost de mentira que conta subidas e desligamentos, quando duas classes o usam em sequência e a execução termina, então são 1 subida e 1 desligamento, este só no fim; quando nenhuma classe o usa, são 0 subidas e o fim não dá erro.
- **UT-04** — Dado o assembly `Juker.E2ETests`, quando a configuração de execução do xUnit é lida, então o paralelismo entre classes está desligado.
- **UT-05** — Dado uma amostra nunca executada com `Task.Delay` dentro do `Juker.TestKit.E2E`, quando o `FixedWaitScanner` olha todos os métodos desse assembly, então aponta a amostra e mais nenhum método.
- **UT-06** — Dado `#pragma warning disable 612, 618` sem comentário em `Persistence/Migrations/20300101000000_Initial.Designer.cs` e em `Features/MigrationsHelper.cs`, quando a regra do `#pragma` olha os dois, então reprova só o segundo.
- **UT-07** — Dado o `mutation.yml`, quando os gatilhos são lidos, então o único é `workflow_dispatch`. Substitui o teste que exigia o domingo às 03:17 UTC.
- **UT-08** — Dado o `ci.yml`, quando os jobs `coverage` e `e2e` são lidos, então o comando do `diff-cover` tem `--exclude '*/src/Web/*'`, `--fail-under=80` e `--compare-branch=origin/main`, e o `e2e` tem `timeout-minutes: 40`.
- **UT-09** — Dado os arquivos `*.approved.txt` sob `tests/`, quando listados, então existe só `tests/Juker.ArchitectureTests/PublicApi/Juker.SharedKernel.approved.txt`.

### 7.3 Testes de Integração
- **IT-01** — Dado um `JukerApiFactory` com uma rota de teste, com `AllowAnonymous()` para seguir valendo depois da SPEC-0009, posta por `ConfigureServices` com um `IStartupFilter`, que grava um cookie com validade de 12 h pelo `TimeProvider`, quando o mesmo cliente chama a rota duas vezes, então a segunda chamada leva o cookie e `Time` começou em 2030-01-01 12:00 UTC.
- **IT-02** — Dado duas chamadas de `ConfigureServices` que trocam um serviço já registrado pelo host, quando o host sobe, então vale o da segunda; e uma terceira chamada, depois de `CreateClient()`, lança `InvalidOperationException` com o texto da seção 6.
- **IT-03** — Dado o Postgres da `PostgresFixture`, quando `SHOW max_connections` roda, então responde 500.
- **IT-04** — Dado o fixture `tests/Juker.IntegrationTests/Fixtures/CleanMigration` com os três arquivos de `Migrations` como o `dotnet ef migrations add` os cria, sem comentário nem outra edição, quando ele é compilado em Release, conferido com `dotnet format --verify-no-changes` e tem o banco migrado, então a compilação passa, o formato não aponta arquivo de `Migrations` e a tabela `clean_migration.gadgets` existe.
- **IT-05** — Dado um servidor HTTP local que anota os pedidos e um relógio de teste às 05:59:00 em São Paulo, quando a fixture adianta o relógio, então chega um único pedido a `/_test/clock/advance` com `{"seconds":50460}`; com o relógio às 20:00:00 não chega nenhum.
- **IT-06** — (guarda: passa antes da mudança; em máquina sem WebKit, só o caso do WebKit falha hoje) Dado o `Juker.AppHost` real no ambiente E2E (categoria `E2E`), quando a fixture termina de subir, então `/health/ready` responde 200, o servidor aceitou o avanço do relógio e as páginas de cliente, TV e painel abrem no Chromium; a página de cliente no WebKit é um caso separado, que roda no CI.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — nenhuma jornada de usuário muda; o harness é provado pelo IT-06, no navegador e com o AppHost real.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade.

**Dublês e dados de teste:** AppHost de mentira (UT-03) e servidor HTTP local (CH-02 e IT-05), escritos à mão. UT-01 a UT-05 e IT-05 ficam no `Juker.E2ETests`, com as categorias `Unit` e `Integration`.

**Ambiente de execução:** local com Docker e Chromium; CI com Chromium e WebKit.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — sem tabela.
- **Compatibilidade:** quem usava `UseTestIssuers` (só `OutboxDrainTests`) passa a usar `ConfigureServices` na mesma entrega.
- **Observabilidade:** N/A — sem comportamento em execução.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: testes de integração**
- [x] Red: IT-01, IT-02 e IT-03 com a tag `SPEC-0031:<ID>`, falhando porque o relógio é de 2026, `ConfigureServices` não existe e o limite é 100
- [x] Green: `JukerApiFactory`, `TestClock`, `OutboxDrainTests` e `PostgresFixture`
- [x] Refactor e validação (G2/G3)

**Fase 2: E2E**
- [x] Red: UT-01 a UT-05 e IT-05, falhando porque o pulo, a conta dos segundos e o desligamento único não existem; IT-06 escrito junto, como guarda; CH-02 verde antes de mexer
- [x] Green: `PlaywrightFixture`, `SharedAppHost`, `AspireAppFixture`, `TestControlClient`, `FixedWaitScanner` e a sequência do assembly
- [x] Refactor e validação (G2/G3)

**Fase 3: código gerado e fotos de API**
- [x] Red: UT-06, UT-09 e IT-04, este com o fixture regravado sem os comentários, falhando no MA0048 e em outras regras de analisador; CH-03 verde antes de mexer
- [x] Green: seção `Migrations` no `.editorconfig`, regra do `#pragma` e saída das três fotos com os seus testes
- [x] Refactor e validação (G2/G3)

**Fase 4: CI e documentação**
- [x] Red: UT-07 e UT-08, falhando porque existe `schedule`, falta o `--exclude` e o limite do `e2e` é 25; CH-01 verde antes de mexer
- [x] Green: `mutation.yml`, `ci.yml`, `docs/testing.md`, `docs/ci.md` e `AGENTS.md`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: it_produto exit 0 (verde: duration: 3s 652ms); harness exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); ci exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 9 aviso(s)) — b78884f | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:07.81); suítes afetadas 6/14: it_produto exit 0 (duration: 3s 668ms); harness exit 0 (duration: 1m 28s 184ms); e2e exit 0 (duration: 26s 436ms); arquitetura exit 0 (duration: 1s 345ms); ci exit 0 (duration: 624ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 9 aviso(s)); lint exit 0 () — da34b24 | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 1s 325ms) — da34b24 | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em da34b24 (nenhum blocker nem major; 2 minor) — da34b24 | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:08.72); test exit 0 (duration: 1m 35s 929ms); test_integration exit 0 (duration: 1m 28s 877ms); test_e2e exit 0 (duration: 23s 457ms); arch_test exit 0 (duration: 1s 290ms); security_scan exit 0 ([90m12:48AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — b85cba2 | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — dcf198e (árvore suja) | 2026-12-25 |

### Histórico de reprovações
- G5 FAIL 2026-12-25 — build exit 0 (Time Elapsed 00:00:08.06); test exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); test_integration exit 0 (duration: 1m 34s 456ms); test_e2e exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arch_test exit 0 (duration: 1s 253ms); security_scan exit 0 ([90m12:44AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — c85f676
- G5 PASS 2026-12-25 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T03:39:44Z | review | minor | comentario-desatualizado | Juker.Infrastructure.csproj:6 ainda cita a foto de API que saiu; src/ está fora do touches, a SPEC-0033 mexe nesse projeto e tira a linha |  |  |  |
| ACH-02 | 2026-12-25T03:39:44Z | review | minor | teste-frouxo | OncePerRunTests.cs:48 aceita qualquer fixture de assembly do Juker.TestKit.E2E; o certo é exigir AppHostShutdown |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Teste que falha agora aponta defeito de verdade. Sem WebKit na máquina, o teste dele é pulado com um motivo fixo; no CI, ele roda e falha se faltar. Os testes de ponta a ponta rodam em sequência, com um só AppHost por execução e o relógio do servidor às 20:00 de São Paulo. Os de integração começam em 2030, trocam serviços do host por `ConfigureServices` e têm um Postgres com 500 conexões. A migration criada pelo `dotnet ef` entra sem edição. O CI só roda mutação quando alguém pede, não cobra cobertura de linha das telas e dá 40 minutos ao E2E.

### Como foi feito
Testes em `513bc27`, `ec8a15f` (esqueleto) e `b78884f`; código em `d59acf2`, `c455a78`, `0114295` e `da34b24`; merge `b85cba2`.

- `OncePerRun<T>` guarda o AppHost em `SharedAppHost`; a fixture de assembly `AppHostShutdown` só o desliga no fim. `NightClock` adianta o relógio uma vez por subida, logo após `/health/ready`.
- A `PlaywrightFixture` pergunta a `MissingBrowser` se pula o teste, com o pulo dinâmico do xUnit.
- `.editorconfig` ganhou a seção `Migrations` com `generated_code = true`, e a regra do `#pragma` ignora só essas pastas.
- Desvio técnico: a sequência usa `Xunit.v3.Parallelization`, porque o `CollectionBehavior` citado na seção 4 original não compila no xUnit em uso. O contrato não mudou.
- O G5 tem uma reprovação no histórico: a primeira execução rodou antes do merge, por erro de comando. A segunda, no commit certo, passou.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | Continuam lá os dez jobs, os comandos, `--fail-under=80` e `--compare-branch=origin/main` | PASS | `CiWorkflowContractTests.cs`; CI 51719741505 do PR 24 |
| CH-02 | Passam sem subir o AppHost e nenhum pedido começa com `/_test` | PASS | `SmokeRunTests.cs`; CI 51719741505 do PR 24 |
| CH-03 | As duas são iguais | PASS | `PublicApiContractTests.cs`; CI 51719741505 do PR 24 |
| UT-01 | Só o WebKit não instalado com `CI` ausente ou vazia é pulado, com o motivo exato, e todos os outros casos seguem para o Playwright | PASS | `MissingBrowserTests.cs`; CI 51719741505 do PR 24 |
| UT-02 | Dão 60, 1, 0, 86.399 e 50.460 | PASS | `NightClockTests.cs`; CI 51719741505 do PR 24 |
| UT-03 | São 1 subida e 1 desligamento, este só no fim; quando nenhuma classe o usa, são 0 subidas e o fim não dá erro | PASS | `OncePerRunTests.cs`; CI 51719741505 do PR 24 |
| UT-04 | O paralelismo entre classes está desligado | PASS | `SequentialRunTests.cs`; CI 51719741505 do PR 24 |
| UT-05 | Aponta a amostra e mais nenhum método | PASS | `FixedWaitConventionTests.cs`; CI 51719741505 do PR 24 |
| UT-06 | Reprova só o segundo | PASS | `AnalyzerConfigurationTests.cs`; CI 51719741505 do PR 24 |
| UT-07 | O único é `workflow_dispatch`. Substitui o teste que exigia o domingo às 03:17 UTC | PASS | `MutationWorkflowContractTests.cs`; CI 51719741505 do PR 24 |
| UT-08 | O comando do `diff-cover` tem `--exclude '*/src/Web/*'`, `--fail-under=80` e `--compare-branch=origin/main`, e o `e2e` tem `timeout-minutes: 40` | PASS | `CiWorkflowContractTests.cs`; CI 51719741505 do PR 24 |
| UT-09 | Existe só `tests/Juker.ArchitectureTests/PublicApi/Juker.SharedKernel.approved.txt` | PASS | `PublicApiContractTests.cs`; CI 51719741505 do PR 24 |
| IT-01 | A segunda chamada leva o cookie e `Time` começou em 2030-01-01 12:00 UTC | PASS | `JukerApiFactoryTests.cs`; CI 51719741505 do PR 24 |
| IT-02 | Vale o da segunda; e uma terceira chamada, depois de `CreateClient()`, lança `InvalidOperationException` com o texto da seção 6 | PASS | `JukerApiFactoryTests.cs`; CI 51719741505 do PR 24 |
| IT-03 | Responde 500 | PASS | `PostgresFixtureTests.cs`; CI 51719741505 do PR 24 |
| IT-04 | A compilação passa, o formato não aponta arquivo de `Migrations` e a tabela `clean_migration.gadgets` existe | PASS | `TemplateDatabaseMigrationTests.cs`; CI 51719741505 do PR 24 |
| IT-05 | Chega um único pedido a `/_test/clock/advance` com `{"seconds":50460}`; com o relógio às 20:00:00 não chega nenhum | PASS | `NightClockTests.cs`; CI 51719741505 do PR 24 |
| IT-06 | `/health/ready` responde 200, o servidor aceitou o avanço do relógio e as páginas de cliente, TV e painel abrem no Chromium; a página de cliente no WebKit é um caso… | PASS | `HarnessTests.cs`; CI 51719741505 do PR 24 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — um AppHost por execução (UT-03), 500 conexões (IT-03) e nenhuma chamada a `/_test/` em endereço externo (CH-02)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Dois achados menores da revisão ficam registrados: um comentário em `Juker.Infrastructure.csproj`, que a SPEC-0033 tira porque mexe nesse projeto, e um teste que pode ficar mais exigente (`OncePerRunTests`).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 24, com merge commit.

### Pendências
Nenhuma spec nova. Dois achados menores da revisão ficam registrados: um comentário em `Juker.Infrastructure.csproj`, que a SPEC-0033 tira porque mexe nesse projeto, e um teste que pode ficar mais exigente (`OncePerRunTests`).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
