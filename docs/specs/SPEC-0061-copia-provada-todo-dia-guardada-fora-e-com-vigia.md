---
id: SPEC-0061
title: Cópia provada todo dia, guardada fora e com vigia
tier: full
type: foundation
user_facing: false
security: [acesso, dados-usuario, integracao]
status: proposed
created: 2027-01-01
parent: SPEC-0042
depends_on: [SPEC-0059, SPEC-0060]
consumes_contract: []
contract_version: 1
# breaking: "o que quebra para consumidores e como migrar"   # só se houver quebra; vai para o PR e pede `!` no título
touches: ["deploy/**", "docs/operations.md", "tests/Juker.CiTests/Server/**", "tests/Juker.IntegrationTests/Package/**"]
adrs: [ADR-0018, ADR-0025, ADR-0028]
external: []
size: M
approved_by:
approved_at:
---

# SPEC-0061 — Cópia provada todo dia, guardada fora e com vigia

## 1. Visão Geral
Toda madrugada o servidor copia o banco e prova que a cópia abre. O computador de Thomas busca a cópia sozinho, todo dia. Um vigia grátis avisa quando o site, a cópia ou o servidor tem problema.

## 2. Motivação & Escopo
**Motivação:** hoje a cópia só sai do servidor se alguém lembrar de baixar, uma vez por semana. Se o servidor sumir, pode se perder uma semana, e o ADR-0018 promete 24 horas. Também só se sabe se uma cópia serve ao restaurá-la à mão, a cada 3 meses.

**Objetivos (dentro do escopo):**
- Cópia diária restaurada num banco descartável antes de valer.
- Busca diária e automática pelo computador da pessoa, com chave que só lê cópias.
- Vigia de 5 em 5 minutos, com aviso de fora quando o próprio servidor para.

**Não-objetivos (fora do escopo):**
- Cópia na nuvem e cópia cifrada: entram quando o ADR-0028 mandar.
- Perder menos de 24 horas de dados.
- Gráficos e painel de monitoramento.

## 3. Dependências
- **Implementações necessárias:** SPEC-0059 — conta `publicador`, pastas e `preparar-servidor.sh`; SPEC-0060 — o porteiro, que ganha os pedidos de cópia.
- **Contratos consumidos:** N/A
- **Pré-requisitos externos:** nenhum para construir e testar. Para usar: conta grátis no Healthchecks.io, criada pela pessoa.

## 4. Decisão Arquitetural
**Contexto:** ADR-0018 e ADR-0028. Segue `copia.sh`, `copia-diaria.sh` e `baixar-copia.sh`, e a regra de o computador puxar e o servidor nunca enviar.

**Decisão:** o relógio do sistema chama os scripts no servidor e no computador. O vigia roda no servidor e dá sinal a um serviço de fora; quando o sinal para, o serviço avisa.

**Justificativa:** quem invadir o servidor não alcança as cópias do computador. Um serviço só cobre site, cópia, disco e servidor caído.

**Desvio do padrão existente:** Nenhum

**Alternativas descartadas:** mandar a cópia para o Google Drive ou o Backblaze B2 (pede uma credencial no servidor); guardar a cópia no GitHub (o repositório é público); painel de monitoramento no servidor (mais pesado que o Juker).

**ADRs:** ADR-0018, ADR-0025 e ADR-0028.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** copiar e provar em até 5 minutos, com até 512 MB a mais de memória durante a prova.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** a cópia tem nomes e senhas embaralhadas da equipe e os pedidos por comanda. No computador, pasta 700 e arquivo 600; some depois de 21 dias. O vigia de fora recebe só nomes de problema.
- **Disponibilidade e resiliência:** perda máxima de 24 horas com o servidor de pé, e de 48 se ele sumir com o computador ligado todo dia. Computador desligado busca ao ligar.
- **Acessibilidade (UI):** N/A — nenhuma tela muda.
- **Custo:** zero: o plano grátis do Healthchecks.io tem 20 verificações (página de preços lida em 2027-01-01); aqui se usa uma.

## 6. Artefato A — Contrato
**Interface:** `copia-diaria.sh` e `vigiar.sh` no servidor, `buscar-copias.sh` no computador e dois pedidos novos no porteiro

```text
servidor, 04:30        copia-diaria.sh: copia, restaura num Postgres sem rede e em memória, compara e só então marca como provada
                       compara: migrations aplicadas, número de bares e de pessoas da equipe
servidor, a cada 5 min vigiar.sh: confere a tabela e chama JUKER_VIGIA_URL; com problema, JUKER_VIGIA_URL/fail com os nomes
computador             buscar-copias.sh instalar <conta@servidor> [porta]   cria a chave de busca e agenda a busca diária
                       buscar-copias.sh buscar                              traz a provada mais nova, se ainda não está aqui

linha da chave de busca:  restrict,command="/usr/local/bin/juker-porteiro copias" ssh-ed25519 ...
pedidos, atendidos por um programa próprio que só lê a pasta das cópias:
          listar                 nome, tamanho, SHA-256 e hora das cópias provadas
          trazer <nome>          só nome que está na lista
          recebi <nome>          anota a hora da última busca
```

| Nome | O vigia avisa quando |
|---|---|
| `site` | o endereço público não dá 200 em 3 conferências seguidas |
| `certificado` | faltam menos de 10 dias para vencer |
| `copia` | a última cópia provada tem mais de 26 horas |
| `busca` | a última busca tem mais de 3 dias |
| `disco` | menos de 10 GB livres |
| `memoria` | menos de 500 MB livres |
| `reinicio` | reinício pendente há mais de 7 dias |
| sem sinal | 15 minutos; quem avisa é o serviço de fora |

- Cópia que não abre não é marcada, não apaga nenhuma outra, e o aviso de falha da SPEC-0006 sai na hora.
- A provada mais nova nunca é apagada, no servidor nem no computador. Os prazos continuam: 14 cópias no servidor, 21 dias no computador.
- O banco descartável some no fim, também quando falha. Cada vez começa limpando o que a anterior deixou.
- `JUKER_VIGIA_URL` é segredo, fica no `.env` e não aparece em registro nem na lista de processos.
- `buscar-copias.sh` toma o lugar do `baixar-copia.sh`. Em `docs/operations.md`, a restauração de 3 em 3 meses nesta máquina continua, e entra uma linha para cada nome da tabela, com o que fazer.

**Design:** N/A — sem interface

**Arquivos/módulos afetados:** ver `touches` no frontmatter.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Cópia boa | 04:30 | provada e guardada; nada sobra do banco descartável | IT-01 |
| Cópia ruim | arquivo estragado; banco fora | não vale; as antigas ficam; aviso sai | IT-01 |
| Buscar | nova; repetida; estragada no caminho; servidor fora | traz; não faz nada; recusa; diz e tenta no dia seguinte | IT-02 |
| Instalar duas vezes | já existe chave | para e não troca nada | IT-02 |
| Prazo | cópias de 1 a 30 dias, com a provada mais nova velha | ela fica | UT-01 |
| Vigia | cada linha, antes e depois do limite | nome certo; volta ao normal sozinho | UT-02, IT-03 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | com a chave de busca, pedir `trazer ../.env`, `publicar`, terminal ou túnel | recusado; `listar` e `trazer` certos passam | v5.0.0-5.3.2 | UT-03, IT-02 |
| AB-02 | dados-usuario | quem invade o servidor tenta apagar as cópias do computador | não há caminho do servidor para o computador; cópia que some lá continua aqui | ADR-0028 | IT-02 |
| AB-03 | dados-usuario | achar a cópia aberta que a prova deixou no disco | a prova vive em memória e some até quando é interrompida | v5.0.0-14.2.4 | IT-01 |
| AB-04 | integracao | saber algo do bar pelo serviço de fora | ele recebe só nomes da tabela | v5.0.0-14.2.3 | IT-03 |

### 6.3 Propriedades
Nenhuma — os limites e prazos são poucos e estão escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — `DailyBackupLockTests`, `DownloadBackupTests` e `ServerPackageTests` já prendem a cópia e a busca; os do `baixar-copia.sh` passam para o script novo.

### 7.2 Testes Unitários
- **UT-01** — Dadas cópias de várias idades, provadas e não, quando o prazo é aplicado, então sobram as da regra e sempre a provada mais nova.
- **UT-02** — Dados valores em volta de cada limite, quando o vigia confere, então sai o nome certo, e todo nome tem uma linha em `docs/operations.md`.
- **UT-03** — Dados pedidos certos, com `../`, com outro verbo e com nome fora da lista, quando chegam pela chave de busca, então só os certos passam.

### 7.3 Testes de Integração
- **IT-01** — Dado o pacote com um bar e uma pessoa da equipe, quando `copia-diaria.sh` roda, então a cópia fica provada e nenhum contêiner nem volume sobra; com o arquivo estragado, com o Postgres parado e com o script morto no meio, nada é marcado, as antigas ficam e o aviso sai uma vez.
- **IT-02** — Dado um SSH de verdade num contêiner com duas cópias, quando `buscar-copias.sh` roda, então a provada mais nova chega com os mesmos bytes e permissão 600, e `recebi` é anotado; repetir não baixa de novo; cortada no caminho, é recusada; apagadas no servidor, as daqui ficam; `instalar` de novo não troca a chave; terminal e túnel são recusados.
- **IT-03** — Dado um serviço de fora falso, quando cada problema acontece e passa, então ele recebe o nome e depois o sinal bom, sem endereço, número nem texto do bar; o endereço dele não aparece em nenhuma saída.

### 7.4 Testes de Contrato
- N/A — nenhuma spec consome este contrato.

### 7.5 Testes E2E
- N/A — nenhuma jornada de tela muda.

### 7.6 Outros
- `shellcheck` sem aviso nos scripts.
- **No servidor de verdade (G6):** uma cópia provada e buscada; restaurada nesta máquina, com o tempo anotado; `docker compose stop juker` por 20 minutos gera aviso de queda e de volta.

**Dublês e dados de teste:** servidor HTTP falso do próprio teste no lugar do Healthchecks.io; relógio simulado por arquivo de data.

**Ambiente de execução:** local com Docker e CI. Nenhum teste toca o servidor de verdade.

## 8. Plano de Rollout
- **Estratégia:** entra na primeira publicação. A pessoa cria a conta do vigia, cola o endereço no `.env` e roda `buscar-copias.sh instalar`.
- **Dados/schema:** N/A — não muda o banco.
- **Compatibilidade:** cópias antigas continuam restauráveis.
- **Observabilidade:** o próprio vigia.
- **Rollback:** desligar os dois temporizadores volta à cópia à mão.
- **Etapas de migração/coexistência:** N/A

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
<!-- Preenchido na fase PLAN, após a aprovação. Cada fase começa pelos testes. -->

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — d6d8ce7 | 2027-01-01 |
| G1 Red | PENDING | | |
| G2 Green | PENDING | | |
| G3 Arquitetura | PENDING | | |
| G4 Review | PENDING | | |
| G5 Integração & CI | PENDING | | |
| H2 Integração aprovada | PENDING | | |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
<!-- comportamento entregue do ponto de vista do usuário/sistema -->

### Como foi feito
<!-- decisões de implementação, módulos/arquivos principais, desvios e emendas (com versão), dívidas assumidas -->

### Prova de Correção
<!-- type fix: o teste de regressão falhou antes da correção (commit red + saída) e passa depois (commit green + execução). Outros tipos: "N/A". -->

### Verificação
<!-- Uma linha por teste do plano (todos os IDs da seção 7). Resultado: PASS. Evidência: execução de CI, commit ou relatório. -->
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|

### Definição de Pronto
- [ ] Todos os testes do plano passando e listados na Verificação
- [ ] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [ ] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [ ] Review independente sem achados blocker/major (G4)
- [ ] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [ ] Requisitos não-funcionais medidos com evidência (ou N/A justificado)
- [ ] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6)
- [ ] Observabilidade e rollback prontos conforme o Plano de Rollout
- [ ] Documentação raiz e CHANGELOG atualizados (G7)
- [ ] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7)
- [ ] Pendências registradas como novas specs (ou nenhuma)

### Deploy
<!-- ambiente(s), versão/tag, data, estratégia, estado da feature flag, execução do pipeline -->

### Pendências
<!-- specs criadas para o que ficou de fora, ou "Nenhuma" -->

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0061`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
