---
id: SPEC-0053
title: "Pedidos do teste em casa: busca ao digitar, karaokê e gêneros"
tier: epic
type: feature
status: implemented
created: 2026-12-30
depends_on: []
adrs: [ADR-0020, ADR-0021, ADR-0022, ADR-0024, ADR-0027]
external: []
approved_by: thomas
approved_at: 2026-12-30
approved_via: chat
approved_contract: sha256:3b13b67502ded51dba10b96f9ad86d9f05cfaa7a0c680c88118697f5e010871d;emendas=0
---

# SPEC-0053 — Pedidos do teste em casa: busca ao digitar, karaokê e gêneros (Épico)

## 1. Visão
Depois do teste em casa, o Juker fica mais fácil de usar e mais com a cara de cada bar. O cliente vê as músicas enquanto digita. O bar decide se tem karaokê e quais gêneros tocam, e o cliente só encontra o que combina com a casa.

## 2. Escopo
**Objetivos (dentro do escopo):**
- Resultado da busca no catálogo enquanto a pessoa digita (SPEC-0054).
- Karaokê ligado ou desligado pelo bar, em Ajustes (SPEC-0055).
- Gênero de cada música, vindo da planilha do catálogo (SPEC-0056).
- Gêneros escolhidos pelo bar, valendo para busca, sugestões, pedidos e karaokê (SPEC-0057).

**Não-objetivos (fora do escopo):**
- Buscar no YouTube enquanto digita: são só 100 buscas por dia para o Juker inteiro. Continua no botão.
- Descobrir o gênero sozinho pelo título, pelo canal ou pelo YouTube.
- Mudar o que a TV toca sozinha: a playlist da casa foi escolhida pelo bar e continua inteira.
- Ranking, login de clientes com histórico (também com Google), assinatura e cadastro de vários bares: ficam para depois que o Juker estiver no ar na VPS (decisão do fundador, 2026-12-30).
- A quarta ideia do teste, que ainda não foi lembrada: entra por emenda ou em spec própria.

## 3. Arquitetura Alvo
**Contexto:** projeto existente. Nenhum módulo, projeto, pacote ou serviço novo.

- **Venues** guarda o que o bar escolheu: karaokê, gêneros e se aceita vídeo do YouTube sem gênero conhecido.
- **Catalog** guarda o gênero de cada música e decide, numa regra pura só, o que o cliente daquele bar pode pedir.
- **Telas** mostram a escolha em Ajustes e obedecem em Buscar. O servidor confere de novo no pedido.

**Decisões (ADRs):** ADR-0027 (trecho que responde a quem digita), nova. Continuam valendo ADR-0020 (telas), ADR-0021 (trecho ao vivo), ADR-0022 (dados por bar) e ADR-0024 (YouTube: cota e tipo escolhido por uma pessoa).

**Regras de arquitetura a garantir (G3):** ARQ-01 a ARQ-09 e as regras de texto da SPEC-0007 continuam valendo.

## 4. Decomposição
| Spec | Título | Tier | Tipo | Tamanho | Depende de | Consome contrato de |
|---|---|---|---|---|---|---|
| SPEC-0054 | Busca que aparece enquanto digita | full | feature | M | — | — |
| SPEC-0056 | Gênero das músicas no catálogo | full | feature | M | — | — |
| SPEC-0055 | Karaokê ligado ou desligado pelo bar | full | feature | M | SPEC-0054 | — |
| SPEC-0057 | Gêneros que o bar toca | full | feature | M | SPEC-0055, SPEC-0056 | — |

## 5. Estratégia de Entrega
- **Ambientes:** esta máquina e o CI. O servidor do bar só existe depois da SPEC-0006.
- **Entrega por onda:** na ordem SPEC-0054, SPEC-0055, SPEC-0056 e SPEC-0057, uma por vez, porque elas mexem nos mesmos arquivos. Cada uma entra na `main` por um PR com a CI verde.
- **Feature flags:** N/A — sem ninguém mexer em Ajustes, o bar continua com karaokê e tocando de tudo.
- **Rollback:** reverter o merge; as migrations só acrescentam colunas.
- **Métricas de sucesso pós-release:** nas primeiras sextas, a lista "Procuraram e não acharam" e o que a equipe do bar contar.

## 6. Riscos & Mitigações
- Bar escolhe um gênero e o catálogo não tem música marcada, então a busca fica vazia — Ajustes mostra quantas músicas há em cada gênero e avisa quando não há nenhuma (SPEC-0057).
- Marcar gênero dá trabalho — uma playlist inteira recebe o gênero num comando só (SPEC-0056).
- Vídeo do YouTube fura o gênero do bar — com gênero escolhido, busca e link do YouTube ficam desligados, até o bar aceitar o risco em Ajustes (SPEC-0057).
- Texto pela metade sujar a lista "Procuraram e não acharam" — só conta o texto que ficou parado 3 s ou que foi enviado (SPEC-0054).

## 7. Critérios de Aceite do Épico
- [x] O cliente digita parte do nome e vê a música sem tocar em "Buscar" — SPEC-0054:E2E-01
- [x] A equipe desliga o karaokê em Ajustes e ele some do celular do cliente — SPEC-0055:E2E-01
- [x] Uma playlist importada com gênero deixa todas as músicas dela marcadas — SPEC-0056:IT-01
- [x] Num bar de rock, o samba do catálogo não aparece na busca nem no karaokê, e o rock aparece — SPEC-0057:E2E-01

## 8. Questões em Aberto
Escolhas propostas por claude em 2026-12-30, que passam a valer com a aprovação deste épico:
- [x] A busca ao digitar procura no YouTube? — Não, só no catálogo do bar (proposta de claude, 2026-12-30)
- [x] Karaokê desligado esconde só o botão? — Não: as versões karaokê também somem da busca e não podem ser pedidas (proposta de claude, 2026-12-30)
- [x] De onde vem o gênero? — Da planilha: um gênero para a playlist inteira, ou corrigido linha a linha (proposta de claude, 2026-12-30)
- [x] Música sem gênero aparece no bar que escolheu gênero? — Não; Ajustes diz quantas são (proposta de claude, 2026-12-30)
- [x] E o YouTube no bar que escolheu gênero? — Desligado, com uma caixa para o bar aceitar assim mesmo (proposta de claude, 2026-12-30)
- [x] A playlist da casa segue o gênero e o karaokê? — Na TV, não: o bar a escolheu, e filtrar poderia deixar a TV em silêncio. Nas sugestões do celular, sim (proposta de claude, 2026-12-30)

## 9. Aprovação (H1)
Uma aprovação humana cobre o épico e as specs filhas apresentadas junto com ele. Registrada no frontmatter (`approved_by`, `approved_at`) do épico e de cada filha.

## 10. Registro de Impedimentos
<!-- Problemas que envolvem várias filhas (conflito de integração da onda, CI quebrado, decisão transversal). Impedimento que trava uma filha específica vai na própria filha. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## 11. Relatório de Entrega
**O que foi entregue.** Os pedidos do teste em casa, todos nesta máquina:

- **Cliente:** vê as músicas do catálogo enquanto digita. Só encontra e só pede o que o bar toca, e Buscar diz quais são os gêneros.
- **Dono:** liga ou desliga o karaokê e marca os gêneros do bar em Ajustes, com o número de músicas de cada um. Com gêneros marcados, decide se aceita o YouTube mesmo assim.
- **Quem cuida do catálogo:** diz o gênero de uma playlist inteira com `--genre`, ou de cada música na planilha.

**Como.** 4 specs filhas, uma de cada vez: 0054, 0055, 0056 e 0057. Cada uma teve testes escritos antes do código, revisão independente, suíte completa e CI verde antes do merge (PRs 62, 63, 64 e 65). Nada foi publicado: não há ambiente no ar até a SPEC-0006.

**Critérios de aceite.** Os quatro da seção 7 passaram na suíte completa do G5 e na CI da SPEC-0057, que roda todas as jornadas juntas.

| Critério | Teste | Resultado |
|---|---|---|
| A música aparece enquanto o cliente digita | SPEC-0054:E2E-01 | PASS |
| O karaokê desligado some do celular do cliente | SPEC-0055:E2E-01 | PASS |
| A playlist importada com gênero deixa todas as músicas marcadas | SPEC-0056:IT-01 | PASS |
| No bar de rock, só o rock aparece, também no karaokê | SPEC-0057:E2E-01 | PASS |

**Métricas.** A lista "Procuraram e não acharam" só diz algo depois das primeiras noites no bar.

**Pendências.**

- Nunca foi usado num iPhone: a busca ao digitar precisa de um teste no Safari de verdade.
- O gênero depende de quem importa as playlists. Música sem gênero não aparece no bar que escolheu gêneros, e Ajustes diz quantas são.
- Pontos pequenos que esperam o aceite da pessoa: SPEC-0054 (ACH-02 e ACH-03) e SPEC-0055 (ACH-01). As duas leituras do contrato estão no relatório da SPEC-0057.
- A quarta ideia do teste em casa ainda não foi lembrada.

## 12. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda, aprovada pelo humano. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
