---
id: SPEC-0037
title: Logo depois da primeira noite
tier: epic
type: feature
status: implemented
created: 2026-12-24
depends_on: []
adrs: [ADR-0020, ADR-0022, ADR-0023, ADR-0024]
external: []
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:38d981ad53f35ff6f5e1ab3daa211ac747630a84d41a9aad8232441d604b3b20;emendas=0
---

# SPEC-0037 — Logo depois da primeira noite (Épico)

## 1. Visão
Com a primeira noite funcionando, o Juker ganha o que faz o bar querer repetir: o cliente procura no YouTube a música que o bar não tem, vota nas dos outros, canta no modo karaokê e pede de novo a que gostou. O dono vê o resumo da noite, muda as regras sem chamar ninguém e quem cuida do Juker descobre o problema antes dele.

## 2. Escopo
**Objetivos (dentro do escopo):**
- Buscar no YouTube, com limite por comanda e sem estourar a cota gratuita (SPEC-0014).
- Colar o link de um vídeo do YouTube (SPEC-0046).
- Conferir todo dia se os vídeos do catálogo ainda tocam (SPEC-0038).
- Resumo da noite para o dono, e o comando que apaga os dados de uma comanda a pedido dela (SPEC-0039).
- Votos que mudam a ordem dentro da rodada e tiram da fila a música rejeitada (SPEC-0019).
- Modo karaokê (SPEC-0017).
- Ajustes e troca de senha no painel (SPEC-0040).
- Termos de uso, aceitos antes de usar o painel (SPEC-0047).
- "Minhas músicas" com "Pedir de novo" (SPEC-0041).
- Aviso por mensagem quando a TV cai, a música para ou o servidor falha (SPEC-0008).

**Não-objetivos (fora do escopo):**
- Fila de cantores, microfone, pontuação e letra própria: decisão do fundador de 2026-09-30.
- Cobrança, cadastro próprio de bares, aplicativo instalável, Spotify, ranking e pedido pago: só se o piloto der certo.
- Qualquer coisa que exija chave ou conta para ser construída: os testes usam respostas gravadas do YouTube.

## 3. Arquitetura Alvo
**Contexto:** projeto existente, depois do épico SPEC-0010. Nenhum módulo, projeto ou serviço novo: as specs acrescentam membros aos `.Contracts` e telas às pastas que já existem.

- **Fora do catálogo:** o que vem do YouTube por busca ou link nunca aparece na busca comum; só na tela de quem buscou.
- **Cota:** o servidor inteiro divide 100 buscas gratuitas por dia; por isso há limite por comanda, por hora e por dia, e resultado guardado por 7 dias.
- **Votos:** mudam a ordem só entre as comandas que ainda não tocaram na rodada atual. A regra "nunca duas seguidas da mesma comanda com outra esperando" continua valendo.
- **Avisos:** saem por um endereço configurado por quem instala; sem ele, nada é enviado.

**Decisões (ADRs):** ADR-0020 (telas), ADR-0022 (sessões e dados por bar), ADR-0023 (chamadas diretas entre módulos) e ADR-0024 (YouTube: cota, guarda por 30 dias e tipo escolhido por uma pessoa). Nenhuma decisão transversal nova.

**Regras de arquitetura a garantir (G3):** ARQ-01 a ARQ-09 e as regras de texto da SPEC-0007 continuam valendo.

## 4. Decomposição
| Spec | Título | Tier | Tipo | Tamanho | Depende de | Consome contrato de |
|---|---|---|---|---|---|---|
| SPEC-0014 | Buscar no YouTube | full | feature | M | SPEC-0016, SPEC-0023, SPEC-0024, SPEC-0036 | — |
| SPEC-0038 | Conferir as músicas do YouTube todo dia | full | feature | M | SPEC-0014 | — |
| SPEC-0039 | Resumo da noite e pedido para apagar dados | full | feature | M | SPEC-0038 | — |
| SPEC-0019 | Votos | full | feature | M | SPEC-0021, SPEC-0039 | — |
| SPEC-0017 | Modo karaokê | full | feature | M | SPEC-0014 | — |
| SPEC-0046 | Colar o link do YouTube | full | feature | M | SPEC-0014 | — |
| SPEC-0040 | Ajustes no painel | full | feature | M | SPEC-0019 | — |
| SPEC-0047 | Termos de uso no painel | full | feature | M | SPEC-0040 | — |
| SPEC-0041 | Minhas músicas e pedir de novo | full | feature | M | SPEC-0024, SPEC-0036 | — |
| SPEC-0008 | Saber antes do dono do bar | full | foundation | M | SPEC-0036 | — |

## 5. Estratégia de Entrega
- **Ambientes:** esta máquina e o CI; depois da SPEC-0006, o servidor do bar recebe a versão nova com o comando de atualização da SPEC-0035.
- **Entrega por onda:** cada spec entra na `main` por um PR com a CI verde e vale para o bar na atualização seguinte.
- **Feature flags:** N/A — a busca no YouTube já tem chave por bar ("Aceitar músicas do YouTube") e fica desligada sem a chave da API.
- **Rollback:** voltar para a versão anterior com o comando da SPEC-0035; as migrations só acrescentam.
- **Métricas de sucesso pós-release:** em quatro sextas, pelo resumo da noite (SPEC-0039): mais comandas pedindo e mais pedidos por noite do que nas primeiras sextas; a lista "Procuraram e não acharam" diminui; e, perguntando ao dono, o aviso da SPEC-0008 chegou antes da reclamação dele.

## 6. Riscos & Mitigações
- Cota do YouTube acabar no meio da noite — limite por comanda, por hora e por dia; resultado guardado por 7 dias (SPEC-0014); link colado não gasta busca (SPEC-0046).
- Voto virar arma contra uma comanda — um voto por música por comanda, só dentro da rodada, saldo configurável para tirar da fila, e a equipe vê quem votou contra (SPEC-0019).
- Vídeo sair do ar sem aviso — conferência diária e falha na TV tiram a música da busca (SPEC-0038 e SPEC-0020).
- Dado do YouTube guardado além do permitido — nova consulta todo dia, ou exclusão em 30 dias (SPEC-0038 e SPEC-0014).

## 7. Critérios de Aceite do Épico
- [x] Uma música que não está no catálogo é achada no YouTube, pedida e entra na fila — SPEC-0014:E2E-01
- [x] O link de um vídeo colado no celular vira pedido na fila — SPEC-0046:E2E-01
- [x] O painel mostra há quantos dias o catálogo não é conferido, e a música que saiu do ar some da busca — SPEC-0038:E2E-01
- [x] O dono vê quantas comandas pediram, o que tocou e quanto silêncio houve na noite — SPEC-0039:E2E-01
- [x] Votos mudam a ordem dentro da rodada e o saldo de -5 tira a música da fila — SPEC-0019:E2E-01
- [x] Com o modo karaokê ligado, a busca mostra só karaokê e o pedido toca a versão karaokê — SPEC-0017:E2E-01
- [x] O dono muda o limite por comanda no painel e a regra vale na hora — SPEC-0040:E2E-01
- [x] O painel só abre depois que alguém da equipe aceita os termos de uso — SPEC-0047:E2E-01
- [x] O cliente pede de novo uma música que já pediu — SPEC-0041:E2E-01
- [x] TV sem sinal por 5 min gera um aviso, e a volta gera outro — SPEC-0008:IT-01

## 8. Questões em Aberto
Escolhas propostas por claude em 2026-12-24, que passam a valer com a aprovação deste épico:
- [x] O que o voto muda na nova regra da fila? — A ordem entre as comandas que ainda não tocaram na rodada atual; sem voto, a ordem é a da fila justa (proposta de claude, 2026-12-24)
- [x] O que vem do YouTube entra no catálogo do bar? — Não: só quem buscou pode pedir, e o dado some em até 30 dias; o catálogo do bar continua escolhido por pessoas (proposta de claude, 2026-12-24)
- [x] Quantos links cada comanda pode colar por noite? — 10 (proposta de claude, 2026-12-24)
- [x] Quem aceita os termos de uso? — O primeiro da equipe a entrar no painel, uma vez por bar (proposta de claude, 2026-12-24)
- [x] Alguém vê quem votou contra? — Só a equipe do bar, para achar a comanda que abusa; os clientes veem o saldo (proposta de claude, 2026-12-24)

## 9. Aprovação (H1)
Uma aprovação humana cobre o épico e as specs filhas apresentadas junto com ele. Registrada no frontmatter (`approved_by`, `approved_at`) do épico e de cada filha.

## 10. Registro de Impedimentos
<!-- Problemas que envolvem várias filhas (conflito de integração da onda, CI quebrado, decisão transversal). Impedimento que trava uma filha específica vai na própria filha. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## 11. Relatório de Entrega
**O que foi entregue.** As dez melhorias que vinham logo depois da primeira noite, todas nesta máquina:

- **Cliente:** acha no YouTube a música que não está no catálogo, cola o link de um vídeo, vota nas músicas da fila, canta em modo karaokê e pede de novo o que já pediu.
- **Dono:** vê o resumo da noite, muda as regras do bar e a senha em Ajustes e aceita os termos de uso antes de abrir o painel.
- **Quem mantém:** recebe aviso quando a TV fica sem sinal e apaga os dados de uma comanda por comando. O Juker confere o catálogo sozinho, todo dia.

**Como.** 10 specs filhas, uma de cada vez, nesta ordem: 0014, 0008, 0038, 0041, 0039, 0017, 0019, 0040, 0046 e 0047. Cada uma teve testes escritos antes do código, revisão independente, suíte completa e CI verde antes do merge (PRs 44 a 53). Nada foi publicado: não há ambiente no ar até a SPEC-0006.

**Critérios de aceite.** Os dez da seção 7 passaram na suíte completa do G5 e na CI da SPEC-0047, que roda todas as jornadas juntas.

| Critério | Teste | Resultado |
|---|---|---|
| Música de fora do catálogo é achada no YouTube e entra na fila | SPEC-0014:E2E-01 | PASS |
| Link colado vira pedido | SPEC-0046:E2E-01 | PASS |
| O painel diz há quantos dias o catálogo não é conferido, e a música fora do ar some da busca | SPEC-0038:E2E-01 | PASS |
| Resumo da noite | SPEC-0039:E2E-01 | PASS |
| Votos mudam a ordem e o saldo de -5 tira a música | SPEC-0019:E2E-01 | PASS |
| Modo karaokê | SPEC-0017:E2E-01 | PASS |
| O limite por comanda muda no painel e vale na hora | SPEC-0040:E2E-01 | PASS |
| O painel só abre com os termos aceitos | SPEC-0047:E2E-01 | PASS |
| Pedir de novo | SPEC-0041:E2E-01 | PASS |
| TV sem sinal por 5 min gera um aviso, e a volta gera outro | SPEC-0008:IT-01 | PASS |

**Métricas.** As do bar só existem depois da primeira noite.

**Pendências.**

- Nunca rodou com o YouTube de verdade nem na TV do bar: SPEC-0043 e SPEC-0044. Falta também conferir num iPhone e no Firefox; nenhuma spec cobre isso ainda. Servidor, domínio e segredos: SPEC-0006.
- **Resolver antes da SPEC-0006:** voltar à versão anterior pede um passo manual nos dados em três partes (SPEC-0014, ACH-01; SPEC-0019, ACH-02; SPEC-0046, ACH-02). A seção 5 deste épico cita só o comando da SPEC-0035.
- `ToString` com segredo em `TvSession`, `GuestSession`, `VenuePin` e `EntryAttempt` (SPEC-0040, ACH-07): pede uma spec `lite`. Nenhuma linha de log escreve esses objetos hoje. Falta também teste para o `ToString` de `StaffSession`, `SavedStaff`, `FindStaffSessionQuery` e `SignOutCommand`, que já esconde o segredo (ACH-06).
- Propostas de emenda esperam a decisão da pessoa: SPEC-0008, SPEC-0014, SPEC-0017, SPEC-0019, SPEC-0039, SPEC-0040 e SPEC-0046. O motivo de cada uma está no Relatório de Entrega ou no Registro de Achados dela.
- A decisão DEC-01 da SPEC-0038, já confirmada, ainda não está escrita na seção 6 dela.

## 12. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
