---
id: SPEC-0051
title: Nenhum segredo no texto dos registros
tier: lite
type: refactor
user_facing: false
security: [acesso]
status: implemented
created: 2026-12-28
parent:
depends_on: [SPEC-0040]
consumes_contract: []
touches: ["src/Modules/Playback/Juker.Modules.Playback.Contracts/TvSession.cs", "src/Modules/Sessions/Juker.Modules.Sessions.Contracts/**", "tests/Juker.Modules.*.UnitTests/**"]
adrs: []
external: []
size: S
approved_by: thomas
approved_at: 2026-12-29
approved_via: chat
approved_contract: sha256:87096669464b9987cbc4b63d4b4eb1fbcb903a1da9b7c1eda6806799274ff423;emendas=0
---

# SPEC-0051 — Nenhum segredo no texto dos registros


## 1. Problema
Quatro tipos mostram um segredo quando viram texto: `TvSession` e `GuestSession`, o código de sessão; `VenuePin`, o código da TV e o passe do QR; `EntryAttempt`, o código digitado e a rede do celular. Hoje nenhuma linha de log os escreve. Uma linha nova, escrita com pressa, escreveria. A SPEC-0040 já corrigiu os da equipe, mas quatro deles ficaram sem teste (ACH-06 e ACH-07).

## 2. Causa Raiz
Todo `record` do C# ganha um `ToString` que lista todas as propriedades. Os quatro tipos usam esse padrão. `EnterCommand` leva um `EntryAttempt` dentro e mostra o que ele mostrar.

## 3. Mudança Proposta
Os quatro tipos passam a ter um `ToString` próprio, que devolve só o nome do tipo, como `StaffSession` já faz. Nenhuma propriedade, assinatura ou comportamento muda.

Ganham também o teste que faltava: `StaffSession`, `SavedStaff`, `FindStaffSessionQuery` e `SignOutCommand`.

**Padrão seguido:** `StaffSession.cs` e `tests/Juker.Modules.Venues.UnitTests/SecretsInTextTests.cs`.

**Rollback:** reverter o merge.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | ler no log um código de sessão, o código da TV ou o passe do QR para entrar no lugar de alguém | o texto desses tipos só tem o nome deles; a sessão devolvida continua com o código, que abre a tela | regra do produto | UT-01, UT-02 |

### Propriedades
Nenhuma — são oito tipos, cada um com o seu caso.

## 4. Plano de Testes (TDD)
- **CH-01** — Dado `StaffSession`, `SavedStaff`, `FindStaffSessionQuery` e `SignOutCommand` com um segredo inventado, quando viram texto, então o segredo não aparece (já é assim; falta o teste).
- **UT-01** — Dado `GuestSession`, `VenuePin`, `EntryAttempt` e `EnterCommand` com código, passe e rede inventados, quando viram texto, então nenhum desses valores aparece, e as propriedades continuam devolvendo cada um.
- **UT-02** — Dado `TvSession` com um código inventado, quando vira texto, então o código não aparece, e `Token` continua devolvendo o código.
- Integração/E2E: N/A — nenhuma entrada, saída ou tela muda.

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
**Fase 1: texto sem segredo**
- [x] CH-01 verde no código atual, antes da mudança
- [x] Red: UT-01 e UT-02 falhando pelo motivo certo
- [x] Green: `ToString` próprio nos quatro tipos
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] Relatório de Entrega (G7); G6 N/A até haver servidor

## 8. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência. -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 399fa00 | 2026-12-28 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: unit_venues exit 0 (verde: duration: 2s 426ms); unit_sessions exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_playback exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 129ms) — 90c40d3 | 2026-12-29 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:58.14); suítes afetadas 6/14: unit_venues exit 0 (duration: 2s 448ms); unit_sessions exit 0 (duration: 463ms); unit_playback exit 0 (duration: 2s 250ms); web exit 0 (duration: 11s 149ms); it_produto exit 0 (duration: 4s 893ms); arquitetura exit 0 (duration: 4s 426ms); lint exit 0 () — 492eab8 | 2026-12-29 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 169ms) — 492eab8 | 2026-12-29 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente (subagente ad9a4a33f96f5dc74): APPROVED em 492eab8 — 492eab8 | 2026-12-29 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:01:02.07); test exit 0 (duration: 9m 56s 780ms); test_integration exit 0 (duration: 9m 33s 414ms); test_e2e exit 0 (duration: 7m 29s 317ms); arch_test exit 0 (duration: 4s 840ms); security_scan exit 0 ([90m5:30AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — e2df8fe | 2026-12-29 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-29 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2026-12-29 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 58cd918 (árvore suja) | 2026-12-29 |

### Histórico de reprovações
- G2 FAIL 2026-12-29 — build exit 0 (Time Elapsed 00:00:58.89); suítes afetadas 6/14: unit_venues exit 0 (duration: 2s 416ms); unit_sessions exit 0 (duration: 483ms); unit_playback exit 0 (duration: 2s 315ms); web exit 0 (duration: 11s 793ms); it_produto exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (duration: 4s 241ms); lint exit 0 () — 492eab8
- G2 PASS 2026-12-29 — depois de 1 reprovação(ões)

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-29T07:33:58Z | review | minor | segredo-em-tostring | Mais três tipos mostram segredo no texto: SyncReply.Code, NowModel.TvCode e AlertAddress.Value (o endereço dos avisos). Nenhum log os escreve hoje; ficam fora dos quatro tipos desta spec | spec:SPEC-0052 | SPEC-0052, proposta (manual) | — |

## 10. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Para status implemented o validate exige tudo preenchido, todo teste do plano com PASS + evidência e a Definição de Pronto marcada. -->

### O que foi entregue
O código da sessão do cliente e da TV, o código de entrada, o passe do QR e a rede de quem entra não aparecem mais quando um desses dados vira texto. Se alguém um dia os escrever num log, sai só o nome do tipo.

### Como foi feito
Testes em `eb5a561` e `90c40d3`; código em `492eab8`.

- `TvSession`, `GuestSession`, `VenuePin` e `EntryAttempt` ganharam um `ToString` próprio, como `StaffSession` já tinha. Nenhuma propriedade mudou.
- `EnterCommand` já estava certo; ganhou o teste que faltava.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | O segredo não aparece (já é assim; falta o teste) | PASS | `SecretsInTextTests.cs`; CI 52491047839 do PR 58 |
| UT-01 | Nenhum desses valores aparece, e as propriedades continuam devolvendo cada um | PASS | `SecretsInTextTests.cs`; CI 52491047839 do PR 58 |
| UT-02 | O código não aparece, e `Token` continua devolvendo o código | PASS | `SecretsInTextTests.cs`; CI 52491047839 do PR 58 |

### Definição de Pronto
- [x] Teste de regressão falhou antes e passa depois da correção
- [x] Suíte completa, arquitetura e CI verdes (G2, G3, G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão existente mantido
- [x] Disponível no ambiente-alvo via pipeline (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Documentação/CHANGELOG atualizados quando aplicável (G7) — a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Outras ocorrências registradas como novas specs (ou nenhuma) — Mais três tipos ainda mostram segredo no texto: `SyncReply`, `NowModel` e `AlertAddress` (ACH-01). Nenhum log os escreve hoje; estão na SPEC-0052, proposta, à espera da aprovação da pessoa.

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 58, com merge commit.

### Pendências
Mais três tipos ainda mostram segredo no texto: `SyncReply`, `NowModel` e `AlertAddress` (ACH-01). Nenhum log os escreve hoje; estão na SPEC-0052, proposta, à espera da aprovação da pessoa.

## 11. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda, aprovada pelo humano. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
