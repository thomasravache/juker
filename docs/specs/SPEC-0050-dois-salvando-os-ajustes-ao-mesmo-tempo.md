---
id: SPEC-0050
title: Dois salvando os Ajustes ao mesmo tempo
tier: lite
type: fix
user_facing: true
security: none
status: in-progress
created: 2026-12-28
parent:
depends_on: [SPEC-0040]
consumes_contract: []
touches: ["src/Web/Juker.Web/Admin/Settings*", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Admin/SettingsTests.cs"]
adrs: []
external: []
size: S
approved_by: thomas
approved_at: 2026-12-29
approved_via: chat
approved_contract: sha256:5e5db46b79cffa8f9f182530e286158d034fb64f51ca5188bb6c1a9070857639;emendas=0
---

# SPEC-0050 — Dois salvando os Ajustes ao mesmo tempo


## 1. Problema
Ana e Beto abrem Ajustes ao mesmo tempo. Ana muda "Músicas esperando por comanda" de 3 para 2 e salva. Beto, com a página antiga aberta, muda só o nome do bar e salva: o limite volta para 3 sem ninguém saber. O esperado é Beto ser avisado antes de desfazer a mudança da Ana.

## 2. Causa Raiz
O formulário de Ajustes manda os oito campos de uma vez, e `SettingsEndpoints.SaveAsync` grava todos. Ele não sabe quais regras a pessoa estava vendo quando abriu a página (SPEC-0040, ACH-01).

## 3. Mudança Proposta
A página leva escondido, no campo `visto`, um resumo das oito regras que ela mostrou: o SHA-256 delas, em hexadecimal. Ao salvar, o servidor calcula o resumo das regras em vigor.

- **Igual:** segue como hoje.
- **Diferente, ausente ou malformado:** nada é gravado. Responde 422 com a página já mostrando as regras em vigor e, no alto, "Outra pessoa mudou os ajustes enquanto você editava. Os campos já mostram o que vale agora: refaça a sua mudança e salve."
- **Regra salva igual à que já vale** (dois toques, ou os dois fizeram a mesma mudança): se o que foi enviado é o que está em vigor, responde 303 como hoje, sem aviso.
- Depois de um erro de campo (422 "Confira os campos marcados."), o `visto` continua sendo o da página que a pessoa abriu.

**Não muda:** `UpdateAsync`, a tabela e os textos dos campos. A conferência fica na tela, e não no módulo. Dois envios no mesmo instante, com milésimos de diferença, ainda podem passar: aceito, porque um bar tem duas ou três pessoas mexendo nisso.

**Padrão seguido:** `versao` da página dos termos (SPEC-0047), que recusa o aceite de um texto que já mudou.

**Rollback:** reverter o merge; não há dado novo.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
N/A — o resumo não é segredo nem dá acesso: quem o forja só grava as regras do próprio bar, o que a equipe já pode fazer.

### Propriedades
Nenhuma — é uma comparação de igual ou diferente, com todos os casos no IT-01.

## 4. Plano de Testes (TDD)
- Caracterização: N/A — salvar, errar e gravar já são presos pela SPEC-0040.
- **UT-01** — Dado a página de ajustes (bUnit), quando desenhada com as regras padrão, então tem o campo escondido `visto`; trocando uma regra por vez, o valor dele muda em cada uma das oito; e com erro de campo ele é o que veio no formulário.
- **IT-01** — Dado Ana e Beto com a página aberta e o limite 3, quando Ana salva `porComanda=2` e depois Beto salva um nome novo, então Ana recebe 303 e Beto, 422 com o aviso, o limite 2 no campo e o nome em vigor; nada do Beto foi gravado; ao salvar de novo pela página que recebeu, vale o nome novo com o limite 2. Sem `visto` e com `visto=abc`, 422 e nada muda. Repetindo o envio que já valeu, 303.
- **E2E-01** — Dado Ajustes aberto no celular e no tablet, quando o tablet salva e depois o celular salva outra coisa, então o celular mostra o aviso no alto e o valor do tablet, e o segundo envio dele dá "Ajustes salvos. Já estão valendo."

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
**Fase 1: o resumo das regras mostradas**
- [ ] Red: UT-01, IT-01 e E2E-01 falhando pelo motivo certo
- [ ] Green: campo `visto` e a conferência ao salvar
- [ ] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [ ] Review independente (G4)
- [ ] Integração + CI verde (G5) e H2
- [ ] Relatório de Entrega (G7); G6 N/A até haver servidor

## 8. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência. -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 399fa00 | 2026-12-28 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 796ms) — 4509069 | 2026-12-29 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:55.45); suítes afetadas 4/14: web exit 0 (duration: 11s 547ms); it_produto exit 0 (duration: 4s 782ms); e2e exit 0 (duration: 7m 28s 181ms); arquitetura exit 0 (duration: 4s 182ms); lint exit 0 () — f18420e | 2026-12-29 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 842ms) — f18420e | 2026-12-29 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente (subagente ad9a4a33f96f5dc74): APPROVED em 2483ace e f18420e — f18420e | 2026-12-29 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:27.21); test exit 0 (duration: 9m 51s 111ms); test_integration exit 0 (duration: 9m 26s 481ms); test_e2e exit 0 (duration: 7m 24s 226ms); arch_test exit 0 (duration: 4s 358ms); security_scan exit 0 ([90m6:26AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — e2df8fe (árvore suja) | 2026-12-29 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-29 |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-29T07:33:59Z | review | minor | leitura-a-mais | Todo salvamento lê também as vetadas e o estado da TV, que só servem para desenhar a recusa; efeito desprezível |  |  |  |

## 10. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Para status implemented o validate exige tudo preenchido, todo teste do plano com PASS + evidência e a Definição de Pronto marcada. -->

### O que foi entregue

### Como foi feito

### Prova de Correção
<!-- type fix: teste de regressão falhou antes (commit red + saída) e passa depois (commit green + execução). Outros tipos: "N/A". -->

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|

### Definição de Pronto
- [ ] Teste de regressão falhou antes e passa depois da correção
- [ ] Suíte completa, arquitetura e CI verdes (G2, G3, G5)
- [ ] Review independente sem achados blocker/major (G4)
- [ ] Padrão existente mantido
- [ ] Disponível no ambiente-alvo via pipeline (G6)
- [ ] Documentação/CHANGELOG atualizados quando aplicável (G7)
- [ ] Outras ocorrências registradas como novas specs (ou nenhuma)

### Deploy

### Pendências

## 11. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda, aprovada pelo humano. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
