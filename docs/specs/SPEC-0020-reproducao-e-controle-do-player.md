---
id: SPEC-0020
title: Reprodução e TV conectada
tier: full
type: feature
user_facing: false
security: [acesso, integracao]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0009, SPEC-0034]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Playback/Juker.Modules.Playback/**", "tests/Juker.Fakes/**", "tests/Juker.IntegrationTests/Contracts/FakePlaybackTests.cs", "tests/Juker.Modules.Playback.UnitTests/**", "tests/Juker.IntegrationTests/Playback/**", "src/Juker.Host/Testing/**", "tests/Juker.TestKit.E2E/**", "tests/Juker.E2ETests/Harness/**", "docs/testing.md", "tests/Juker.TestKit/**", "tests/Juker.IntegrationTests/Harness/JukerApiFactoryTests.cs"]
adrs: [ADR-0007, ADR-0021, ADR-0022, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:12c287429d6ae71e04717028aab32edf2af39c10ae0c30f21133ce019ecc3c6c;emendas=1
---

# SPEC-0020 — Reprodução e TV conectada

## 1. Visão Geral
O Juker decide o que toca e a TV do bar obedece. Se a TV desligar, recarregar ou perder a conexão, ela volta na mesma música e no mesmo ponto, sem ninguém mexer. Vídeo que não abre dá lugar ao próximo em segundos, e só sai do catálogo quando fica provado que o defeito é dele. O gerente pausa e pula, e o painel sabe quando a TV está muda ou parada.

## 2. Motivação & Escopo
**Motivação:** a TV fica ligada a noite toda sem ninguém cuidando dela. Queda de rede, tomada, reinício do servidor e vídeo removido vão acontecer numa sexta-feira cheia. Se cada aviso da TV fosse único, um aviso perdido pararia a música. Aqui cada batida conta tudo de novo, e a seguinte conserta a que se perdeu.

**Objetivos (dentro do escopo):**
- Uma rota só entre a TV e o servidor: ela diz o que houve, ele responde o que tocar, sem efeito dobrado.
- Volta na mesma música e no mesmo ponto depois de queda, recarga ou reinício.
- Freio depois de três falhas seguidas, e prova antes de tirar um vídeo do catálogo.
- Pausar, pular, situação da TV, uma TV por bar, QR Code da entrada, e as rotas de teste que as telas vão usar.

**Não-objetivos (fora do escopo):**
- Página da TV e player: SPEC-0021. Vigia do vídeo e reserva sem conexão: SPEC-0045. Botões e avisos do painel: SPEC-0023. Previsão no celular: SPEC-0024.
- Ordem dos pedidos e escolha da música da casa: SPEC-0018. Catálogo: SPEC-0015. Aviso para fora do bar: SPEC-0008.

## 3. Dependências
- **Implementações necessárias:** SPEC-0009 (acesso `Tv`, `SessionToken`, `Juker:PublicUrl`) e SPEC-0034 (migrations na subida e rotas de teste). Por elas vêm a SPEC-0032 (contratos e dublês) e a SPEC-0033 (kit e host).
- **Contratos consumidos:** `IVenuesModule`, `ISessionsModule`, `ICatalogModule` e `IQueueModule`, publicados pela SPEC-0032. Quem os implementa pode ainda não estar pronto; aqui eles entram como dublês.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou acesso à internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O módulo Playback é uma casca: `PlaybackModule` não registra nada e `MapPlaybackEndpoints` não tem rota. Valem a consulta periódica (ADR-0021), a sessão por código aleatório (ADR-0022) e as regras do player (ADR-0024).

**Decisão:** a regra da batida é uma classe pura: recebe a batida, a música atual, o estado guardado e a hora; devolve o que encerrar, o que marcar no catálogo, se é para começar a próxima e o estado novo. O handler junta os dados, executa e grava.
- Quem sabe o que toca é a fila. Playback guarda só posição, falhas, pausa e conexão, numa linha por bar (tabela `players`), criada no primeiro uso.
- Batida, pular, pausar e conectar travam essa linha no Postgres e chamam os outros módulos um depois do outro. A fila é chamada antes de gravar o estado: se o processo cai no meio, a TV repete a batida e nada dobra.
- Serviço de outro módulo chega pelo construtor do handler ou com `[FromServices]`. Como parâmetro comum de rota, um serviço ainda sem registro impediria o host de subir.

**Justificativa:** a TV é a peça que mais falha. Com a decisão no servidor e o estado no banco, qualquer lado pode reiniciar sem o outro perceber.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** rotas separadas para fim, falha e batida (chegam fora de ordem no Wi-Fi ruim); a TV escolher a próxima (depois de uma queda, as duas pontas discordam); marcar o vídeo como quebrado na primeira recusa (uma TV aberta pelo número de IP tem quase todo vídeo recusado e apagaria o catálogo).

**ADRs:** ADR-0007 (a música é `Provider` e `ExternalId`; nada aqui conhece o YouTube), ADR-0021 (batida de 2 s), ADR-0022 (código da TV) e ADR-0024 (freio e prova do defeito).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** uma TV por bar e uma batida a cada 2 s. A resposta traz no máximo 3 próximas e 10 da reserva, seja qual for o tamanho da fila — IT-01.
- **Segurança:** o banco guarda só o hash do código da TV; o código e o passe do QR nunca vão para o log — IT-04. O bar vem da sessão, nunca do corpo — IT-06.
- **Privacidade e dados pessoais:** N/A — nenhum dado de cliente é guardado; a resposta leva o número da comanda, que já aparece na TV. Sem limpeza diária.
- **Disponibilidade e resiliência:** reiniciar o servidor não muda o que toca — IT-07. Repetir uma batida não tem efeito dobrado — UT-08 e IT-02.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** a TV fala com o Juker por uma rota só, `POST /api/v1/tv/sync`: conta o que está acontecendo e recebe o que tocar.
O QR Code da entrada sai de `GET /api/v1/tv/qr.svg`. As duas rotas exigem o acesso `Tv`; sem ele, 401 `UNAUTHENTICATED`.
Telas e outros módulos usam `IPlaybackModule`, com os tipos da SPEC-0032.
A TV chama a cada 2 s e, no fim ou na falha de uma música, na hora; a mesma resposta já traz a próxima.
Duas rotas `/_test` existem só no ambiente E2E.

```text
POST /api/v1/tv/sync
{ "playing": "7d0c…", "state": "playing", "position": 63.2, "played": 41.0, "failure": null, "problem": null }
200
{ "venue": "Bar do Rock",
  "now": { "requestId": "7d0c…", "provider": "youtube", "externalId": "dQw4w9WgXcQ", "title": "Evidências", "artist": "Chitãozinho & Xororó",
           "kind": "clip", "comanda": 12, "startAt": 0 },
  "next": [ { "title": "Tempo Perdido", "artist": "Legião Urbana", "comanda": 7 } ],
  "paused": false, "accepting": true, "retryIn": null,
  "code": "4821", "address": "juker.exemplo/b/rock", "qrUrl": "/api/v1/tv/qr.svg?v=9f2c01ab",
  "reserve": [ { "provider": "youtube", "externalId": "M7lc1UVf-VE", "title": "Anna Júlia", "artist": "Los Hermanos" } ],
  "version": "3b1f0c77a2d94e10" }
```

**O que a TV manda,** sempre os seis campos:
- `playing`: o pedido que ela carregou, ou `null`. `state`: `idle`, `loading`, `playing`, `paused`, `ended` ou `failed`.
- `position`: ponto do vídeo. `played`: quanto já tocou desde que ela carregou esse pedido. Os dois em segundos, de 0 a 86.400.
- `failure`, só com `failed`: `unavailable` (o fornecedor recusou o vídeo), `broken` (o player errou) ou `stalled` (parou de avançar). `problem`: `soundBlocked`, `playerNotReady` ou `null`.
- Campo a mais é ignorado. JSON quebrado, texto fora da lista ou número fora da faixa: 400 `BAD_REQUEST`, "Dados inválidos.", e nada muda.

**O que volta**
- `now`: a música atual ou `null`. `kind`: `clip`, `karaoke`, `lyric`, `live` ou `other`. `comanda` nula é a playlist da casa. `startAt`: a posição guardada desse pedido, ou 0 se ela é menor que 5 s.
- `next`: até 3 da ordem justa. `reserve`: as 10 primeiras da playlist da casa. `accepting`: se o bar recebe pedidos. `code`: o de `GetPinAsync`.
- `retryIn`: segundos que faltam para a próxima tentativa, arredondados para cima, só com nada tocando e o freio esperando; senão `null`.
- `address`: `Juker:PublicUrl` sem o `https://`, mais `/b/{slug}`; sem a chave, como no ambiente E2E, o host e a porta da requisição.
- `version`: igual em toda resposta do mesmo programa e diferente quando um arquivo dele muda. São 16 letras do SHA-256 dos arquivos `Juker.*` da pasta do programa (nome e conteúdo, em ordem de nome), calculadas uma vez. A lista de arquivos das telas está entre eles.

**Cada batida**, uma por vez em cada bar, faz nesta ordem:
1. Guarda a hora e o `problem`.
2. Se a música atual começou numa noite anterior e a batida de antes desta foi há mais de 10 min (ou nunca houve), encerra como `Skipped`.
3. Se `playing` é a música atual, trata o que a TV contou, pela tabela abaixo. Se não é, ignora o `state`: é TV que recarregou ou aviso repetido.
4. Se nada toca, `problem` é nulo e a hora da próxima tentativa já chegou, chama `StartAsync`, com `houseFirst` verdadeiro quando o freio está ligado.
5. Responde com a situação depois de tudo isso.

| A TV mandou | Situação no servidor | O que ele faz | `now` da resposta |
|---|---|---|---|
| `playing` nulo ou de outro pedido, ou a atual com `idle` ou `loading` | há música atual | nada | a atual, com `startAt` |
| qualquer coisa | nada toca, sem `problem` nem espera, mesmo em pausa | começa a próxima | a que começou, ou `null` se não há o que tocar |
| qualquer coisa | nada toca, com `problem` | nada começa | `null` |
| qualquer coisa | nada toca, freio esperando | nada começa | `null`, com `retryIn` |
| a atual, `paused`, ou `playing` com `played` menor que 5 | qualquer | guarda a posição | a atual |
| a atual, `playing` | `played` de 5 ou mais | guarda a posição, zera as falhas, solta o freio, chama `MarkUnplayableAsync` para cada vídeo suspeito, menos o que está tocando, e esquece os suspeitos | a atual |
| a atual, `ended` | começou há menos de 5 s | ignora e anota no log; a TV repete o aviso | a atual |
| a atual, `ended` | começou há 5 s ou mais | encerra como `Played` e segue para o passo 4 | a próxima |
| a atual, `failed` | `played` de 30 ou mais | encerra como `Played` e segue para o passo 4 | a próxima |
| a atual, `failed` | `played` menor que 30, 1ª ou 2ª falha seguida | encerra como `Failed`, soma 1 falha e segue para o passo 4; com `unavailable`, o vídeo vira suspeito | a próxima |
| a atual, `failed` | `played` menor que 30, 3ª falha seguida ou mais | encerra como `Failed`, soma 1 falha, esquece os suspeitos e marca a próxima tentativa para dali a 30 s | `null`, com `retryIn` 30 |

**Freio:** está ligado com 3 falhas seguidas ou mais. Só uma música que toca 5 s zera a conta; pular não zera. Falhas, suspeitos e hora da próxima tentativa ficam no banco.

**Linhas do tempo**
- **Vídeo recusado.** 20:00:00 começa A. 20:00:01 o YouTube recusa A e a TV manda `failed`, `unavailable`: 1 falha, A suspeito, e a mesma resposta traz B. 20:00:08 a batida diz que B tocou 5 s: falhas 0 e A sai do catálogo.
- **Três falhas e freio.** 20:00:01 A falha, 20:00:03 B falha, 20:00:05 C falha: `now` nulo, `retryIn` 30, nenhum vídeo sai do catálogo, D e E continuam esperando. 20:00:07 `retryIn` 28. 20:00:35 começa H, da casa. 20:00:42 H tocou 5 s e o freio solta; no fim de H começa D. Se H falha às 20:00:36, a próxima tentativa é às 20:01:06.
- **TV recarregada no meio.** 20:01:04 a TV manda A na posição 62,4. 20:01:05 a página recarrega. 20:01:06 a batida vem com `playing` nulo e a resposta traz A com `startAt` 62,4. Se a última posição era 4,9, `startAt` é 0.
- **Música de ontem.** Sábado, 01:50: a TV é desligada com A tocando. Sábado, 18:00: a primeira batida encerra A como `Skipped` e começa a primeira da nova noite. Com a TV ligada na virada das 06:00, A toca até o fim.

**Situação (`GetStatusAsync`).** `Connected`: há TV com código válido. `Online`: a última batida foi há 15 s ou menos. `Position`: a posição guardada da música atual, ou zero. `Problem` é nulo com a TV fora do ar; senão, o primeiro que valer:

| `Problem` | Quando |
|---|---|
| `SoundBlocked` ou `PlayerNotReady` | a última batida informou |
| `VideosFailing` | o freio está ligado |
| `NotAdvancing` | há música, sem pausa, e 30 s ou mais sem a posição mudar. A conta recomeça quando a música começa, a pausa ou o `problem` acaba, ou a TV volta depois de ficar fora do ar |

**Controles**
- `SetPausedAsync`: vale com ou sem TV conectada. Pausar de novo mantém a primeira hora. A pausa de uma noite não vale na seguinte (`VenueRules.NightOf`), sem tarefa agendada. Ela não segura a fila: se nada toca, a próxima começa e a TV a deixa pausada.
- `SkipAsync`: se o pedido é a música atual, encerra como `Skipped`, tira da pausa e, com a TV `Online`, faz o passo 4 na hora. Se não é a atual, nada muda, nem a pausa.
- `ConnectTvAsync`: código novo de `SessionToken.Create()`, válido por 365 dias. A TV anterior recebe 401 na batida seguinte. Música, posição, pausa e freio continuam; o `problem` da outra TV é esquecido.
- `FindTvAsync`: `null` para código desconhecido, trocado ou vencido.

**QR Code.** `GET /api/v1/tv/qr.svg` devolve `image/svg+xml` com `Cache-Control: no-store`: o endereço `{PublicUrl}/b/{slug}#k={passe}`, preto no branco, correção média (`Ecc.Medium`) e margem de 4 módulos, feito pelo `Net.Codecrete.QrCodeGenerator`. O `v` do `qrUrl` são as 8 primeiras letras do SHA-256 do passe: muda quando o código troca e não revela o passe. A rota ignora o valor de `v`.

**Rotas de teste** (só E2E). Bar que não existe: 404 nas duas.
- `POST /_test/tv` `{ "slug": "rock" }` → 200 `{ "token": "…" }`, de `ConnectTvAsync`.
- `POST /_test/requests` `{ "slug": "rock", "comanda": 12, "title": "Evidências" }` → 200 `{ "requestId": "…" }`: pedido da comanda 12, de um aparelho novo, da música do catálogo cujo título inteiro é igual a esse. Título que não existe: 404 `MEDIA_NOT_FOUND`. Mais de uma música com ele: 409 `AMBIGUOUS_TITLE`. Pedido recusado: o status e o código que a fila devolveu.

**Cliente de teste** em `tests/Juker.TestKit.E2E`. `TvAnswer` tem os campos da resposta, com os mesmos nomes. `TestTv` manda o cookie da TV (`juker-tv`, em HTTP); status diferente de 200 vira `HttpRequestException` com o status. O servidor ignora fim antes de 5 s: quem usa `TestTv` chama `AdvanceClockAsync` de 5 s antes de mandar `ended`.

```csharp
public sealed record TvBeat(Guid? Playing = null, string State = "idle", double Position = 0, double Played = 0, string? Failure = null, string? Problem = null);
public sealed class TestTv { public Task<TvAnswer> SyncAsync(TvBeat beat, CancellationToken cancellationToken); }
// em TestControlClient
public Task<TestTv> ConnectTvAsync(string slug, CancellationToken cancellationToken);
public Task<Guid> AddRequestAsync(string slug, int comanda, string title, CancellationToken cancellationToken);
```

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. As rotas de teste entram em `MapTestEndpoints`, de `src/Juker.Host/Testing/E2ETestingSupport.cs`. O `Juker.Modules.Playback.UnitTests.csproj` ganha `CsCheck` e perde `JukerAllowZeroTests`. O `docs/testing.md` ganha as duas rotas e o `TestTv`.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Forma do JSON | uma música tocando; nada tocando | os campos, tipos e nulos da seção 6 | CT-01 |
| TV sem nada para tocar | fila vazia, sem playlist da casa | `now` nulo e `retryIn` nulo | IT-01 |
| Pedido chega com a TV parada | a comanda 12 pede entre duas batidas | a batida seguinte começa e devolve a música | IT-01 |
| Limites da resposta | 5 pedidos esperando, 12 músicas da casa | `next` com 3, `reserve` com 10 | IT-01 |
| Música termina | `ended` da atual | `Played`, e a mesma resposta traz a próxima | UT-01, IT-02 |
| Fim cedo demais | `ended` com 4,9 s e com 5 s de música | ignorado e anotado; `Played` | UT-01 |
| Aviso repetido ou de outro pedido | o mesmo `ended` duas vezes; pedido que não é o atual; 10 `failed` iguais juntos | volta a atual e nada muda; idem; uma falha só, uma música nova só | UT-01, IT-02 |
| Falha perto dos 30 s | `failed` com `played` 29,9 e 30 | `Failed`; `Played` | UT-01 |
| Vídeo recusado | linha do tempo "Vídeo recusado" | sai do catálogo quando o seguinte toca 5 s | UT-03, IT-02 |
| Três falhas seguidas ou mais | linha do tempo "Três falhas e freio"; a 4ª falha | espera de 30 s, `houseFirst`, ninguém sai do catálogo; mais 30 s | UT-02, UT-03 |
| TV recarregada no meio | posição guardada 62,4; 4,9; de outro pedido | `startAt` 62,4; 0; 0 | UT-04, IT-07 |
| Servidor reiniciado | outro processo no mesmo banco | mesma música, mesmo ponto, mesma espera do freio | IT-07 |
| Música de ontem | outra noite, com a TV calada há 10 min e 1 s; há 10 min; falando a cada 2 s | `Skipped`; continua; continua | UT-05, IT-07 |
| Problema de som ou de player | `problem` informado, com e sem música atual | a atual fica; nada começa; a situação mostra o problema | UT-01, UT-06 |
| Situação da TV | as situações do UT-06 | `Online` e o primeiro `Problem` que vale | UT-06 |
| Pausar e continuar | às 22:00 e de novo às 22:05; continuar; pausado às 05:59, com batida às 06:00 | `paused` verdadeiro e `PausedAt` 22:00; falso; falso | IT-03 |
| Pular | a atual; outro pedido; a atual com a TV calada há 16 s | começa a próxima e sai da pausa; nada muda; encerra e espera a TV | IT-03 |
| Conectar outra TV | `ConnectTvAsync` com uma já conectada; 365 dias depois | a nova segue na mesma música e a antiga recebe 401; a nova também recebe 401 | IT-04 |
| QR Code | com e sem `Juker:PublicUrl`; depois de o código trocar | desenho do endereço certo; `v` novo | IT-05 |
| Corpo inválido | JSON quebrado; `state` `dancing`; `position` -1; `played` 86.401 | 400 `BAD_REQUEST`, nada muda | IT-06 |
| Programa novo | um arquivo `Juker.*` muda; nenhum muda | `version` diferente; igual | UT-07 |
| Rotas de teste | bar e título certos; título fora do catálogo; duas músicas com o mesmo título; bar que não existe | TV conectada e pedido na fila; 404 `MEDIA_NOT_FOUND`; 409 `AMBIGUOUS_TITLE`; 404 | IT-08 |
| Cliente de teste | servidor que anota os pedidos e devolve as respostas da seção 6; resposta 401 | caminhos, corpos e cookie certos, com todos os valores lidos; `HttpRequestException` com 401 | IT-09 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | chamar `sync` e `qr.svg` sem cookie, com o do cliente e com o da equipe | 401 `UNAUTHENTICATED`; com o da TV, 200 | `v5.0.0-8.2.1` | IT-06 |
| AB-02 | acesso | a TV do bar `samba` manda `ended` com o pedido que toca no bar `rock` | a música de `rock` continua; a de `samba` acaba quando ela manda o próprio pedido | `v5.0.0-8.2.2` | IT-06 |
| AB-03 | acesso | mandar `"venue": "rock"` e `"paused": true` a mais no corpo, pela TV de `samba` | campos ignorados: volta a situação de `samba`, sem pausa | `v5.0.0-15.3.3` | IT-06 |
| AB-04 | acesso | usar o cookie da TV antiga depois que outra conectou | 401; a nova recebe 200 | `v5.0.0-7.4.1` | IT-04 |
| AB-05 | acesso | achar o código da TV ou o passe do QR no banco ou no log | só o hash no banco e nenhum dos dois no log; o código devolvido por `ConnectTvAsync` abre a batida | regra do produto | IT-04 |
| AB-06 | acesso | chamar `/_test/tv` e `/_test/requests` em `Staging` ou `Production` | 404 nas duas; em E2E, 200 | regra do produto | IT-08 |
| AB-07 | integracao | o YouTube recusa todos os vídeos por defeito de rede, conta ou endereço | na 3ª falha o freio liga e nenhum vídeo sai do catálogo; com um só recusado entre dois que tocam, só ele sai | regra do produto | UT-03, UT-08 |
| AB-08 | integracao | o player informa posição negativa ou enorme | 400 e a posição guardada não muda; 86.400 é aceito e guardado | `v5.0.0-2.2.1` | IT-06 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | um vídeo só sai do catálogo se foi recusado e, antes da 3ª falha seguida, um vídeo diferente tocou 5 s | regra de negócio: defeito de rede não apaga o catálogo (ADR-0024) | sequências de até 200 batidas, com os três motivos de falha, `played` de 0 a 40 e o mesmo vídeo pedido mais de uma vez | UT-08 |
| INV-02 | mandar a mesma batida duas vezes seguidas, no mesmo instante, dá a mesma resposta e o mesmo estado que mandar uma | regra de negócio: a TV repete o que não teve resposta | as mesmas sequências, com `ended` e `failed` repetidos | UT-08 |
| INV-03 | com batidas a cada 2 s, sem `problem` e com música que pode começar, `now` nunca fica nulo por mais de 32 s (30 do freio e 2 até a batida seguinte) | regra de negócio: a TV não fica muda | as mesmas sequências, com falhas em série | UT-08 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — módulo novo; nenhuma rota ou tabela dele existe ainda.

### 7.2 Testes Unitários
- **UT-01** — Dado cada linha da tabela da batida, com `ended` a 4,9 s e a 5 s do começo e `failed` com `played` 29,9 e 30, quando a regra roda, então encerra com o motivo da linha, começa ou não a próxima e devolve o `now` e o `retryIn` da linha.
- **UT-02** — Dado A, B e C falhando às 20:00:01, 20:00:03 e 20:00:05, quando as batidas seguem a cada 2 s, então `retryIn` é 30 e depois 28, nada começa até 20:00:35, a próxima é pedida com `houseFirst` e, se ela falha às 20:00:36, a espera vai até 20:01:06; quando uma música toca 5 s, então a seguinte é pedida sem `houseFirst`.
- **UT-03** — Dado as sequências "A recusado, B toca 5 s", "A recusado, B com `broken`, C toca 5 s", "A recusado, B toca 4,9 s e falha com `stalled`, C toca 5 s", "A, B e C recusados, D toca 5 s" e "A recusado, outro pedido do mesmo vídeo toca 5 s", quando a regra roda, então saem do catálogo, nessa ordem: A; só A; só A; ninguém; ninguém.
- **UT-04** — Dado a posição guardada de 62,4 do pedido atual, de 4,9 do atual e de 62,4 de outro pedido, quando a TV bate com `playing` nulo, então `startAt` é 62,4, 0 e 0.
- **UT-05** — Dado uma música que começou às 01:40 de sábado, quando a TV bate às 18:00 depois de 16 h calada, às 06:05 depois de 10 min e 1 s calada, às 06:05 depois de 10 min exatos e às 06:00:01 sem ter parado de falar, então ela é encerrada como `Skipped` nos dois primeiros casos e continua nos outros dois; às 05:00, depois de 3 h calada, também continua, porque a noite é a mesma.
- **UT-06** — Dado uma música tocando, quando a situação é lida, então: última batida há 15 s dá `Online`; há 16 s, fora do ar e sem `Problem`; `soundBlocked` com o freio ligado dá `SoundBlocked`; freio ligado e posição parada há 40 s, `VideosFailing`; posição parada há 30 s, `NotAdvancing`; há 29 s, nenhum; parada há 40 s em pausa, com a pausa acabada há 10 s ou com a TV de volta há 2 s, nenhum.
- **UT-07** — Dado duas pastas com os mesmos arquivos `Juker.*`, quando a versão é calculada, então é a mesma, com 16 letras; quando um byte de um deles muda, ou um arquivo troca de nome, então é outra; quando muda um arquivo que não é `Juker.*`, então é a mesma.
- **UT-08** — Dado sequências de batidas geradas pelo CsCheck contra uma fila simples em memória, quando a regra roda, então valem INV-01, INV-02 e INV-03.

### 7.3 Testes de Integração
- **IT-01** — Dado o bar `rock` sem playlist da casa e com a fila vazia, quando a TV bate, então `now` e `retryIn` são nulos. Quando a comanda 12 pede "Evidências" e a TV bate de novo, então `now` é "Evidências", com `comanda` 12 e `startAt` 0. Com mais 5 pedidos e uma playlist da casa de 12, `next` traz os 3 primeiros e `reserve`, as 10 primeiras; `code` é o de `GetPinAsync` e `version` é igual nas três respostas.
- **IT-02** — Dado A tocando há 3 min e B, C e D esperando, quando a TV avisa `ended` de A duas vezes, então as duas respostas trazem B e A acabou uma vez, como `Played`. Quando 10 avisos iguais, `failed` com `unavailable`, de B chegam ao mesmo tempo, então B acaba uma vez, C começa uma vez e `Problem` é nulo. Quando C diz `played` 5, então B aparece no catálogo com `Playable` falso.
- **IT-03** — Dado A tocando, quando o bar pausa às 22:00 e às 22:05, então a batida traz `paused` verdadeiro e `PausedAt` é 22:00. Quando o bar continua, então `paused` é falso. Com o bar em pausa de novo, `SkipAsync` com outro pedido não muda nada; com o de A, A acaba como `Skipped`, a pausa some e B já toca antes da batida seguinte. Com a TV calada há 16 s, pular B encerra a música e nada começa até a próxima batida. Pausado às 05:59, a batida das 06:00 traz `paused` falso.
- **IT-04** — Dado uma TV conectada e tocando A, quando `ConnectTvAsync` roda de novo, então a antiga recebe 401 `UNAUTHENTICATED` e a nova recebe 200 com A; 365 dias depois, a nova também recebe 401. A tabela `players` não tem nenhum dos dois códigos, e um `ILoggerProvider` do teste não guardou os códigos nem o passe do QR.
- **IT-05** — Dado `Juker:PublicUrl` igual a `https://juker.exemplo`, quando `qr.svg` é pedido, então a resposta é `image/svg+xml`, com `no-store`, igual ao desenho que a biblioteca faz para `https://juker.exemplo/b/rock#k={passe}`, e `address` é `juker.exemplo/b/rock`. Depois de `ResetAsync`, o `v` e o desenho mudam. Sem a chave, os dois usam o host e a porta da requisição.
- **IT-06** — Dado uma TV em `rock` e outra em `samba`, cada uma com música, quando as duas rotas são chamadas sem cookie, com o do cliente e com o da equipe, então respondem 401. Quando a TV de `samba` manda `ended` com o pedido de `rock` e os campos `venue` e `paused` a mais, então recebe a música de `samba`, sem pausa, e a de `rock` continua. Quando manda cada corpo inválido do mapa, então recebe 400 `BAD_REQUEST` e a posição guardada é a mesma; com 86.400, ela é guardada.
- **IT-07** — Dado A na posição 62,4 em `rock` e três falhas seguidas em `samba`, com 20 s de espera pela frente, quando um segundo host sobe no mesmo banco, então a batida com `playing` nulo traz A com `startAt` 62,4 em `rock` e `retryIn` 20 em `samba`. Quando a TV de `rock` fica calada de 01:50 até 18:00, então a primeira batida encerra A como `Skipped` e traz a próxima.
- **IT-08** — Dado o host no ambiente E2E, com "Evidências", "Evidências (Ao Vivo)" e duas músicas "Sozinho" no catálogo, quando `/_test/tv` e `/_test/requests` são chamadas para `rock`, com "Evidências", então o código devolvido abre a batida e ela traz "Evidências", da comanda 12; "Sozinho" dá 409 `AMBIGUOUS_TITLE`, título fora do catálogo dá 404 `MEDIA_NOT_FOUND` e bar que não existe, 404. Em `Staging` e `Production`, as duas rotas respondem 404.
- **IT-09** — Dado um servidor HTTP local que anota os pedidos e devolve as respostas da seção 6, quando `ConnectTvAsync` e `AddRequestAsync` são chamados e `SyncAsync` manda duas batidas, a segunda só com os valores padrão, então os caminhos e corpos são os da seção 6, as duas batidas levam os seis campos e o cookie `juker-tv` com o código recebido, e `TvAnswer` traz todos os valores do exemplo na primeira e, na segunda, `now` nulo e `retryIn` 30; com 401, `SyncAsync` lança `HttpRequestException` com esse status. Fica em `tests/Juker.E2ETests/Harness`, com a categoria `Integration`, sem subir o AppHost, como o IT-05 da SPEC-0031.

### 7.4 Testes de Contrato
- **CT-01** — Dado uma música tocando, com próximas e reserva, e depois nada tocando com o freio esperando, quando a TV manda o corpo do exemplo da seção 6, então as duas respostas têm todos os campos do exemplo, com os mesmos nomes e tipos, e nulos só em `now`, `comanda` e `retryIn`; campo novo não reprova. O JavaScript da TV lê esses nomes, e nenhum compilador confere. Fica com os de integração.

### 7.5 Testes E2E
- N/A — sem tela nesta spec; a jornada é provada na SPEC-0021.

### 7.6 Outros
- N/A — uma TV por bar não pede teste de carga.

**Dublês e dados de teste:** `FakeVenues`, `FakeSessions`, `FakeCatalog` e `FakeQueue`, de `tests/Juker.Fakes`, postos por `AddJukerFake<T>()` só no lugar dos quatro contratos. `AddJukerFakes()` não serve aqui: trocaria também o `IPlaybackModule`, que é o que se prova; o `FakeStaffAccounts` entra só no IT-06. A playlist da casa vem de `FakeCatalog.SetHousePlaylist`, e o `FakeQueue` obedece a `houseFirst`. A TV fala por HTTP, com `UseSession(AccessPolicies.Tv, token)`. No IT-07, o segundo host é `WithWebHostBuilder` com a mesma `ConnectionStrings:juker` e os mesmos objetos dublês do primeiro. No IT-08, `HostEnvironmentFactory` com o ambiente pedido, um banco de `CreateDatabaseAsync` e os mesmos dublês.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** uma tabela nova, `players`, por migration aditiva: `dotnet ef migrations add InitialPlayback --project src/Modules/Playback/Juker.Modules.Playback --output-dir Infrastructure/Persistence/Migrations`.
- **Compatibilidade:** N/A — ninguém usa o módulo ainda.
- **Observabilidade:** uma linha de log, com bar e pedido, para: música começou, música acabou (com o motivo), fim ignorado, freio ligou, freio soltou e vídeo saiu do catálogo.
- **Rollback:** reverter o merge (a migration aditiva pode ficar).
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regra da batida**
- [x] Red: UT-01 a UT-08 com a tag `SPEC-0020:<ID>`, falhando porque as regras não existem
- [x] Green: classe pura da batida, situação da TV e versão do programa
- [x] Refactor e validação (G2/G3)

**Fase 2: conexão, batida e controles**
- [x] Red: CT-01 e IT-01 a IT-07, falhando porque `IPlaybackModule` não tem registro e as rotas não existem
- [x] Green: `DbContext`, migration, os cinco métodos de `IPlaybackModule`, `POST /api/v1/tv/sync` e `qr.svg`, com uma operação por vez em cada bar
- [x] Refactor e validação (G2/G3)

**Fase 3: kit de teste**
- [x] Red: IT-08 e IT-09, falhando porque as rotas `/_test/tv` e `/_test/requests` e o `TestTv` não existem
- [x] Green: as duas rotas, `TestTv`, os métodos novos do `TestControlClient` e `docs/testing.md`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: unit_playback exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 56s 938ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 2s 646ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — b4fe35c | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:41.17); suítes afetadas 6/14: unit_playback exit 0 (duration: 2s 810ms); it_produto exit 0 (duration: 16s 087ms); harness exit 0 (duration: 2m 15s 241ms); e2e exit 0 (duration: 50s 737ms); arquitetura exit 0 (duration: 2s 886ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — e83da6f | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 2s 737ms) — e83da6f | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 69e5f6b e, na mudança do TestKit, em 3b43ded (0 blocker, 0 major; minors anotados) — e83da6f | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:39.50); test exit 0 (duration: 1m 57s 179ms); test_integration exit 0 (duration: 1m 52s 952ms); test_e2e exit 0 (duration: 28s 085ms); arch_test exit 0 (duration: 3s 042ms); security_scan exit 0 ([90m9:49PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 43e50df | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 9967b20 (árvore suja) | 2026-12-25 |

### Histórico de reprovações
- G4 FAIL 2026-12-25 — CHANGES_REQUESTED em 207ffb2: 1 major (a trava da vez sem teste que a prove) e 3 minor — 642ba8a
- G4 PASS 2026-12-25 — depois de 1 reprovação(ões)
- G5 FAIL 2026-12-25 — build exit 0 (Time Elapsed 00:00:43.08); test exit 0 (duration: 3m 45s 146ms); test_integration exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); test_e2e exit 0 (duration: 33s 228ms); arch_test exit 0 (duration: 2s 845ms); security_scan exit 0 ([90m8:23PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — a2345ba
- G5 FAIL 2026-12-25 — build exit 0 (Time Elapsed 00:00:38.05); test exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); test_integration exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); test_e2e exit 0 (duration: 33s 963ms); arch_test exit 0 (duration: 2s 779ms); security_scan exit 0 ([90m8:45PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 92b349b
- G5 PASS 2026-12-25 — depois de 2 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T22:50:03Z | review | major | regra-sem-teste | nenhum teste reprova sem o FOR UPDATE da vez do bar (PlaybackDbContext): sem ele, a terceira falha repetida fura o freio. O código está certo; falta o teste | teste:tests/Juker.IntegrationTests/Playback/TurnTests.cs | sem o FOR UPDATE, Terceira_falha_repetida_enquanto_a_primeira_grava_nao_fura_o_freio reprova em rodadas seguidas (Test-writer e Reviewer); passa em 69e5f6b (manual) | 2027-06-23 |
| ACH-02 | 2026-12-25T22:50:03Z | review | minor | cancelamento-no-meio | PlayerTurn usa o token da requisição depois que a fila já gravou: a TV que desiste no meio perde a falha contada, e um pular cancelado deixa a pausa ligada | teste:tests/Juker.IntegrationTests/Playback/TurnTests.cs | 3 testes de desistência no meio falham em a433058 e passam em 69e5f6b (manual) | 2027-06-23 |
| ACH-03 | 2026-12-25T22:50:03Z | review | minor | duble-diverge-do-modulo | FakePlayback.SkipAsync: com VideosFailing não prefere a música da casa, e NotAdvancing continua depois de pular | teste:tests/Juker.IntegrationTests/Contracts/FakePlaybackTests.cs | os dois casos de pular falhavam antes da correção do dublê e passam em c012de7 (manual) | 2027-06-23 |
| ACH-04 | 2026-12-25T22:50:03Z | review | minor | conexoes-esgotadas | quem espera a vez segura uma conexão e quem tem a vez precisa de outra: com pool de 10, 12 batidas juntas dão 500. No pool padrão (100) seriam precisas umas 100; não reduzir o pool na SPEC-0006 | spec:SPEC-0058 | a SPEC-0058 baixou o limite de 100 para 20 sabendo deste achado: cada TV no ar usa no máximo duas conexões ao mesmo tempo, e seriam precisas umas 20 batidas ou cliques em Pular no mesmo instante para faltar; no ensaio com 150 celulares, painel e TV não houve erro com 20 nem com 3; rever com 10 bares ou mais no mesmo servidor (manual) | — |
| ACH-05 | 2026-12-26T00:36:15Z | review | minor | doc-desatualizada | docs/testing.md:192 não diz que o banco some no DisposeAsync da factory, nem que quem recebe ConnectionStrings:juker não cria nem apaga banco. Entra na SPEC-0016, que mexe no mesmo guia |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
A TV já conversa com o servidor: a cada 2 segundos conta o que está tocando e recebe o que tocar, com as próximas, o código da noite e o endereço do bar. O servidor começa a próxima música sozinho, pula vídeo que falha, espera 30 segundos depois de três falhas seguidas e só tira um vídeo do catálogo quando outro prova que o defeito era dele. O gerente pode pausar, pular e ver se a TV está ligada. A TV também recebe o QR Code da entrada.

### Como foi feito
Testes em `26bab54`, `2c8cf9f` (esqueleto), `53ff765`, `30f6a37`, `b6b0a61`, `207ffb2`, `c012de7`, `a433058` e `3b43ded` (apoio dos testes); código em `553d4d6`, `1eecd77`, `0e0421f`, `56bace4` e `69e5f6b`.

- A regra da batida é uma função pura; o handler junta os dados, executa e grava.
- O que toca vem da fila; Playback guarda só posição, falhas, pausa e conexão, numa linha por bar.
- O banco guarda só o hash do código da TV.
- O `touches` ganhou os dublês e o teste do dublê da TV, para o dublê seguir a regra de pular da spec (SPEC-0032, ACH-06). O contrato não mudou.
- O exemplo da seção 6 mostra `startAt` 0 com a posição em 63,2; valeu a regra escrita, que devolve a posição guardada.
- Depois de ter a vez do bar, a operação vai até o fim mesmo que a TV ou o painel desista no meio (ACH-02).
- O G5 reprovou duas vezes nesta máquina por tempo esgotado no Docker, com o SSD gravando a 25 MB/s; a CI passou no mesmo código. A causa era o TestKit, que criava 406 bancos e não apagava nenhum. Agora cada banco some com o host que o criou: a suíte de integração grava 84% menos. Por isso o `touches` ganhou o TestKit.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Encerra com o motivo da linha, começa ou não a próxima e devolve o `now` e o `retryIn` da linha | PASS | `BeatTableTests.cs`; CI 51873292057 do PR 34 |
| UT-02 | `retryIn` é 30 e depois 28, nada começa até 20:00:35, a próxima é pedida com `houseFirst` e, se ela falha às 20:00:36, a espera vai até 20:01:06; quando uma música… | PASS | `BrakeTests.cs`; CI 51873292057 do PR 34 |
| UT-03 | Saem do catálogo, nessa ordem: A; só A; só A; ninguém; ninguém | PASS | `SuspectTests.cs`; CI 51873292057 do PR 34 |
| UT-04 | `startAt` é 62,4, 0 e 0 | PASS | `StartAtTests.cs`; CI 51873292057 do PR 34 |
| UT-05 | Ela é encerrada como `Skipped` nos dois primeiros casos e continua nos outros dois; às 05:00, depois de 3 h calada, também continua, porque a noite é a mesma | PASS | `OldSongTests.cs`; CI 51873292057 do PR 34 |
| UT-06 | Dado uma música tocando, quando a situação é lida, então: última batida há 15 s dá `Online`; há 16 s, fora do ar e sem `Problem`; `soundBlocked` com o freio ligado dá… | PASS | `StatusTests.cs`; CI 51873292057 do PR 34 |
| UT-07 | É a mesma, com 16 letras; quando um byte de um deles muda, ou um arquivo troca de nome, então é outra; quando muda um arquivo que não é `Juker.*`, então é a mesma | PASS | `ProgramVersionTests.cs`; CI 51873292057 do PR 34 |
| UT-08 | Valem INV-01, INV-02 e INV-03 | PASS | `BeatPropertyTests.cs`; CI 51873292057 do PR 34 |
| IT-01 | `now` e `retryIn` são nulos. Quando a comanda 12 pede "Evidências" e a TV bate de novo, então `now` é "Evidências", com `comanda` 12 e `startAt` 0. Com mais 5 pedidos… | PASS | `SyncTests.cs`; CI 51873292057 do PR 34 |
| IT-02 | As duas respostas trazem B e A acabou uma vez, como `Played`. Quando 10 avisos iguais, `failed` com `unavailable`, de B chegam ao mesmo tempo, então B acaba uma vez,… | PASS | `SyncTests.cs`, `TurnTests.cs`; CI 51873292057 do PR 34 |
| IT-03 | A batida traz `paused` verdadeiro e `PausedAt` é 22:00. Quando o bar continua, então `paused` é falso. Com o bar em pausa de novo, `SkipAsync` com outro pedido não… | PASS | `ControlTests.cs`, `TurnTests.cs`; CI 51873292057 do PR 34 |
| IT-04 | A antiga recebe 401 `UNAUTHENTICATED` e a nova recebe 200 com A; 365 dias depois, a nova também recebe 401. A tabela `players` não tem nenhum dos dois códigos, e um… | PASS | `TvConnectionTests.cs`; CI 51873292057 do PR 34 |
| IT-05 | A resposta é `image/svg+xml`, com `no-store`, igual ao desenho que a biblioteca faz para `https://juker.exemplo/b/rock#k={passe}`, e `address` é… | PASS | `QrCodeTests.cs`; CI 51873292057 do PR 34 |
| IT-06 | Respondem 401. Quando a TV de `samba` manda `ended` com o pedido de `rock` e os campos `venue` e `paused` a mais, então recebe a música de `samba`, sem pausa, e a de… | PASS | `TvAccessTests.cs`; CI 51873292057 do PR 34 |
| IT-07 | A batida com `playing` nulo traz A com `startAt` 62,4 em `rock` e `retryIn` 20 em `samba`. Quando a TV de `rock` fica calada de 01:50 até 18:00, então a primeira… | PASS | `RestartTests.cs`; CI 51873292057 do PR 34 |
| IT-08 | O código devolvido abre a batida e ela traz "Evidências", da comanda 12; "Sozinho" dá 409 `AMBIGUOUS_TITLE`, título fora do catálogo dá 404 `MEDIA_NOT_FOUND` e bar… | PASS | `TestRoutesTests.cs`; CI 51873292057 do PR 34 |
| IT-09 | Os caminhos e corpos são os da seção 6, as duas batidas levam os seis campos e o cookie `juker-tv` com o código recebido, e `TvAnswer` traz todos os valores do… | PASS | `TestTvTests.cs`; CI 51873292057 do PR 34 |
| CT-01 | As duas respostas têm todos os campos do exemplo, com os mesmos nomes e tipos, e nulos só em `now`, `comanda` e `retryIn`; campo novo não reprova. O JavaScript da TV… | PASS | `SyncContractTests.cs`; CI 51873292057 do PR 34 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — reiniciar o servidor não muda o que toca (IT-07); a mesma batida repetida não tem efeito dobrado (UT-08 e IT-02)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. O teste numa TV de verdade é a SPEC-0043, que depende do bar.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 34, com merge commit.

### Pendências
Nenhuma spec nova. O teste numa TV de verdade é a SPEC-0043, que depende do bar.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Uma rota só, POST /api/v1/tv/sync, troca estado, batida, fim e falha; saem as rotas do gerente e a pública, os eventos e o alerta. Entram freio, vídeo suspeito, reserva da casa, QR Code, uma TV por bar e as rotas de teste. | As telas deixam de usar canal de tempo real (ADR-0021), e a TV precisa voltar sozinha de queda, vídeo recusado e falta de som. | SPEC-0021, SPEC-0023, SPEC-0024, SPEC-0045 | thomas, 2026-12-24 |
