---
id: SPEC-0045
title: Decisão da TV
tier: full
type: feature
user_facing: false
security: [integracao]
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: [SPEC-0007, SPEC-0020]
consumes_contract: []
contract_version: 1
touches: ["src/Web/Juker.Web/wwwroot/js/tv/**", "tests/Juker.Web.UnitTests/Tv/**", "tests/Juker.IntegrationTests/Web/Tv/**", "tests/Juker.IntegrationTests/Juker.IntegrationTests.csproj"]
adrs: [ADR-0007, ADR-0020, ADR-0021, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:29cc12dd42e6fee0131c452cd2712099643f59a626add556235175791215a038;emendas=0
---

# SPEC-0045 — Decisão da TV

## 1. Visão Geral
A TV precisa saber sozinha o que fazer a cada meio segundo: tocar, esperar, trocar o vídeo que parou, seguir com as músicas da casa se o Juker cair e escolher o aviso da tela. Esta parte entrega essa decisão, provada em noites inteiras simuladas em segundos, antes de existir tela.

## 2. Motivação & Escopo
**Motivação:** silêncio numa sexta-feira é a pior falha que o Juker pode ter. O player não é nosso: às vezes recusa, trava, repete um aviso velho ou fica mudo. Descobrir isso só no navegador é lento e deixa caso de fora.

**Objetivos (dentro do escopo):**
- `core.js`: recebe o que aconteceu e devolve o que fazer, sem página, rede nem relógio.
- A tradução dos estados e dos erros do YouTube para os nomes do Juker.
- Prova, contra o servidor de verdade, de que a TV e a batida falam a mesma língua.

**Não-objetivos (fora do escopo):**
- Página, conexão da TV, textos, player no navegador e player falso: SPEC-0021.
- O que toca, freio e vídeo que sai do catálogo: SPEC-0020, no servidor.

## 3. Dependências
- **Implementações necessárias:** SPEC-0007 (pasta `wwwroot`, regras de arquitetura dos scripts e os pacotes `Jint` e `CsCheck` nos testes de tela) e SPEC-0020 (`POST /api/v1/tv/sync`). Por elas chegam o kit, o host e os dublês (SPEC-0032 e SPEC-0033).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou acesso à internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O servidor decide o que toca (SPEC-0020), e a TV obedece. Falta a parte que ninguém mais vê: o que o player fez, e o que fazer quando o servidor não responde.

**Decisão:** uma classe só, `TvCore`, com um método só. Entram eventos, saem comandos, e ela não chama ninguém. O `youtube.js` nasce aqui com duas funções puras; a SPEC-0021 põe nele o resto do player.

**Justificativa:** com a decisão pura, uma noite inteira de defeitos é simulada em segundos, sem navegador. Trocar de fonte de vídeo não mexe nela.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** decidir dentro do `youtube.js` (só daria para testar no navegador); decidir tudo no servidor (sem ele, a TV ficaria muda).

**ADRs:** ADR-0007 (só um arquivo conhece o fornecedor), ADR-0020 (JavaScript pequeno, em módulos), ADR-0021 (batida de 2 s) e ADR-0024 (regras do player).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** uma chamada por vez, e no máximo uma a cada 2 s, fora os avisos de fim, falha e problema — UT-01 e UT-11.
- **Segurança:** o que vem do player é conferido antes de valer — UT-02.
- **Privacidade e dados pessoais:** N/A — passa por aqui o número da comanda, e nada é guardado.
- **Disponibilidade e resiliência:** com o Juker no ar, a TV nunca passa de 175 s sem tocar nem trocar de música — UT-11. Sem ele, toca a reserva — UT-07.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** `js/tv/core.js` exporta a classe `TvCore`, com um método só: `step(event)` devolve a lista de comandos, em ordem.
Quem chama conta o que o player, a rede e o relógio fizeram; quem decide é ela.
`js/tv/youtube.js` exporta `statusOf(state)` e `errorOf(code)`, que traduzem o YouTube para os nomes do Juker.
O corpo do `sync` e o da resposta são os da SPEC-0020, com os mesmos campos.
Nada aqui toca na página, na rede ou no relógio. Tempo em segundos.

```text
eventos   {type:'tick',at} · {type:'player',at,videoId,status:'unstarted'|'playing'|'paused'|'ended',position} · {type:'error',at,videoId,failure:'unavailable'|'broken'}
          {type:'answer',at,body} · {type:'silence',at} · {type:'problem',at,problem:'soundBlocked'|'playerNotReady'|null}
comandos  {do:'load',videoId,startAt} · {do:'play'} · {do:'pause'} · {do:'stop'} · {do:'sync',body} · {do:'retryPlayer'} · {do:'reloadPage'} · {do:'show',view}
view      {screen:'song'|'empty'|'waiting', notice:'playerNotReady'|'soundBlocked'|'offline'|'paused'|'retry'|null, retryIn, venue, song:{title,artist,kind,comanda}|null,
           next:[{title,artist,comanda}], invite:'open'|'closed'|'askStaff'|null, code, address, qrUrl}
```

- **Ativa:** a última música que veio em `now`, enquanto está em `loading`, `playing` ou `paused`.
- **Sem resposta** (`silence`): erro de rede, mais de 5 s, status diferente de 200 e 401, ou 200 sem JSON; quem chama decide isso. **Juker fora:** duas chamadas seguidas sem resposta; a primeira resposta desfaz.
- **`played`:** soma dos avanços de até 2 s da posição. Salto maior não é avanço: muda a posição, mas não soma em `played` nem zera o vigia. A música **começou** quando `played` chega a 1.
- **Recarregar:** `load` do mesmo vídeo: no `startAt` da música, antes de ela começar; na posição atual, depois. Cada música pode 1 vez antes de começar e 2 depois, seja qual for a causa.
- **Vigia:** o tempo sem a posição avançar. Volta a zero a cada `load`. Com o Juker fora, com pausa do bar ou com problema, para de contar e depois continua de onde parou: uma rede que cai e volta sem parar não pode deixar a TV presa num vídeo morto. Vídeo que trava com o Juker fora espera ele voltar, porque quase sempre a causa é a mesma, a internet do bar.
- **Reserva:** as músicas de `reserve` da última resposta, em rodízio, desde o começo do vídeo. Tem posição e vigia próprios: a batida continua contando a última música da fila.

| Estado | O que chega | O que o `core.js` faz |
|---|---|---|
| nenhuma chamada em curso | 2 s desde o começo da última, ou fim, falha ou problema por avisar | `sync`; com chamada em curso, o aviso sai assim que ela acaba |
| qualquer | `answer` com `now` | a mesma música, fora da reserva: não carrega de novo e, se toca e veio `paused: true`, `pause`. Outra, ou na reserva: `load` em `startAt`, estado `loading`, `played` e recargas em zero |
| qualquer | `answer` com `now` nulo | `stop`, se havia vídeo; estado `idle` |
| qualquer | `answer` com `version` diferente da primeira | com a mesma música ativa, espera ela acabar; senão, `reloadPage`, e nada sai depois dele |
| música ativa ou da reserva, com o player pausado, última resposta com `paused: false`, sem problema | acaba uma chamada, com ou sem resposta | `play` |
| qualquer | `player` ou `error` de vídeo que não é o último carregado; `ended` sem nenhum outro estado do vídeo desde o `load` | nada: é aviso velho do player |
| ativa | `playing` ou `paused` | guarda estado e posição; avanço soma em `played` e zera o vigia; `playing` com pausa do bar, `pause` |
| ativa | `ended`; erro `unavailable` | estado `ended`; estado `failed`; os dois com `sync` na hora |
| ativa | erro `broken` | na primeira vez, recarrega, se ainda pode; senão, `failed` |
| ativa | vigia em 60 s antes de começar, ou em 20 s depois | recarrega; se não pode mais, `failed` com `stalled` |
| Juker fora, nada ativo, sem pausa nem problema | 10 s desde o fim, a falha ou o `idle` | `load` da próxima da reserva, em 0 |
| na reserva | `ended`; 60 s sem avançar; erro | a próxima da reserva: na hora; na hora; 10 s depois |
| qualquer | `problem` diferente do atual; `playing` do vídeo carregado, com problema | guarda o problema, ou tira; `sync` na hora |
| com problema | cada 60 s | `playerNotReady` com o Juker no ar, `reloadPage`; nos outros casos, `retryPlayer` |
| qualquer | a `view` mudou | `show`, por último na lista |

| Campo da `view` | Valor |
|---|---|
| `screen` | `song`, com música da fila ou da reserva, inclusive a que acabou, até a resposta dizer o que vem; `waiting`, antes da primeira resposta, com o freio esperando ou com problema e nada tocando; `empty`, nos outros casos |
| `notice` | um por vez, o primeiro que valer: `playerNotReady`; `soundBlocked`; `offline`, com o Juker fora; `paused`, com pausa do bar; `retry`, com o freio esperando |
| `retryIn` | só com `retry`: o da última resposta menos o tempo que passou, arredondado para cima e nunca menor que 1 |
| `song` | os dados de `now`; na reserva, `kind` e `comanda` nulos |
| `invite` | `null`, antes da primeira resposta; `closed`, com `accepting` falso; `askStaff`, com o Juker calado há 15 min; `open`, nos outros casos |
| `venue`, `next`, `code`, `address`, `qrUrl` | os da última resposta |

**`youtube.js`.** `statusOf(state)`: 1 é `playing`; 2, `paused`; 0, `ended`; −1, 3 e 5, `unstarted`. `errorOf(code)`: 2, 100, 101 e 150 são `unavailable`; 151, 152 e 153, `playerNotReady`, que vira evento `problem`; 5 e código desconhecido, `broken`. Importar o arquivo não toca na página nem na rede.

**Linhas do tempo,** com chamadas de 0,5 s. Vídeo recusado, três falhas, TV recarregada e música de ontem estão na SPEC-0020: aqui a TV só obedece.
- **Juker fora 5 min.** A tem 1:20. 0:10 o Juker cai. Até 0:20, duas chamadas sem resposta: aparece `offline`. 1:21 A acaba e o aviso do fim não chega. 1:31 começa a reserva. 5:10 o Juker volta: em até 10 s uma chamada leva o `ended` de A e a resposta traz B, que entra no lugar da música da casa.
- **Pausa e pular.** 0:20 o bar pausa; 0:20,5 `pause`. 0:31 continua; 0:32,5 `play`. 0:40 alguém pausa no controle remoto; no fim da chamada seguinte, `play`. 0:45 o bar pausa; 0:46,5 `pause`. 0:51 pula; 0:52,5 a resposta traz B com `paused: false`: `load`.
- **Som bloqueado.** 0:02 o navegador bloqueia: `sync` com `soundBlocked`; A continua sendo a atual. 1:02 `retryPlayer`. 1:35 alguém aperta Enter: o vídeo toca, `playing` tira o problema e a batida avisa na hora.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. `Juker.IntegrationTests.csproj` ganha `Jint`.

**Liberdade de implementação:** nomes internos, funções privadas do JavaScript, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Música normal | A de 12 s e B na fila | toca, avisa o fim na hora e carrega B na mesma resposta | UT-01, IT-01 |
| Aviso velho do player | evento de outro vídeo; fim repetido logo depois do `load`; posição da música anterior | ignorado; a música nova não é pulada nem dada como começada | UT-02 |
| Vídeo que não começa | parado 60 s; 120 s; propaganda até 55 s | recarrega; `failed` com `stalled`; espera | UT-03 |
| Vídeo que trava no meio | parado 20, 40 e 60 s | recarrega no mesmo ponto 2 vezes; `failed` com `stalled` | UT-04 |
| Vídeo recusado; erro 5 | erro 2, 100, 101 ou 150; erro 5 uma vez e duas | `failed` na hora, e a próxima entra sozinha; recarrega e, na 2ª, `failed` com `broken` | UT-05, IT-01 |
| Pausar, continuar e pular | linha do tempo "Pausa e pular"; dar play no controle remoto com o bar em pausa; pausar nele com o Juker fora | os comandos dela; `pause`; `play` no fim da chamada seguinte | UT-06, IT-02 |
| Nada mais para tocar | `now` nulo com A tocando e, depois, `paused` do último vídeo | `stop`; nenhum `play`: a música pulada não volta | UT-06 |
| Juker fora do ar | linha do tempo "Juker fora 5 min"; na reserva, uma de 2 min, uma que não começa e uma que dá erro | aviso, reserva e volta obedecendo; toca inteira; trocada em 60 s; trocada 10 s depois do erro | UT-07 |
| Som bloqueado | linha do tempo "Som bloqueado" | os comandos dela | UT-08 |
| Player que não abre | mais 60 s, com o Juker no ar e fora | `reloadPage`; `retryPlayer` | UT-08 |
| Versão nova do Juker | no meio da música; com nada tocando | recarrega quando ela acaba; recarrega na hora | UT-09 |
| O que a tela mostra | as linhas da tabela da `view` | os valores da linha; nada mudou, nenhum `show` | UT-10, IT-02 |
| Freio do servidor | três vídeos recusados em seguida | espera, com a contagem caindo, e depois toca a da casa | IT-02 |
| Página recarregada | um `TvCore` novo no meio de uma música | ela volta no ponto da última batida | IT-02 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | integracao | o player repete o fim do vídeo anterior já com o endereço do novo | ignorado; o fim de verdade do novo é avisado | regra do produto | UT-02 |
| AB-02 | integracao | o player dá, no endereço do novo, a posição em que o anterior parou | não conta como música começada; a posição de verdade, sim | regra do produto | UT-02, UT-11 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | com o Juker no ar, sem pausa do bar nem problema e com música que pode começar, a TV nunca passa de 175 s sem a posição avançar ou outra música ser carregada | regra de negócio: silêncio é a pior falha. A conta: 60 + 60 do vigia, 30 do freio, 4 chamadas de até 5 s (a em curso, a que avisa a falha, a que chega logo antes da hora e a que traz a música) e 5 de folga | noites geradas do UT-11 | UT-11 |
| INV-02 | a TV nunca avisa fim ou falha de música que não carregou, nem fim de vídeo que não deu outro sinal desde o `load` | regra de negócio: aviso falso joga fora o pedido de um cliente | as mesmas, com fim repetido e evento de outro vídeo | UT-11 |
| INV-03 | nunca há duas chamadas ao mesmo tempo, e a seguinte começa até 3 s depois de a anterior acabar | regra de negócio: resposta fora de ordem não existe | as mesmas, com chamadas de 0 a 4,9 s | UT-11 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — nenhum script da TV existe ainda.

### 7.2 Testes Unitários
- **UT-01** — Dado o `core.js` novo, quando chegam um `tick`, a resposta com A em `startAt` 0 e A toca 12 s e acaba, então saem `sync` com `playing` nulo, `load` de A, um `sync` a cada 2 s com posição e `played` certos, `sync` com `ended` no mesmo passo do fim e, com a resposta que traz B, `load` de B. Se o fim chega com chamada em curso, o `sync` sai quando ela acaba.
- **UT-02** — Dado B carregado depois de A, quando chegam o fim de A, `ended` de B antes de qualquer outro estado, erro de A e a mesma resposta com B, então não sai fim, falha nem `load`; `playing` de B na posição 120, em que A parou, uma vez logo depois do `load`, deixa `played` em 0, e 55 s de propaganda não recarregam nada; depois de B dar `playing`, o `ended` dele é avisado.
- **UT-03** — Dado A que não começa, com `startAt` 62, quando passam 60 s e mais 60 s, então saem um `load` em 62 e `failed` com `stalled`; propaganda até 55 s não faz nada; com chamadas de 4,5 s o prazo é o mesmo; com o Juker fora, com pausa do bar ou com problema, o vigia para de contar e depois segue de onde parou; com duas chamadas perdidas e uma boa, em repetição por 10 min, A acaba em `failed`.
- **UT-04** — Dado A parado na posição 41, quando passam 20, 40 e 60 s, então saem `load` em 41, `load` em 41 e `failed` com `stalled` e `played` 41; um avanço no meio zera o vigia e não devolve recargas.
- **UT-05** — Dado `statusOf` e `errorOf` com todos os valores da seção 6 e o código 999, quando chamados, então devolvem o que ela diz. Dado A tocando, `unavailable` dá `failed` no mesmo passo; `broken` dá `load` no mesmo ponto e, na segunda vez, `failed` com `broken`.
- **UT-06** — Dado a linha do tempo "Pausa e pular", quando os eventos dela passam, então os comandos saem nas horas dela; com o bar em pausa, `playing` do player faz sair `pause`; com o Juker fora, a pausa do controle remoto também é desfeita no fim da chamada, e a pausa do bar não. Com A tocando, `now` nulo faz sair `stop`, e o `paused` que vem depois não faz sair `play`.
- **UT-07** — Dado a linha do tempo "Juker fora 5 min", com três músicas da casa, uma de 2 min, uma que não começa e uma que dá erro, quando os eventos dela passam, então o aviso, a reserva e a volta saem nas horas dela, a primeira toca inteira, a segunda é trocada em 60 s, a terceira, 10 s depois do erro, e toda batida continua dizendo A, `ended`. Com pausa do bar, ou sem reserva, nada é carregado.
- **UT-08** — Dado a linha do tempo "Som bloqueado", quando os eventos dela passam, então os comandos saem nas horas dela e o vigia não falha A. Dado `playerNotReady`, 60 s depois sai `reloadPage`, sem nada depois, e, com o Juker fora, `retryPlayer`.
- **UT-09** — Dado A tocando e uma resposta com outra `version`, quando A acaba e a resposta traz B, então sai `reloadPage` e não `load`; com `now` nulo, sai na hora.
- **UT-10** — Dado uma situação para cada valor de `screen`, `notice` e `invite` da tabela da `view`, quando o passo termina, então ela tem esses valores; com dois avisos vale o primeiro da ordem; `retryIn` cai de 30 para 29 em 1 s; 14 min 59 s sem resposta mantém `open` e 15 min troca por `askStaff`; na reserva, `kind` e `comanda` são nulos; nada mudou, nenhum `show`.
- **UT-11** — Dado 100 noites geradas pelo CsCheck, de 10 minutos simulados, com uma fila de mentira que segue a SPEC-0020 (freio incluído), vídeos normais, recusados, com erro 5, que não começam, que travam, com fim repetido e com a posição da música anterior, chamadas de 0 a 4,9 s, pulos e pausas no controle, quando os eventos passam pelo `core.js`, então valem INV-01, INV-02 e INV-03.

### 7.3 Testes de Integração
- **IT-01** — Dado o servidor de verdade com A de 12 s (comanda 12), B recusado (comanda 7) e C (comanda 30) na fila, quando cada `sync` do `core.js` vira um `POST /api/v1/tv/sync` e cada resposta volta para ele como `answer`, então saem `load` de A, B e C, nessa ordem, sem mais nenhum; na fila, A acabou como `Played`, B como `Failed` e C está tocando; e a última `view` traz o título de C, a comanda 30 e o código, o endereço e o `qrUrl` da resposta.
- **IT-02** — Dado o mesmo servidor com três pedidos recusados e uma playlist da casa, quando os três falham, então a `view` fica em `waiting`, com `retry` e `retryIn` caindo de 30, e a da casa carrega 30 s depois da terceira falha. Quando um `TvCore` novo entra no lugar do primeiro com ela em 0:40, então o primeiro `load` é dela, no ponto da última batida. Quando `SetPausedAsync` pausa e depois continua, então saem `pause` e `play`.

### 7.4 Testes de Contrato
- N/A — o IT-01 e o IT-02 rodam contra a rota de verdade, e a SPEC-0021 depende da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — a jornada é provada na SPEC-0021.

### 7.6 Outros
- N/A — uma TV por bar não pede teste de carga.

**Dublês e dados de teste:** nos UT, `core.js` e `youtube.js` rodam no Jint, em `tests/Juker.Web.UnitTests/Tv`; player, relógio e fila de mentira são escritos no teste. Nos IT, em `tests/Juker.IntegrationTests/Web/Tv`, o módulo Playback é o de verdade e os quatro que ele usa são os dublês que a SPEC-0020 já usa, com `AddJukerFake<T>()`; a TV fala por HTTP com `UseSession(AccessPolicies.Tv, token)`, e cada passo de 0,5 s anda também o `JukerApiFactory.Time`.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; nenhuma página carrega estes arquivos até a SPEC-0021.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** N/A — arquivos novos.
- **Observabilidade:** N/A — o que a TV faz já vira log na SPEC-0020.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: a decisão**
- [x] Red: UT-01 a UT-11, IT-01 e IT-02 com a tag `SPEC-0045:<ID>`, falhando porque `core.js` e `youtube.js` não existem
- [x] Green: as duas funções do `youtube.js` e o `core.js`, na ordem dos UT; o UT-11 e os IT por último
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [x] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 112ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 11 aviso(s)) — 9ac2722 | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:42.61); suítes afetadas 5/14: web exit 0 (duration: 13s 526ms); it_produto exit 0 (duration: 4s 479ms); e2e exit 0 (duration: 29s 792ms); arquitetura exit 0 (duration: 3s 170ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 11 aviso(s)); lint exit 0 () — d2c67f4 | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 231ms) — d2c67f4 | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em d2c67f4 (ACH-01, 02, 03 e 06 fechados; ACH-04 vai para a SPEC-0021 e ACH-05 para a SPEC-0043) — d2c67f4 | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:42.76); test exit 0 (duration: 5m 03s 966ms); test_integration exit 0 (duration: 4m 52s 254ms); test_e2e exit 0 (duration: 29s 137ms); arch_test exit 0 (duration: 3s 254ms); security_scan exit 0 ([90m3:10AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 0e195b3 | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 149535b (árvore suja) | 2026-12-26 |

### Histórico de reprovações
- G4 FAIL 2026-12-26 — falta teste que separe a mesma música do mesmo vídeo: a troca do requestId pelo externalId passa nos 80 testes (ACH-01) — 498a671
- G4 PASS 2026-12-26 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T05:42:42Z | review | major | regra-sem-teste | core.js:218: nenhum teste separa o mesmo pedido do mesmo vídeo; sem a regra, duas comandas com a mesma música, ou playlist da casa de uma música só, deixam a TV muda | teste:tests/Juker.Web.UnitTests/Tv/NormalSongTests.cs | a troca de requestId por externalId derruba os dois testes novos e o INV-01 (bd4c9b4; confirmado pelo revisor) (manual) | 2027-06-24 |
| ACH-02 | 2026-12-26T05:42:43Z | review | minor | comando-depois-de-recarregar | core.js:137: se um prazo vence no mesmo passo da versão nova, sai comando depois do reloadPage | teste:tests/Juker.Web.UnitTests/Tv/NewVersionTests.cs | vermelho em bd4c9b4, verde em d2c67f4 (manual) | 2027-06-24 |
| ACH-03 | 2026-12-26T05:42:43Z | review | minor | resposta-inesperada-cala-a-tv | core.js:216: resposta 200 sem now lança exceção com a chamada em curso, e a TV nunca mais chama | teste:tests/Juker.Web.UnitTests/Tv/NormalSongTests.cs | vermelho em bd4c9b4 (exceção lendo requestId), verde em d2c67f4 (manual) | 2027-06-24 |
| ACH-04 | 2026-12-26T05:42:43Z | review | minor | spec-lacuna | problema que não sai: música com soundBlocked que falha em seguida e now nulo deixam a TV só em retryPlayer |  |  |  |
| ACH-05 | 2026-12-26T05:42:44Z | review | minor | spec-lacuna | fim repetido que chega depois da posição velha, no endereço do vídeo novo, encerra a música nova; não se sabe se o player real faz isso (conferir na SPEC-0043) |  |  |  |
| ACH-06 | 2026-12-26T05:42:44Z | review | minor | regra-sem-teste | core.js:256 e hearError: 10 s desde o idle e erro de música que já acabou passam sem teste | teste:tests/Juker.Web.UnitTests/Tv/OutageTests.cs | as duas trocas que passavam agora derrubam os testes novos (bd4c9b4; confirmado pelo revisor) (manual) | 2027-06-24 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
A TV já sabe decidir sozinha o que fazer a cada meio segundo: tocar, pausar, trocar o vídeo que travou ou foi recusado, tocar as músicas da casa quando o Juker cai e escolher o aviso da tela. Em 100 noites simuladas com defeitos, com o Juker no ar, ela nunca passou de 175 segundos sem tocar nem trocar de música. Ainda não há tela: ela chega com a SPEC-0021.

### Como foi feito
Testes em `086dbc8`, `f4f5bfc`, `6026ffa` e `bd4c9b4`; código em `51dbd6f`, `acbaa0a` e `d2c67f4`.

- `core.js` tem a classe `TvCore`, com um método só: entram eventos, saem comandos. Não toca em página, rede nem relógio.
- `youtube.js` traduz os estados e os erros do player para os nomes do Juker.
- Os mesmos auxiliares de teste servem aos testes de unidade e aos de integração, incluídos por link no `.csproj`.
- Decidido na construção, sem mudar o contrato: posição que não é número, ou fora de 0 a 86.400, é ignorada; depois de recarregar o vídeo, o estado volta a `loading`; `closed` vem antes de `askStaff`; o vigia da reserva só para com problema.
- A primeira revisão pediu um teste que faltava e dois ajustes; a segunda aprovou, com 12.000 noites próprias sem violação.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Saem `sync` com `playing` nulo, `load` de A, um `sync` a cada 2 s com posição e `played` certos, `sync` com `ended` no mesmo passo do fim e, com a resposta que traz… | PASS | `NormalSongTests.cs`; CI 51907369958 do PR 37 |
| UT-02 | Não sai fim, falha nem `load`; `playing` de B na posição 120, em que A parou, uma vez logo depois do `load`, deixa `played` em 0, e 55 s de propaganda não recarregam… | PASS | `NormalSongTests.cs`, `StaleWarningTests.cs`; CI 51907369958 do PR 37 |
| UT-03 | Saem um `load` em 62 e `failed` com `stalled`; propaganda até 55 s não faz nada; com chamadas de 4,5 s o prazo é o mesmo; com o Juker fora, com pausa do bar ou com… | PASS | `NewVersionTests.cs`, `StuckVideoTests.cs`; CI 51907369958 do PR 37 |
| UT-04 | Saem `load` em 41, `load` em 41 e `failed` com `stalled` e `played` 41; um avanço no meio zera o vigia e não devolve recargas | PASS | `StuckVideoTests.cs`; CI 51907369958 do PR 37 |
| UT-05 | Devolvem o que ela diz. Dado A tocando, `unavailable` dá `failed` no mesmo passo; `broken` dá `load` no mesmo ponto e, na segunda vez, `failed` com `broken` | PASS | `PlayerLanguageTests.cs`; CI 51907369958 do PR 37 |
| UT-06 | Os comandos saem nas horas dela; com o bar em pausa, `playing` do player faz sair `pause`; com o Juker fora, a pausa do controle remoto também é desfeita no fim da… | PASS | `PauseTests.cs`, `ProblemTests.cs`; CI 51907369958 do PR 37 |
| UT-07 | O aviso, a reserva e a volta saem nas horas dela, a primeira toca inteira, a segunda é trocada em 60 s, a terceira, 10 s depois do erro, e toda batida continua… | PASS | `NewVersionTests.cs`, `OutageTests.cs`, `ProblemTests.cs`; CI 51907369958 do PR 37 |
| UT-08 | Os comandos saem nas horas dela e o vigia não falha A. Dado `playerNotReady`, 60 s depois sai `reloadPage`, sem nada depois, e, com o Juker fora, `retryPlayer` | PASS | `NewVersionTests.cs`, `OutageTests.cs`, `ProblemTests.cs`; CI 51907369958 do PR 37 |
| UT-09 | Sai `reloadPage` e não `load`; com `now` nulo, sai na hora | PASS | `NewVersionTests.cs`, `NormalSongTests.cs`; CI 51907369958 do PR 37 |
| UT-10 | Ela tem esses valores; com dois avisos vale o primeiro da ordem; `retryIn` cai de 30 para 29 em 1 s; 14 min 59 s sem resposta mantém `open` e 15 min troca por… | PASS | `OutageTests.cs`, `ViewTests.cs`; CI 51907369958 do PR 37 |
| UT-11 | Valem INV-01, INV-02 e INV-03 | PASS | `NightTests.cs`; CI 51907369958 do PR 37 |
| IT-01 | Saem `load` de A, B e C, nessa ordem, sem mais nenhum; na fila, A acabou como `Played`, B como `Failed` e C está tocando; e a última `view` traz o título de C, a… | PASS | `TvPageTests.cs`; CI 51907369958 do PR 37 |
| IT-02 | A `view` fica em `waiting`, com `retry` e `retryIn` caindo de 30, e a da casa carrega 30 s depois da terceira falha. Quando um `TvCore` novo entra no lugar do… | PASS | `TvPageTests.cs`; CI 51907369958 do PR 37 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — com o Juker no ar, nunca mais de 175 s sem tocar nem trocar de música, e uma chamada por vez (UT-11, 100 noites geradas); com o Juker fora, a reserva entra em 10 s (UT-07)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Na SPEC-0021: `playerNotReady` chega como `problem`, e não como `error`; e Enter sem vídeo carregado tira o `soundBlocked` (ACH-04). Na SPEC-0043: ver se o player real repete o fim do vídeo anterior depois da posição dele (ACH-05).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 37, com merge commit.

### Pendências
Nenhuma spec nova. Na SPEC-0021: `playerNotReady` chega como `problem`, e não como `error`; e Enter sem vídeo carregado tira o `soundBlocked` (ACH-04). Na SPEC-0043: ver se o player real repete o fim do vídeo anterior depois da posição dele (ACH-05).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
