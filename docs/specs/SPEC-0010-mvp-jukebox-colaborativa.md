---
id: SPEC-0010
title: Primeira noite: o Juker num bar de verdade
tier: epic
type: feature
status: implemented
created: 2026-09-30
depends_on: []
adrs: [ADR-0001, ADR-0020, ADR-0021, ADR-0022, ADR-0023, ADR-0024, ADR-0025, ADR-0026]
external: []
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:2a7c3d66aa117fbd430f706382d900bc29b449115369ff7f0056e4d8340064a7;emendas=1
---

# SPEC-0010 — Primeira noite: o Juker num bar de verdade (Épico)

## 1. Visão
Numa sexta-feira real, o cliente aponta a câmera para o QR Code da TV, digita a comanda e pede uma música, sem cadastro. A TV toca os clipes em sequência, uma música de cada comanda por rodada. O gerente pula, pausa, tira música da fila e bloqueia quem abusa, pelo tablet ou pelo celular. Quando ninguém pede nada, toca a playlist da casa. Se a internet cair, a música volta sozinha junto com ela.

Frase do produto: "Uma música de cada comanda por rodada. Ninguém paga para passar na frente."

O épico termina com tudo pronto e ensaiado numa máquina só, sem servidor, domínio, chave ou conta. Ligar no bar de verdade é o épico SPEC-0042, que depende do dono.

## 2. Escopo
**Objetivos (dentro do escopo):**
- Base acertada para construir sem ninguém por perto: testes confiáveis, contratos entre os módulos, kit corrigido e comandos (SPEC-0031, SPEC-0032, SPEC-0033, SPEC-0034).
- Segurança básica (SPEC-0009), base das telas (SPEC-0007) e telas que se atualizam sozinhas (SPEC-0048).
- Bar, equipe e regras da noite, criados por comando (SPEC-0011).
- Entrada com a comanda e o código da TV (SPEC-0013).
- Catálogo do bar por planilha, com busca que perdoa erro de digitação (SPEC-0015), e a planilha montada a partir de canais e playlists do YouTube (SPEC-0016).
- Fila justa e bloqueio de comanda (SPEC-0018).
- Reprodução decidida pelo servidor e TV que volta sozinha (SPEC-0020).
- As três telas: TV (SPEC-0021, com a decisão do que fazer em cada falha na SPEC-0045), cliente (SPEC-0024) e gerente (SPEC-0023).
- Pacote que sobe com dois comandos, com cópia de segurança e volta para a versão anterior (SPEC-0035).
- Ensaio de uma sexta-feira inteira, com quedas (SPEC-0036).

**Não-objetivos (fora do escopo):**
- Votos, busca no YouTube pelo cliente, link colado, modo karaokê, resumo da noite, ajustes pela tela, termos de uso e avisos de problema: épico SPEC-0037.
- Teste na TV do bar, chave do YouTube, servidor e domínio: épico SPEC-0042.
- Cobrança, cadastro próprio de bares, deploy automático, aplicativo instalável, Spotify, ranking, pedido pago, telão com letra própria e chamada de cantor: só se o piloto der certo.

## 3. Arquitetura Alvo
**Contexto:** projeto existente. A espinha dorsal fica: um servidor .NET 10, cinco módulos, PostgreSQL 18, regras de arquitetura e CI. Mudam as telas (ADR-0020), a atualização delas (ADR-0021), as sessões (ADR-0022) e a execução (ADR-0025).

```
Celular do cliente (/b/{bar})     TV do bar (/tv)        Painel do gerente (/admin)
        │ páginas prontas               │ pergunta a cada 2 s     │ páginas prontas
        │ + JavaScript pequeno          │ + player do YouTube     │ + JavaScript pequeno
        └───────────────────────── Juker.Host ────────────────────┘
   Venues ── bar, equipe, regras da noite     Sessions ── código da TV, comanda, aparelho
   Catalog ── músicas, busca, vetos           Queue ── pedidos, ordem justa, bloqueio
   Playback ── TV conectada, o que toca, pausa
        (os módulos conversam por chamada direta aos .Contracts, SPEC-0032)
```

Fluxos principais:
1. **Pedir:** celular → Queue confere o bar, a comanda, o bloqueio, a música e os limites → a fila mostra a posição na atualização seguinte.
2. **Tocar:** a TV avisa o fim da música → Playback encerra o pedido e pede o próximo à Queue → a resposta já traz a próxima música.
3. **Bloquear:** o gerente bloqueia a comanda → a Queue, numa operação só, grava o bloqueio, tira os pedidos dela e encerra a música dela, se estiver tocando → a TV recebe a próxima na batida seguinte.

**Decisões (ADRs):** ADR-0001 e ADR-0004 continuam. Novas: ADR-0020 (telas), ADR-0021 (atualização por consulta), ADR-0022 (sessões e separação entre bares), ADR-0023 (chamadas diretas), ADR-0024 (YouTube), ADR-0025 (execução) e ADR-0026 (processo).

**Regras de arquitetura a garantir (G3):** ARQ-01 a ARQ-08 continuam valendo; a ARQ-07 fica mais estreita (SPEC-0032). A SPEC-0007 acrescenta a ARQ-09 e as regras de texto das telas.

## 4. Decomposição
| Spec | Título | Tier | Tipo | Tamanho | Depende de | Consome contrato de |
|---|---|---|---|---|---|---|
| SPEC-0031 | Testes prontos para o piloto automático | full | foundation | M | — | — |
| SPEC-0032 | Contratos entre os módulos | full | foundation | M | SPEC-0031 | — |
| SPEC-0033 | Kit e host sem armadilhas | full | foundation | M | SPEC-0031 | — |
| SPEC-0034 | Comandos, banco atualizado e tarefas diárias | full | foundation | M | SPEC-0032, SPEC-0033 | — |
| SPEC-0009 | Segurança básica e sessões | full | feature | M | SPEC-0032, SPEC-0033 | — |
| SPEC-0007 | Base das telas | full | feature | M | SPEC-0009 | — |
| SPEC-0011 | Bar, regras da noite e equipe | full | feature | M | SPEC-0009, SPEC-0034 | — |
| SPEC-0013 | Entrada com comanda e código da TV | full | feature | M | SPEC-0009, SPEC-0034 | — |
| SPEC-0015 | Catálogo: importar e buscar | full | feature | M | SPEC-0011, SPEC-0032, SPEC-0034 | — |
| SPEC-0018 | Fila justa e bloqueio de comanda | full | feature | M | SPEC-0032, SPEC-0034 | — |
| SPEC-0020 | Reprodução e TV conectada | full | feature | M | SPEC-0009, SPEC-0034 | — |
| SPEC-0048 | Trecho ao vivo e formulários | full | feature | M | SPEC-0007 | — |
| SPEC-0045 | Decisão da TV | full | feature | M | SPEC-0007, SPEC-0020 | — |
| SPEC-0021 | Tela da TV | full | feature | M | SPEC-0007, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020, SPEC-0045 | — |
| SPEC-0024 | Telas do cliente | full | feature | M | SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020 | — |
| SPEC-0023 | Painel do gerente | full | feature | M | SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020 | — |
| SPEC-0035 | Pacote de execução | full | foundation | M | SPEC-0007, SPEC-0034 | — |
| SPEC-0016 | Montar o catálogo a partir do YouTube | full | feature | M | SPEC-0015 | — |
| SPEC-0036 | Ensaio geral | full | feature | M | SPEC-0016, SPEC-0021, SPEC-0023, SPEC-0024, SPEC-0035 | — |

Descontinuadas, com o motivo em cada uma: SPEC-0012 (tempo real por bar) e SPEC-0022 (bloqueio de comanda).

## 5. Estratégia de Entrega
- **Ambientes:** só esta máquina e o CI. Não há ambiente no ar até a SPEC-0006.
- **Entrega por onda:** cada spec entra na `main` por um PR com a CI verde. Nenhum merge publica nada.
- **Feature flags:** N/A — não há bar usando o Juker durante a construção.
- **Rollback:** reverter o merge; as migrations só acrescentam.
- **Métricas de sucesso pós-release:** nas quatro primeiras sextas do piloto, pelo resumo da noite (SPEC-0039): das comandas que entram, pelo menos 60% pedem música; no máximo 1 música pulada a cada 10 tocadas; e nem silêncio nem música parada no meio acima de 10 s (linhas "Maior silêncio" e "Música parada no meio"). Com o número de comandas abertas, que o dono informa, pelo menos 25% delas pedem música. E a pergunta que decide: o dono quer de novo na sexta que vem?

## 6. Riscos & Mitigações
- O YouTube recusar o uso em bar ou mudar as regras — risco aceito pelo dono em 2026-09-30; a fonte de vídeo é trocável (ADR-0007) e o teste na TV real (SPEC-0043) pode ser feito já, antes de tudo ficar pronto.
- Anúncio aparecer mesmo com a conta Premium — só o teste na TV real responde (SPEC-0043).
- Internet do bar cair — a música para, porque o vídeo vem do YouTube; o bar usa o plano B de `docs/piloto.md`, e a TV volta sozinha (SPEC-0021).
- Juker cair — a TV termina a música e toca as da casa que já recebeu (SPEC-0020, SPEC-0045 e SPEC-0036).
- Defeito que só aparece com tudo junto — ensaio de uma noite inteira, com quedas, antes de ir para o bar (SPEC-0036).
- Agente sozinho escolher errado — contratos, textos e testes fechados antes; dúvida sem resposta vira impedimento, não invenção.

## 7. Critérios de Aceite do Épico
- [x] O cliente entra só com a comanda e o código da TV, busca uma música e a vê na fila com a posição — SPEC-0024:E2E-01
- [x] A TV conecta com o usuário e a senha do painel, toca a fila em sequência e segue sozinha quando um vídeo é recusado — SPEC-0021:E2E-01
- [x] O gerente pula, pausa, remove, bloqueia uma comanda e recomeça a fila pelo tablet — SPEC-0023:E2E-01
- [x] Uma sexta-feira simulada com várias comandas toca em ordem justa, sem duas seguidas da mesma comanda enquanto outra espera — SPEC-0036:E2E-01
- [x] Com o servidor caindo e voltando no meio da noite, a TV continua tocando e a fila não se perde — SPEC-0036:E2E-02

## 8. Questões em Aberto
Respostas do fundador que continuam valendo:
- [x] Limite por comanda — 3 músicas pendentes por comanda, compartilhado entre os celulares dela (thomas, 2026-09-30)
- [x] Duração máxima do vídeo — 10 min, configurável pelo bar (thomas, 2026-09-30)
- [x] Auto-remoção por votos — sim, saldo ≤ -5, configurável; vai para o épico SPEC-0037 (thomas, 2026-09-30)
- [x] Rotação do PIN — a cada 15 min, aceitando o anterior (thomas, 2026-09-30)
- [x] Vários celulares por comanda — sim, dividem o limite e 1 voto por música por comanda (thomas, 2026-09-30)
- [x] Peso do voto — só reordena dentro da mesma vez (thomas, 2026-09-30)
- [x] Fim da noite — horário de virada configurável, padrão 06:00 (thomas, 2026-09-30)
- [x] Comanda válida — faixa configurável pelo bar (thomas, 2026-09-30)
- [x] Bloqueado vota? — não; modo ouvinte só leitura (thomas, 2026-09-30)
- [x] Bloqueio remove os pedidos pendentes? — sim (thomas, 2026-09-30)
- [x] Bloqueio anula os votos já dados? — sim (thomas, 2026-09-30)
- [x] Pausar/retomar do gerente — entra na primeira noite (thomas, 2026-09-30)
- [x] "Pedir de novo" — conta no limite normalmente; vai para o épico SPEC-0037 (thomas, 2026-09-30)
- [x] Fonte de mídia — YouTube Premium do bar, player embutido, risco dos termos aceito (thomas, 2026-09-30)
- [x] Buscas no YouTube por comanda — 5 por noite, configurável; vai para o épico SPEC-0037 (thomas, 2026-09-30)
- [x] Repetição — sem duplicar na fila e bloqueio de 60 min após tocar, configurável (thomas, 2026-09-30)
- [x] Música pulada pelo gerente conta como a vez da comanda — sim (thomas, 2026-09-30)

Escolhas novas, propostas por claude em 2026-12-24, que passam a valer com a aprovação deste épico:
- [x] Como a fila escolhe a próxima? — A comanda que está há mais tempo sem começar uma música; quem ainda não ouviu nada passa na frente. Troca a regra "tocadas na noite + posição", em que quem chegava às 23h tocava três seguidas (proposta de claude, 2026-12-24)
- [x] O que fica para depois da primeira noite? — Votos, busca no YouTube pelo cliente e modo karaokê; as músicas de karaokê do catálogo já podem ser pedidas (proposta de claude, 2026-12-24)
- [x] Quem cria o bar e muda as regras da noite? — Quem instala, por comando; a tela de ajustes vem no épico SPEC-0037 (proposta de claude, 2026-12-24)
- [x] O mesmo celular pode usar quantas comandas? — Uma por noite, com uma correção de número (proposta de claude, 2026-12-24)
- [x] Quantas TVs por bar? — Uma conectada; para mais telas, um divisor HDMI (proposta de claude, 2026-12-24)
- [x] Por quanto tempo ficam os dados da noite? — 30 dias; depois são apagados sozinhos (proposta de claude, 2026-12-24)
- [x] E se alguém ficar chutando o código da TV? — O bar aceita 300 códigos digitados em 12 h; depois disso, naquela noite só se entra pelo QR Code (proposta de claude, 2026-12-24)

## 9. Aprovação (H1)
Uma aprovação humana cobre o épico e as specs filhas apresentadas junto com ele. Registrada no frontmatter (`approved_by`, `approved_at`) do épico e de cada filha.

## 10. Registro de Impedimentos
<!-- Problemas que envolvem várias filhas (conflito de integração da onda, CI quebrado, decisão transversal). Impedimento que trava uma filha específica vai na própria filha. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## 11. Relatório de Entrega
**O que foi entregue.** O menor Juker que roda numa sexta-feira de bar, inteiro nesta máquina:

- **Cliente:** lê o QR Code da TV ou digita o código, informa a comanda, busca no catálogo do bar, pede, acompanha a fila e tira o próprio pedido.
- **TV:** conecta com o usuário e a senha do painel, toca a fila, pula sozinha o vídeo recusado e segue tocando quando o servidor cai.
- **Gerente:** pula, pausa, remove, bloqueia comanda e recomeça a fila, no celular ou no tablet.
- **Fila justa:** uma música de cada comanda por rodada.
- **Quem mantém:** comandos `juker admin`, catálogo por planilha e o pacote de `deploy/`, com cópia e restauração do banco.

**Como.** 19 specs filhas, uma de cada vez, nesta ordem: 0031, 0032, 0033, 0009, 0034, 0007, 0011, 0013, 0015, 0018, 0020, 0016, 0035, 0045, 0048, 0021, 0023, 0024 e 0036. Cada uma teve testes escritos antes do código, revisão independente, suíte completa e CI verde antes do merge (PRs 24 a 42). Nada foi publicado: não há ambiente no ar até a SPEC-0006, e as imagens não vão para registro nenhum.

**Critérios de aceite.** Os cinco da seção 7 passaram na suíte completa do G5 e na CI da SPEC-0036, que roda todas as jornadas juntas.

| Critério | Teste | Resultado |
|---|---|---|
| Entrar, buscar e ver a posição na fila | SPEC-0024:E2E-01 | PASS |
| TV conecta, toca em sequência e segue depois de um vídeo recusado | SPEC-0021:E2E-01 | PASS |
| Gerente pula, pausa, remove, bloqueia e recomeça | SPEC-0023:E2E-01 | PASS |
| Sexta-feira em ordem justa | SPEC-0036:E2E-01 | PASS |
| Servidor cai e volta sem perder pedido | SPEC-0036:E2E-02 | PASS |

**Métricas.** No pacote: página de entrada com 86.373 bytes (limite de 133.120), JavaScript do cliente com 5.039 bytes (limite de 35.840) e mediana de 0,51 s até responder ao toque com rede e processador lentos (meta de 3 s). As métricas do bar só existem depois da primeira noite.

**Pendências.**

- Nunca rodou com vídeo de verdade nem na TV do bar: SPEC-0043. Falta também conferir num iPhone e no Firefox.
- Chave do YouTube: SPEC-0044. Servidor, domínio e segredos: SPEC-0006.
- Melhorias já escritas: épico SPEC-0037, que pede uma nova autorização para ser construído.
- `Admin/NowForm.cs` responde 500 a formulário malformado, só para a equipe: pede uma spec `lite`.
- Faltam dois testes da TV: o do prazo de 15 s dos arquivos da página e o do aviso "Sem conexão com o Juker" nesse caso (SPEC-0021, ACH-05 e ACH-06).
- Propostas de emenda esperam a decisão da pessoa: as das SPEC-0023 e SPEC-0024 estão no Relatório de Entrega de cada uma; a da SPEC-0048, no achado ACH-07 dela.

## 12. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| escopo | 2026-12-24 | O épico vira "Primeira noite": 19 filhas em nova ordem; votos, busca no YouTube e modo karaokê vão para a SPEC-0037; servidor, chave e teste na TV vão para a SPEC-0042; a próxima música é da comanda que está há mais tempo sem começar uma | Construir primeiro o menor produto que roda numa sexta-feira real, sem servidor, chave ou conta | todas as filhas; SPEC-0012 e SPEC-0022 descontinuadas | thomas, 2026-12-24 |
