---
id: SPEC-0049
title: Acertos de tela depois do ensaio
tier: lite
type: fix
user_facing: true
security: none
status: implemented
created: 2026-12-28
parent:
depends_on: [SPEC-0019, SPEC-0023, SPEC-0024, SPEC-0040, SPEC-0047]
consumes_contract: []
touches: ["src/Web/Juker.Web/**", "tests/Juker.Web.UnitTests/**", "tests/Juker.IntegrationTests/Web/**", "tests/Juker.E2ETests/Tv/**", "tests/Juker.E2ETests/Pages/**"]
adrs: []
external: []
size: S
approved_by: thomas
approved_at: 2026-12-29
approved_via: chat
approved_contract: sha256:353b2b5a33d7e3df9f134e10798cfc4ce510c21cd3edeb32923ae8b5521a9d2b;emendas=0
---

# SPEC-0049 — Acertos de tela depois do ensaio


## 1. Problema
Seis incômodos pequenos, vistos nas revisões e nas telas da demonstração:

1. **TV:** em "A seguir", "Votos: +4" ocupa tanto que o nome do artista aparece cortado depois de poucas letras.
2. **Termos de uso:** depois do aceite, a página não tem link de volta. Quem chega por Ajustes só sai pelo botão Voltar do navegador.
3. **Painel:** ao abrir o bar, "TV sem sinal há 960 min" obriga a fazer conta. "Música pausada há 130 min." tem o mesmo problema.
4. **Endereço de uma ação recusada:** depois de um erro, o endereço que fica no navegador é o da ação. Aberto de novo (uma aba recuperada, por exemplo), mostra um erro genérico, no celular e no painel.
5. **Pedidos pausados:** quem tenta pedir lê "O bar pausou os pedidos por enquanto." duas vezes, uma embaixo da outra.
6. **"Cantar esta":** num clipe com nome de uma letra, como "É (Ao Vivo)", o botão abre Buscar sem procurar nada.

## 2. Causa Raiz
1. `tv.css`: comanda e votos não encolhem (`flex: none`), e o artista fica com o que sobra da linha.
2. A SPEC-0047 não pediu o link.
3. `NowFragment.razor` escreve sempre em minutos.
4. As ações só existem por POST: o GET no mesmo endereço responde 405.
5. A faixa do topo e o erro da ação têm o mesmo texto, e a tela mostra os dois.
6. `KaraokeTitle` tira o que está entre parênteses e sobra uma letra; Buscar exige duas.

## 3. Mudança Proposta
1. **TV:** em "A seguir", os votos passam a ser um ícone de polegar (`thumbs-up`, do mesmo conjunto dos outros, em `Icon.razor`) seguido de "+4" ou "−2", sem a palavra "Votos". Saldo 0 continua sem aparecer. Troca o texto que a SPEC-0019 definiu para a TV; no celular e no painel nada muda.
2. **Termos:** com os termos aceitos, a página ganha o link "Voltar aos ajustes", que leva a `/admin/ajustes`. Sem aceite, nada muda.
3. **Tempo no painel**, nos dois textos: até 59 min, "há 12 min"; de 1 h a 23 h 59, "há 2 h", em horas completas; de 24 h em diante, "há mais de 1 dia".
4. **Endereço de ação aberto por GET:** 303 para a tela da ação, com o mesmo acesso dela.

| Endereço | Vai para |
|---|---|
| `/b/{slug}/karaoke`, `/youtube`, `/pedidos`, `/link` | `/b/{slug}/buscar` |
| `/b/{slug}/pedidos/{id}/remover`, `/pedidos/{id}/voto`, `/sair` | `/b/{slug}/fila` |
| `/admin/pular`, `/pausar`, `/continuar`, `/pedidos`, `/youtube`, `/fila/{id}/remover`, `/vetar`, `/vetar/desfazer`, `/bloquear`, `/desbloquear`, `/recomecar`, `/sair` | `/admin` |
| `/admin/ajustes/voltar-a-tocar`, `/senha`, `/tv/desconectar` | `/admin/ajustes` |

5. **Pedidos pausados:** quando o erro da ação é igual à faixa, aparece só o erro.
6. **"Cantar esta":** se sobrar menos de 2 letras, vale o título inteiro.

**Não muda:** nenhum `.Contracts`, tabela, regra da fila nem ação. Abrir um endereço de ação por GET nunca faz a ação.

**Padrão seguido:** `Admin/NowEndpoints.cs` e `Guest/InsideEndpoints.cs` (rotas e `SeeOther`), `Shared/Icon.razor`, `Admin/SettingsPage.razor` (link com `Button Plain`).

**Rollback:** reverter o merge; não há dado novo.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
N/A — só textos, desenho e redirecionamentos para telas que já existem, com o mesmo acesso delas.

### Propriedades
Nenhuma — são poucos casos, todos escritos nos testes.

## 4. Plano de Testes (TDD)
- Caracterização: N/A — as telas já são presas pelos testes das specs de origem; só mudam os que conferem os textos trocados aqui.
- **UT-01** — Dado o painel (bUnit) com a TV sem sinal e a música pausada há 1, 59, 60, 119, 1.439 e 1.440 min, quando desenhado, então os dois textos dizem "há 1 min", "há 59 min", "há 1 h", "há 1 h", "há 23 h" e "há mais de 1 dia".
- **UT-02** — Dado a página dos termos (bUnit), quando desenhada com aceite, então tem o link "Voltar aos ajustes" para `/admin/ajustes`; sem aceite, não tem.
- **UT-03** — Dado os títulos "É (Ao Vivo)", "(Ao Vivo)", "É" e "Evidências (Ao Vivo)", quando "Cantar esta" monta a busca, então ela é "É (Ao Vivo)", "(Ao Vivo)", "É" e "Evidências".
- **IT-01** — Dado um cliente dentro do bar e a Ana no painel, quando cada endereço da tabela é aberto por GET, então responde 303 para a tela da tabela e nada muda na fila, nos votos, nos vetos, nas sessões nem na TV; sem sessão, responde o mesmo que a tela dele; e o POST de cada um continua fazendo a ação.
- **IT-02** — Dado o bar com os pedidos pausados, quando a comanda 12 pede uma música por Buscar e por Minhas, então a resposta é 422 e "O bar pausou os pedidos por enquanto." aparece uma vez só; abrindo Buscar sem pedir, também uma vez.
- **E2E-01** — Dado a TV com três próximas de títulos longos, artista "Mulher Banda" (12 letras), comanda 300 e saldo +12, quando desenhada em 1920×1080 e em 1280×720, então o nome do artista aparece inteiro, o saldo aparece com o ícone e as três músicas cabem sem corte embaixo.

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
**Fase 1: painel, termos, endereços de ação, pausa e "Cantar esta"**
- [x] Red: UT-01, UT-02, UT-03, IT-01 e IT-02 falhando pelo motivo certo; testes antigos com os textos novos
- [x] Green: `NowFragment`, página dos termos, GET das ações com 303, aviso de pausa uma vez e `KaraokeTitle`
- [x] Refactor e validação (G2/G3)

**Fase 2: votos na TV**
- [x] Red: E2E-01
- [x] Green: ícone `thumbs-up` e saldo em "A seguir"; emenda do texto da TV na SPEC-0019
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 791ms) — 30f30eb | 2026-12-29 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:59.57); suítes afetadas 4/14: web exit 0 (duration: 11s 897ms); it_produto exit 0 (duration: 4s 776ms); e2e exit 0 (duration: 7m 28s 743ms); arquitetura exit 0 (duration: 4s 021ms); lint exit 0 () — 193cbdd | 2026-12-29 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 145ms) — 193cbdd | 2026-12-29 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente (subagente ad9a4a33f96f5dc74): APPROVED em 4984c8f e 193cbdd — 193cbdd | 2026-12-29 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:28.87); test exit 0 (duration: 9m 47s 610ms); test_integration exit 0 (duration: 9m 20s 151ms); test_e2e exit 0 (duration: 7m 26s 553ms); arch_test exit 0 (duration: 4s 111ms); security_scan exit 0 ([90m5:58AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — e2df8fe (árvore suja) | 2026-12-29 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-29 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2026-12-29 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 3acc752 (árvore suja) | 2026-12-29 |

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-29T07:33:59Z | review | minor | aviso-repetido | Comanda bloqueada com a Fila aberta que toca em Sair vê o aviso uma vez e, cerca de 4 s depois, o trecho ao vivo traz a faixa igual. Só visual; antes desta entrega os dois apareciam desde o começo | spec:SPEC-0052 | SPEC-0052, proposta (manual) | — |

## 10. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Para status implemented o validate exige tudo preenchido, todo teste do plano com PASS + evidência e a Definição de Pronto marcada. -->

### O que foi entregue
Seis acertos de tela. Na TV, "A seguir" mostra os votos com um ícone de polegar e "+4", e o nome do artista cabe inteiro. A página dos termos ganhou o link "Voltar aos ajustes". O painel diz "há 2 h" ou "há mais de 1 dia" no lugar de centenas de minutos. O endereço de uma ação, aberto de novo, leva à tela dela em vez de um erro. O aviso de pedidos pausados aparece uma vez só. "Cantar esta" procura também músicas com nome de uma letra.

### Como foi feito
Testes em `1fdaebd`, `30f30eb` e `193cbdd`; código em `4984c8f`.

- `MapAction` (`Shared/ActionRoutes.cs`) registra o POST e o GET de cada ação no mesmo grupo e com o mesmo acesso; o GET só redireciona.
- `GuestBands.razor` recebe o erro da ação do `GuestFrame` por `CascadingValue` e não repete o mesmo texto. Vale também para comanda bloqueada.
- O ícone é o `thumbs-up` do mesmo conjunto dos outros, escondido do leitor de tela.
- Para o nome do artista caber com folga, o vídeo da TV passou de 71% para 70,5% da largura (a SPEC-0021 pede 70% ou mais).
- Título com número também conta: "22 (Ao Vivo)" procura "22".
- O texto da TV na SPEC-0019 mudou por emenda.

### Prova de Correção
Os testes novos falharam em `30f30eb` (G1) e passam em `193cbdd` (G2): 405 no lugar de 303, aviso duas vezes, minutos no lugar de horas e artista cortado na TV.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Os dois textos dizem "há 1 min", "há 59 min", "há 1 h", "há 1 h", "há 23 h" e "há mais de 1 dia" | PASS | `ElapsedTimeTests.cs`; CI 52491047839 do PR 58 |
| UT-02 | Tem o link "Voltar aos ajustes" para `/admin/ajustes`; sem aceite, não tem | PASS | `TermsPageTests.cs`; CI 52491047839 do PR 58 |
| UT-03 | Ela é "É (Ao Vivo)", "(Ao Vivo)", "É" e "Evidências" | PASS | `KaraokeTests.cs`; CI 52491047839 do PR 58 |
| IT-01 | Responde 303 para a tela da tabela e nada muda na fila, nos votos, nos vetos, nas sessões nem na TV; sem sessão, responde o mesmo que a tela dele; e o POST de cada um… | PASS | `ActionAddressTests.cs`; CI 52491047839 do PR 58 |
| IT-02 | A resposta é 422 e "O bar pausou os pedidos por enquanto." aparece uma vez só; abrindo Buscar sem pedir, também uma vez | PASS | `RequestsPausedTests.cs`; CI 52491047839 do PR 58 |
| E2E-01 | O nome do artista aparece inteiro, o saldo aparece com o ícone e as três músicas cabem sem corte embaixo | PASS | `NextSongsTests.cs`; CI 52491047839 do PR 58 |

### Definição de Pronto
- [x] Teste de regressão falhou antes e passa depois da correção
- [x] Suíte completa, arquitetura e CI verdes (G2, G3, G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão existente mantido
- [x] Disponível no ambiente-alvo via pipeline (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Documentação/CHANGELOG atualizados quando aplicável (G7) — a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Outras ocorrências registradas como novas specs (ou nenhuma) — Comanda bloqueada que toca em "Sair" com a Fila aberta volta a ver o aviso repetido depois de uns 4 s, só visual (ACH-01). `POST /tv/entrar`, fora da tabela, ainda responde 405 quando reaberto. Os dois estão na SPEC-0052, proposta, à espera da aprovação da pessoa.

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 58, com merge commit.

### Pendências
Comanda bloqueada que toca em "Sair" com a Fila aberta volta a ver o aviso repetido depois de uns 4 s, só visual (ACH-01). `POST /tv/entrar`, fora da tabela, ainda responde 405 quando reaberto. Os dois estão na SPEC-0052, proposta, à espera da aprovação da pessoa.

## 11. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda, aprovada pelo humano. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
