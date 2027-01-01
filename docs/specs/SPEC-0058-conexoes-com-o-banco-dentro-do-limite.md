---
id: SPEC-0058
title: Conexões com o banco dentro do limite
tier: lite
type: fix
user_facing: false
security: [recurso-caro]
status: proposed
created: 2027-01-01
parent:
depends_on: [SPEC-0035]
consumes_contract: []
touches: ["deploy/compose.yaml", "tests/Juker.IntegrationTests/Package/**"]
adrs: [ADR-0025]
external: []
size: S
approved_by:
approved_at:
---

# SPEC-0058 — Conexões com o banco dentro do limite


## 1. Problema
Quando o banco trava por uns segundos, ou quando muitos celulares chegam no mesmo instante, clientes recebem erro 500 em vez de esperar.

Achado em 01/01/2027, no ensaio do pacote nesta máquina, antes de qualquer servidor:

- Com a tabela dos bares travada por 4 segundos, como faria um disco lento, 150 pedidos no mesmo instante deram **52 erros 500**. Os outros 98 foram atendidos.
- Com 150 clientes entrando no mesmo instante, sem nada travado, uma de quatro rajadas deu 18 erros.
- Depois das rajadas, o Juker segura as conexões por minutos. As duas tentativas de atualizar nessa hora pararam com "A cópia falhou. Nada foi atualizado."

**No bar,** acontece quando todos os celulares voltam juntos, depois de uma queda da internet ou de uma atualização, ou quando o disco do servidor engasga numa noite cheia. Com o banco respondendo bem, 150 celulares usam poucas conexões e nada falha.

**Esperado:** quem passa do limite espera uma vaga, e a cópia e a atualização sempre conseguem entrar no banco.

## 2. Causa Raiz
`deploy/compose.yaml` não diz quantas conexões o Juker pode abrir com o banco. O padrão do Npgsql é 100, e o Postgres aceita 100 no total, contando a cópia e os comandos de administração. Quando elas acabam, o Postgres recusa a próxima (`53300: sorry, too many clients already`), e a recusa vira erro 500.

Nenhum teste pegava: o Postgres dos testes aceita 500 (`tests/Juker.TestKit/PostgresFixture.cs`).

## 3. Mudança Proposta
No `deploy/compose.yaml`, a conexão do Juker ganha `;Maximum Pool Size=20`. Com as 20 ocupadas, o pedido seguinte espera uma vaga por até 15 segundos, que é o padrão do Npgsql.

**Por que 20,** medido no mesmo ensaio:

| Conexões do Juker | Entrada mais demorada, com 300 no mesmo instante | Memória do banco depois das rajadas |
|---|---|---|
| 100, como hoje | 672 ms | 285 MB |
| 50 | 700 ms | 173 MB |
| 20 | 744 ms | 104 MB |

Um comando de administração tem o mesmo limite. Com ele e a cópia ao mesmo tempo, são no máximo 41 das 100.

**Não muda:** o limite do Postgres, o código do Juker, as telas e os scripts. O Aspire continua sem o limite, porque só serve para desenvolver.

**Descartado:** aumentar o limite do Postgres gasta mais memória e só adia o problema. Pôr o número no código o separaria do banco, que é definido neste mesmo arquivo.

**Padrão seguido:** a conexão já montada em `deploy/compose.yaml` e os testes de `tests/Juker.IntegrationTests/Package/RunningPackageTests.cs`.

**Rollback:** voltar a linha e rodar `./atualizar.sh` com a mesma imagem. Não há dado novo.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | recurso-caro | Uma pessoa manda 150 pedidos no mesmo instante para derrubar o banco | Os pedidos dela esperam na fila. Nenhum recebe 500, e a cópia roda logo depois | v5.0.0-15.2.2 | IT-01 |

### Propriedades
Nenhuma — o limite é um número fixo, sem cálculo.

## 4. Plano de Testes (TDD)
- Caracterização: N/A — o pacote já é preso pelos testes da SPEC-0035.
- Unidade: N/A — a mudança é de configuração, e só o pacote no ar a prova.
- **IT-01** — Dado o pacote no ar, com a tabela dos bares travada por 4 segundos, quando 150 pedidos chegam no mesmo instante ao endereço de um bar que não existe, então os 150 recebem 404 e nenhum recebe 500; e o `./copia.sh`, rodado logo depois, termina com a cópia pronta.
- E2E: N/A — nenhuma tela muda, e o defeito só existe no pacote, que é onde o IT-01 roda.

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
<!-- Preenchido na fase PLAN, após a aprovação. -->

## 8. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência. -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 984848c | 2027-01-01 |
| G1 Red | PENDING | | |
| G2 Green | PENDING | | |
| G3 Arquitetura | PENDING | | |
| G4 Review | PENDING | | |
| G5 Integração & CI | PENDING | | |
| H2 Integração aprovada | PENDING | | |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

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
