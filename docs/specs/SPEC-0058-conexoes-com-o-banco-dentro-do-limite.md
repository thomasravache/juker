---
id: SPEC-0058
title: Conexões com o banco dentro do limite
tier: lite
type: fix
user_facing: false
security: [recurso-caro]
status: in-progress
created: 2027-01-01
parent:
depends_on: [SPEC-0035]
consumes_contract: []
touches: ["deploy/compose.yaml", "tests/Juker.IntegrationTests/Package/**", "tests/Juker.IntegrationTests/Queue/**"]
adrs: [ADR-0025]
external: []
size: S
approved_by: thomas
approved_at: 2027-01-01
approved_via: chat
approved_contract: sha256:8331a45d3aa9be6c0963ac78306230bff7d00c148fd7e07b80c38d06e286dcf3;emendas=0
---

# SPEC-0058 — Conexões com o banco dentro do limite

## 1. Problema
Quando muitos celulares chegam no mesmo instante, ou quando o banco trava por uns segundos, clientes recebem erro 500 em vez de esperar.

Achado em 01/01/2027, no ensaio do pacote nesta máquina, antes de qualquer servidor. Foram 150 celulares, o painel e a TV, com um processador para o Juker e um para o banco, como numa VPS pequena. Duas rodadas de cada:

| No mesmo instante | Hoje | Com o limite de 20 |
|---|---|---|
| 150 clientes entram no bar, sem nada travado | 31 e 28 recebem erro | nenhum |
| 150 pedem uma música, com a fila travada por 4 segundos | 23 e 24 recebem erro | nenhum |
| 150 abrem a fila, com os bares travados por 4 segundos | 21 e 24 recebem erro | nenhum |
| Batidas da TV com erro, na rodada inteira | 2 e 6 | nenhuma |

A trava imita um disco lento. Depois dessas rajadas, o Juker segura as conexões por minutos, e a cópia dos dados pode não entrar no banco. Duas tentativas de atualizar pararam nessa hora com "A cópia falhou. Nada foi atualizado."

**No bar,** acontece quando todos os celulares voltam juntos, depois de uma queda da internet ou de uma atualização, ou quando o disco do servidor engasga numa noite cheia. Com os celulares espalhados no tempo, 150 deles usam poucas conexões e nada falha.

**Esperado:** quem passa do limite espera uma vaga, e a cópia e a atualização sempre conseguem entrar no banco.

## 2. Causa Raiz
`deploy/compose.yaml` não diz quantas conexões o Juker pode abrir com o banco. O padrão do Npgsql é 100, e o Postgres aceita 100 no total, contando a cópia e os comandos de administração. Quando elas acabam, o Postgres recusa a próxima (`53300: sorry, too many clients already`), e a recusa vira erro 500.

Nenhum teste pegava: o Postgres dos testes aceita 500 (`tests/Juker.TestKit/PostgresFixture.cs`).

## 3. Mudança Proposta
No `deploy/compose.yaml`, a conexão do Juker ganha `;Maximum Pool Size=20`. Com as 20 ocupadas, o pedido seguinte espera uma vaga por até 15 segundos, que é o padrão do Npgsql.

**Por que 20:** com 50 ou com 20, 300 clientes entraram no mesmo instante quase no mesmo tempo (700 e 744 ms), e o banco ficou com 173 e 104 MB, contra 285 MB de hoje. No pior momento das rodadas havia 22 conexões, contando a da trava. Com um comando de administração, que tem o mesmo limite, e a cópia ao mesmo tempo, ainda sobra metade das 100.

**Por que o limite menor não trava o Juker:** quem segura uma conexão e espera outra pode travar todos. Por isso a revisão da SPEC-0020 pediu para não reduzir o limite (ACH-04). Conferido agora no código:

- com o Juker no ar, só a batida da TV e o "Pular" do painel usam duas conexões ao mesmo tempo. Há uma TV por bar, e ela só manda uma batida depois de a anterior responder ou de desistir dela;
- o pedido de música busca no catálogo antes de esperar a vez, e por isso usa uma conexão de cada vez. O CH-01 prende isso;
- a busca no YouTube solta a conexão antes de esperar a resposta.

A mesma rodada, com só 3 conexões, também passou inteira sem erro.

**Rever o número** com 10 bares ou mais no mesmo servidor, porque a TV de cada um usa duas conexões.

**Não muda:** o limite do Postgres, o código do Juker, as telas e os scripts. O Aspire continua sem o limite, porque só serve para desenvolver.

**Descartado:** aumentar o limite do Postgres gasta mais memória e só adia o problema. Pôr o número no código o separaria do banco, que é definido neste mesmo arquivo.

**Padrão seguido:** a conexão já montada em `deploy/compose.yaml`, e os testes `RunningPackageTests.cs`, da pasta `tests/Juker.IntegrationTests/Package`, e `TogetherTests.cs`, da pasta `tests/Juker.IntegrationTests/Queue`.

**Rollback:** voltar a linha e rodar `./atualizar.sh` com a mesma imagem. Não há dado novo.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | recurso-caro | Uma pessoa abre 150 páginas no mesmo instante para derrubar o banco | Os acessos dela esperam uma vaga. Nenhum recebe 500, e a cópia roda logo depois | v5.0.0-15.2.2 | IT-01 |

### Propriedades
Nenhuma — o limite é um número fixo, sem cálculo.

## 4. Plano de Testes (TDD)
- **CH-01** — Dado o Juker inteiro, com só 3 conexões com o banco, quando 20 comandas pedem músicas diferentes no mesmo instante, então os 20 pedidos entram na fila.
- Unidade: N/A — a mudança é de configuração, e só o pacote no ar a prova.
- **IT-01** — Dado o pacote no ar, com a tabela dos bares travada por 4 segundos, quando 150 acessos chegam no mesmo instante ao endereço de um bar que não existe, então os 150 recebem 404 e nenhum recebe 500; e o `./copia.sh`, rodado logo depois, termina com a cópia pronta.
- E2E: N/A — nenhuma tela muda, e o defeito só existe no pacote, que é onde o IT-01 roda.

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
**Fase 0: caracterização**
- [ ] CH-01 escrito, passando no código atual, com commit antes de qualquer mudança

**Fase 1: o limite**
- [ ] Red: escrever o IT-01 com a tag `SPEC-0058:IT-01` e confirmar que falha pelo motivo certo
- [ ] Green: `;Maximum Pool Size=20` na conexão do Juker, em `deploy/compose.yaml`
- [ ] Validar: build, testes e arquitetura (G2 e G3)

**Fase 2: integração e entrega**
- [ ] Review independente (G4)
- [ ] Integração com a CI verde (G5) e H2
- [ ] Relatório de Entrega (G7); CHANGELOG no PR de versão

## 8. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência. -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 99e22be | 2027-01-01 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: it_produto exit 0 (verde: duration: 4s 753ms); pacote exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 224ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 23 aviso(s)) — 3f7ef84 | 2027-01-01 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:01:03.86); suítes afetadas 4/14: it_produto exit 0 (duration: 4s 767ms); pacote exit 0 (duration: 5m 52s 237ms); arquitetura exit 0 (duration: 4s 096ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 22 aviso(s)); lint exit 0 () — 496755a | 2027-01-01 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 071ms) — 496755a | 2027-01-01 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em 496755a; ACH-01 resolvido, ACH-02 registrado, nenhum achado novo — 496755a | 2027-01-01 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:58.41); test exit 0 (duration: 10m 18s 687ms); test_integration exit 0 (duration: 9m 51s 580ms); test_e2e exit 0 (duration: 7m 42s 005ms); arch_test exit 0 (duration: 4s 011ms); security_scan exit 0 ([90m8:10AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — f890daa | 2027-01-01 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2027-01-01 |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

### Histórico de reprovações
- G4 FAIL 2027-01-01 — revisor independente: CHANGES_REQUESTED em 2ff3aff (ACH-01 major no teste; ACH-02 minor no texto); a correção está certa — bcf74b7
- G4 PASS 2027-01-01 — depois de 1 reprovação(ões)

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2027-01-01T09:56:51Z | review | major | teste-instavel | IT-01 falha com 2 respostas 500, mesmo com a correção, quando roda depois de um teste que derruba o Postgres: o SharedPackage.OnAirAsync espera o /health/ready, que usa outro grupo de conexões, e as do Juker ainda estão mortas | teste:tests/Juker.IntegrationTests/Package/SharedPackage.cs | na ordem que falhava (um teste derruba o Postgres e o IT-01 vem depois): antes, em 2ff3aff, 148 respostas 404 e 2 respostas 500, em 2 de 2 rodadas; depois, em 496755a, 6 de 6 rodadas verdes de quem escreveu e a classe inteira 17/17 na mesma ordem, numa cópia do revisor (manual) | 2027-06-30 |
| ACH-02 | 2027-01-01T09:56:52Z | review | minor | texto-impreciso | o limite vale por grupo de conexões, e o Juker tem dois: o dos módulos e o da conferência de saúde; o teto do processo é 20 + 20, não 20. Cabe nas 100, e o Caddy fecha /health para quem está fora |  |  |  |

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
