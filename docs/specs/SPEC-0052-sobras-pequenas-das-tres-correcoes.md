---
id: SPEC-0052
title: Sobras pequenas das três correções
tier: lite
type: fix
user_facing: true
security: [acesso]
status: implemented
created: 2026-12-29
parent:
depends_on: [SPEC-0049, SPEC-0051]
consumes_contract: []
touches: ["src/Modules/Playback/Juker.Modules.Playback/Features/Sync/SyncReply.cs", "src/Web/Juker.Web/Admin/NowModel.cs", "src/Juker.Host/Alerts/AlertAddress.cs", "src/Web/Juker.Web/Guest/InsideEndpoints.cs", "src/Web/Juker.Web/Tv/TvEndpoints.cs", "tests/Juker.Modules.Playback.UnitTests/**", "tests/Juker.Web.UnitTests/**", "tests/Juker.IntegrationTests/**", "tests/Juker.E2ETests/**"]
adrs: []
external: []
size: S
approved_by: thomas
approved_at: 2026-12-29
approved_via: chat
approved_contract: sha256:8bf02298de20ea2b1da3941be7cc6ddfc2af5ee0bc6eceb7fcc9167ab8a4e8df;emendas=1
---

# SPEC-0052 — Sobras pequenas das três correções

<!-- Tier lite: bug fix ou mudança pequena, um módulo, sem mudança de contrato público, tamanho S. type: fix | feature | refactor. user_facing: true se o defeito aparece numa jornada do usuário (o teste de regressão deveria ser E2E). Se qualquer condição falhar, use o tier full. Substitua todos os marcadores com chaves duplas. -->

## 1. Problema
Quatro pontos menores, vistos na revisão das SPEC-0049 e SPEC-0051:

1. **Aviso repetido:** a comanda bloqueada que toca em "Sair" lê o aviso do bloqueio uma vez na Fila e, uns 4 s depois, lê o mesmo texto duas vezes. Com o voto acontece o mesmo, mais raro: os botões somem na atualização seguinte ao bloqueio.
2. **Endereço da TV:** depois de uma senha errada, o endereço que fica no navegador é `/tv/entrar`. Aberto de novo, mostra um erro genérico (405) no lugar da tela da TV.
3. **Segredo em texto:** mais três tipos mostram um segredo quando viram texto: `SyncReply` e `NowModel`, o código da TV; `AlertAddress`, o endereço que recebe os avisos. Nenhuma linha de log os escreve hoje.
4. **Teste frágil:** um teste da SPEC-0039 conta as linhas de log que têm a palavra "texto". Ele falhou uma vez só porque a pasta do projeto tinha essa palavra no nome.

## 2. Causa Raiz
1. A SPEC-0049 esconde a faixa igual ao erro só ao desenhar a página. O trecho ao vivo é outro pedido, não sabe do erro e traz a faixa de volta.
2. `/tv/entrar` só existe por POST e ficou fora da tabela da SPEC-0049.
3. Os três são `record` e usam o `ToString` padrão, que lista tudo.
4. O teste filtra pela mensagem, e não por quem a escreveu.

## 3. Mudança Proposta
1. **Comanda bloqueada que tenta sair ou votar:** a resposta continua 422 com a tela da Fila, mas sem o erro da ação. A faixa da própria Fila já diz o mesmo texto, uma vez só, e assim continua depois de cada atualização. Quem decide é `QueuePageAsync`, um ponto só: tira o erro quando a comanda está bloqueada e ele é igual ao texto da faixa. O leitor de tela passa a ler o aviso como informação, e não como alerta.
2. **`GET /tv/entrar`:** 303 para `/tv`, aberto a todos como a própria `/tv`, sem fazer nada. Usa o `MapAction` da SPEC-0049, num grupo com `AllowAnonymous`, como em `SignInEndpoints.cs`.
3. **`SyncReply`, `NowModel` e `AlertAddress`** ganham um `ToString` que devolve só o nome do tipo. A resposta em JSON que a TV recebe não muda.
4. **Teste da SPEC-0039:** passa a filtrar também pela categoria do log da limpeza.

**Não muda:** nenhum `.Contracts`, tabela ou regra.

**Padrão seguido:** `ActionRoutes.cs`, `StaffSession.cs` e `tests/Juker.Modules.Venues.UnitTests/SecretsInTextTests.cs`.

**Rollback:** reverter o merge.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | ler no log o código da TV ou o endereço dos avisos | o texto desses tipos só tem o nome deles | regra do produto | UT-01, IT-03 |
| AB-02 | acesso | abrir `/tv/entrar` por um link para conectar a TV sem senha | só leva a `/tv`; nenhuma sessão é criada | ADR-0022 | IT-02 |

### Propriedades
Nenhuma — são casos únicos, cada um com o seu teste.

## 4. Plano de Testes (TDD)
- **UT-01** — Dado `SyncReply` e `NowModel` com um código inventado, quando viram texto, então o código não aparece, e a propriedade continua devolvendo o valor (`SyncReply` por reflexão, como em `SecretsInTextTests`).
- **IT-01** — Dado uma comanda bloqueada, quando ela envia "Sair" e quando envia um voto, então recebe 422 sem erro da ação, com o aviso uma vez só, dentro do trecho ao vivo, e a sessão continua aberta.
- **IT-02** — Dado um navegador sem sessão e outro com a TV conectada, quando abrem `/tv/entrar` por GET, então os dois recebem 303 para `/tv`, sem cookie novo, e a TV continua conectada.
- **IT-03** — Dado `AlertAddress` com um endereço inventado, quando vira texto, então o endereço não aparece, e a propriedade continua devolvendo o valor (por reflexão: nenhum projeto de unidade enxerga o host).
- **E2E-01** — Dado a Fila aberta no celular e a comanda bloqueada em seguida, quando o cliente toca em "Sair" e o trecho ao vivo se atualiza, então o aviso aparece uma vez só.
- Testes existentes que mudam: `QueueTests`, `RequestsPausedTests` no caso de "Sair" e `VoteTests`, que esperam o aviso do bloqueio como erro e passam a esperá-lo na faixa; e `SearchMissTests`, que ganha o filtro do item 4. O que cada um prova continua igual.

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
**Fase 1: os quatro acertos**
- [x] Red: escrever UT-01, IT-01, IT-02, IT-03 e E2E-01 com a tag `SPEC-0052:<ID>`, ajustar os quatro testes existentes citados no plano e confirmar que os novos falham pelo motivo certo
- [x] Green: `ToString` dos três tipos, `QueuePageAsync` sem o erro igual à faixa e `GET /tv/entrar`, seguindo o padrão de referência
- [x] Validar: build, testes e arquitetura (G2 e G3)

**Fase 2: integração e entrega**
- [x] Review independente (G4)
- [x] Integração com a CI verde (G5) e H2
- [x] Relatório de Entrega (G7); CHANGELOG no PR de versão

## 8. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência. -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 58eef90 (árvore suja) | 2026-12-29 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: unit_playback exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 227ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 21 aviso(s)) — 4117698 | 2026-12-29 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:01:00.88); suítes afetadas 6/14: unit_playback exit 0 (duration: 2s 310ms); web exit 0 (duration: 11s 791ms); it_produto exit 0 (duration: 4s 752ms); e2e exit 0 (duration: 7m 28s 377ms); arquitetura exit 0 (duration: 4s 437ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 20 aviso(s)); lint exit 0 () — e699546 | 2026-12-29 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 936ms) — ba84fd0 | 2026-12-29 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 1b672b2, nenhum achado — 3286f13 | 2026-12-29 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:57.21); test exit 0 (duration: 10m 29s 800ms); test_integration exit 0 (duration: 9m 36s 006ms); test_e2e exit 0 (duration: 7m 33s 406ms); arch_test exit 0 (duration: 4s 524ms); security_scan exit 0 ([90m6:17PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — f7244a4 | 2026-12-29 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-29 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2026-12-29 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 4edf03b (árvore suja) | 2026-12-29 |

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|
| IMP-01 | 2026-12-29 | G1 | spec | A linha 'Testes existentes que mudam' da seção 4 cita SPEC-0024:IT-09, SPEC-0019:IT-09 e SPEC-0039:IT-05. A ferramenta lê IT-05 e IT-09 como testes desta spec e reprova o G1. Falta trocar esses números pelos nomes das classes, por emenda aprovada pela pessoa; nenhum comportamento ou teste muda. | Lido plan_test_ids e contract_digest em tools/sdd/spec_graph.py: a seção 4 faz parte do texto aprovado, então mudar pede emenda. Não foram criadas tags falsas. | thomas | Emenda v2 — a linha cita só os nomes das classes; aprovada por thomas em 2026-12-29 | 2026-12-29 |

## 10. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Para status implemented o validate exige tudo preenchido, todo teste do plano com PASS + evidência e a Definição de Pronto marcada. -->

### O que foi entregue
- No celular, a comanda bloqueada que toca em "Sair" ou vota lê o motivo uma vez só, e ele não se repete quando a Fila se atualiza.
- `/tv/entrar` aberto pelo endereço leva à tela da TV, em vez de dar erro.
- O código da TV e o endereço dos avisos não aparecem quando `SyncReply`, `NowModel` ou `AlertAddress` viram texto.
- O teste da limpeza das buscas conta só as linhas de log da própria limpeza.

### Como foi feito
Testes em `7f0fe21` e `4117698`; código em `1b672b2`.

- `QueuePageAsync` tira o erro quando a comanda está bloqueada e ele é igual ao texto da faixa. A resposta continua 422, e outro erro continua aparecendo.
- O que a SPEC-0049 fez para esconder a faixa repetida ficou igual: ainda serve em Buscar e Minhas.
- `GET /tv/entrar` usa o `MapAction` da SPEC-0049, num grupo aberto a todos.
- Os três tipos ganharam um `ToString` com só o nome, como `StaffSession`. O JSON da TV não mudou.

### Prova de Correção
Em `4117698`, antes do código, UT-01, IT-01, IT-02, IT-03 e E2E-01 falharam: o texto mostrava o código e o endereço, o aviso vinha como erro, `/tv/entrar` dava 405 e o celular mostrava 2 avisos em vez de 1. Em `1b672b2` os cinco passam, e a suíte completa não teve falha.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | O código não aparece, e a propriedade continua devolvendo o valor (`SyncReply` por reflexão, como em `SecretsInTextTests`) | PASS | `SecretsInTextTests.cs`, `SecretsInTextTests.cs`; CI 52615834202 do PR 60 |
| IT-01 | Recebe 422 sem erro da ação, com o aviso uma vez só, dentro do trecho ao vivo, e a sessão continua aberta | PASS | `RequestsPausedTests.cs`; CI 52615834202 do PR 60 |
| IT-02 | Os dois recebem 303 para `/tv`, sem cookie novo, e a TV continua conectada | PASS | `OpenTvTests.cs`; CI 52615834202 do PR 60 |
| IT-03 | O endereço não aparece, e a propriedade continua devolvendo o valor (por reflexão: nenhum projeto de unidade enxerga o host) | PASS | `SecretsInTextTests.cs`; CI 52615834202 do PR 60 |
| E2E-01 | O aviso aparece uma vez só | PASS | `BlockedComandaTests.cs`; CI 52615834202 do PR 60 |

### Definição de Pronto
- [x] Teste de regressão falhou antes e passa depois da correção
- [x] Suíte completa, arquitetura e CI verdes (G2, G3, G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão existente mantido
- [x] Disponível no ambiente-alvo via pipeline (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Documentação/CHANGELOG atualizados quando aplicável (G7) — a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Outras ocorrências registradas como novas specs (ou nenhuma) — Nenhuma.

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 60, com merge commit.

### Pendências
Nenhuma.

## 11. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda, aprovada pelo humano. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-29 | A linha "Testes existentes que mudam" da seção 4 cita só os nomes das classes, sem os números de testes de outras specs | A ferramenta lia esses números como testes desta spec e reprovava o G1 (IMP-01). Nenhum comportamento ou teste muda | Nenhuma | thomas, 2026-12-29 |
