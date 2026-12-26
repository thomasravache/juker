---
id: SPEC-0018
title: Fila justa e bloqueio de comanda
tier: full
type: feature
user_facing: false
security: [acesso, dados-usuario]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0032, SPEC-0034]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Queue/Juker.Modules.Queue/**", "tests/Juker.Modules.Queue.UnitTests/**", "tests/Juker.IntegrationTests/Queue/**"]
adrs: [ADR-0004, ADR-0006, ADR-0023]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:6b5af5ecc59878c4e87d4e220217b8bdfaac0cca010bd9674fab2ba9132eed15;emendas=1
---

# SPEC-0018 — Fila justa e bloqueio de comanda

## 1. Visão Geral
Cada comanda toca uma música por rodada, e quem ainda não ouviu nada passa na frente. Quem chega às 23h não espera a noite inteira nem toca três seguidas. Cada comanda deixa até 3 músicas esperando, a mesma música só volta depois de uma hora e, sem pedidos, toca a playlist da casa. O bar pode tirar músicas, parar de receber pedidos e bloquear uma comanda até o fim da noite.

## 2. Motivação & Escopo
**Motivação:** é o coração do produto: "Uma música de cada comanda por rodada. Ninguém paga para passar na frente." A regra aprovada em setembro contava quantas músicas cada comanda já tinha tocado. Com ela, a comanda que chega às 23h toca três seguidas enquanto as outras esperam. A regra nova olha há quanto tempo cada comanda está sem começar uma música, e esse defeito some.

**Objetivos (dentro do escopo):**
- `IQueueModule` e `IComandaBlocks` de verdade, no módulo Queue, com as tabelas dele.
- A ordem justa como regra pura, separada do banco e provada com milhares de noites geradas.
- Limites do pedido, saída de pedidos, começo e fim das músicas, playlist da casa e bloqueio de comanda.
- Pedidos e bloqueios apagados depois de 30 dias.

**Não-objetivos (fora do escopo):**
- Telas, rotas e comandos: SPEC-0021 (TV), SPEC-0023 (painel) e SPEC-0024 (cliente).
- Decidir a hora de começar, pular ou desistir de uma música: SPEC-0020.
- Impedir que o aparelho de uma comanda bloqueada saia e entre com outro número: SPEC-0024.
- Votos: SPEC-0019.

## 3. Dependências
- **Implementações necessárias:** SPEC-0032 (contratos e dublês) e SPEC-0034 (migrations na subida, tarefa diária e, por ela, o kit corrigido da SPEC-0033).
- **Contratos consumidos:** `IVenuesModule.GetRulesAsync`, `ICatalogModule.FindAsync` e `ICatalogModule.GetHousePlaylistAsync`, publicados pela SPEC-0032. Quem os implementa é a SPEC-0011 e a SPEC-0015; aqui eles entram como dublês.
- **Pré-requisitos externos:** N/A — sem serviço, chave ou conta.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O módulo Queue só tem o registro vazio, em `QueueModule.cs`. Segue o ADR-0004 (um schema e um `DbContext` por módulo), o ADR-0006 (um módulo só fala com o `.Contracts` do outro) e o ADR-0023 (chamada direta; o que é "tudo ou nada" fica dentro de um módulo só).

**Decisão:** a ordem é uma função pura no domínio do módulo: recebe os começos da noite e os pedidos que esperam e devolve a lista. Nenhuma posição é gravada. O bloqueio de comanda mora na Queue, junto dos pedidos que ele tira, para caber numa gravação só. Os dados da música são copiados para o pedido. Toda operação que recebe um bar chama `TenantScope.Use` antes do banco; só a limpeza diária lê todos os bares, ignorando o filtro `"Tenant"` (SPEC-0033).

**Justificativa:** um bar tem poucas centenas de pedidos por noite. Refazer a conta a cada leitura é barato e não deixa posição velha para consertar.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** gravar a posição (cada pedido novo mudaria várias linhas); contar as músicas já tocadas (é o defeito descrito acima); bloqueio no módulo Sessions (o bloqueio e a saída dos pedidos seriam duas gravações, e uma queda no meio deixaria a comanda bloqueada com música na fila).

**ADRs:** ADR-0004, ADR-0006 e ADR-0023.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** a leitura devolve até 200 pedidos esperando por bar, com a ordem refeita em memória. Sem meta de tempo: o piloto tem um bar.
- **Segurança:** bar, comanda e aparelho vêm da sessão (`GuestIdentity`) e toda consulta fica presa ao bar — IT-06 e IT-14.
- **Privacidade e dados pessoais:** guarda o número da comanda e o código do aparelho, por até 30 dias — IT-13.
- **Disponibilidade e resiliência:** tudo fica no banco, então o Juker reiniciado continua com a mesma fila. Repetir um começo, um fim, uma pausa ou um bloqueio não dobra o efeito — IT-07, IT-09 e IT-10.
- **Acessibilidade (UI):** N/A — sem tela nesta spec.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** o módulo Queue passa a responder por `IQueueModule` e `IComandaBlocks` (tipos da SPEC-0032), registrados por `AddQueueModule`. Não há rota, tela nem comando.
A próxima música é sempre da comanda que está há mais tempo sem começar uma. A ordem é calculada na leitura e nada dela é gravado.
Pedido recusado volta com um código e um texto fixos. Com mais de um motivo, vale o primeiro da tabela "Pedir".
Operações que chegam juntas no mesmo bar dão o mesmo resultado que dariam uma depois da outra.
Pedidos esperando, bloqueios e pausa dos pedidos valem só na noite em que nasceram: depois da virada, somem sozinhos.

**Ordem justa**
1. A próxima é da comanda que está há mais tempo sem começar uma música nesta noite. Quem ainda não começou nenhuma vem primeiro. No empate, vale a comanda cujo primeiro pedido esperando é mais antigo.
2. Dentro da comanda, vale a ordem dos pedidos.
3. A lista é essa regra aplicada de novo para cada posição, supondo que a música anterior já começou.
4. Conta como começo a música de comanda que toca agora, a tocada (`Played`) e a pulada (`Skipped`). Não contam a que falhou (`Failed`), a que saiu da fila sem tocar e a da playlist da casa. (Falha com 30 s ou mais já chega aqui como `Played`: quem converte é a SPEC-0020.)
5. Dois pedidos, ou dois começos, no mesmo instante valem na ordem em que foram gravados. O `RequestId` não serve de desempate.

| Exemplo | Já começaram nesta noite | Esperando (comanda e hora do pedido) | Ordem certa |
|---|---|---|---|
| 1. Ninguém tocou ainda | nenhuma | 12 às 20:00, 20:01 e 20:02; 7 às 20:05 | 12 (20:00), 7 (20:05), 12 (20:01), 12 (20:02) |
| 2. Quem chega às 23h | 3 às 22:40, 8 às 22:45, 12 às 22:50 | 3 às 22:41 e 22:42; 8 às 22:46; 12 às 22:51; 40 às 23:00, 23:01 e 23:02 | 40 (23:00), 3 (22:41), 8 (22:46), 12 (22:51), 40 (23:01), 3 (22:42), 40 (23:02) |
| 3. Dois pedidos contra um | 5 às 20:58 | 5 às 21:00 e 21:01; 6 às 21:02 | 6 (21:02), 5 (21:00), 5 (21:01) |
| 4. Falha não conta, pulo conta | 2 às 20:50 (tocada), 5 às 21:00 (pulada), 9 às 21:10 (falhou) | 2 às 21:05; 5 às 21:06; 9 às 21:07 e 21:08 | 9 (21:07), 2 (21:05), 5 (21:06), 9 (21:08) |
| 5. A posição pode piorar | 7 às 21:00 | 7 às 21:01 e, depois, 40 às 21:10 | antes do pedido da 40: 7 (21:01); depois: 40 (21:10), 7 (21:01) |

**Pedir (`AddAsync`)** — confere nesta ordem e para no primeiro motivo; recusa não grava nada:

| # | Quando | Resultado | Texto |
|---|---|---|---|
| 1 | o bar parou de receber pedidos | `REQUESTS_PAUSED` (Forbidden) | "O bar pausou os pedidos por enquanto." |
| 2 | a comanda está bloqueada | `COMANDA_BLOCKED` (Forbidden) | "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar." |
| 3 | o catálogo não acha a música | `MEDIA_NOT_FOUND` (NotFound) | "Não achamos essa música." |
| 4 | `Playable` é falso | `MEDIA_UNAVAILABLE` (BusinessRule) | "Essa música não está disponível agora." |
| 5 | dura mais que `MaxVideoDuration` (10:00 passa, 10:01 não) | `MEDIA_TOO_LONG` (BusinessRule) | "Essa música passa do limite de duração do bar." |
| 6 | a própria comanda já espera por ela, pedida de qualquer aparelho | sucesso, com o pedido que já existe | — |
| 7 | é a que toca agora, mesmo sendo da casa | `ALREADY_IN_QUEUE` (Conflict) | "Essa música está tocando agora." |
| 8 | outra comanda espera por ela | `ALREADY_IN_QUEUE` (Conflict) | "Outra comanda já pediu essa música. Ela está na fila." |
| 9 | uma comanda a ouviu (`Played` ou `Skipped`) e o fim foi há menos de `RepeatWindow` | `RECENTLY_PLAYED` (BusinessRule) | "Essa música já passou pela TV há pouco. Tente de novo mais tarde." |
| 10 | a comanda já tem `MaxPendingPerComanda` pedidos esperando ou mais, somando os aparelhos; a que toca não conta | `COMANDA_LIMIT_REACHED` (BusinessRule) | "Sua comanda já tem {n} músicas esperando. Quando uma tocar, dá para pedir outra. Não foi você? Fale com a equipe do bar." |

- `{n}` é quantas esperam; com uma só, o texto diz "1 música esperando". "A mesma música" é o mesmo `MediaId`.
- Na linha 9, com a janela de 60 min, 59:59 depois do fim recusa e 60:00 aceita. A música que falhou, a que saiu da fila sem tocar e a que só a casa tocou podem ser pedidas na hora.
- Título, artista, tipo, duração e miniatura são copiados para o pedido. Mudar ou vetar a música no catálogo não muda quem já está na fila.

**Ler (`GetAsync`)** — `Now` é a que toca, mesmo que venha de uma noite anterior, com `Position` 0 e `WaitAhead` zero. `Next` traz até 200 pedidos desta noite na ordem justa, com `Position` a partir de 1 e `WaitAhead` igual à soma das durações dos pedidos na frente, sem contar a que toca. `AddAsync` devolve o pedido com a posição e a espera dele nessa mesma conta.

**Parar de receber (`SetAcceptingRequestsAsync`)** — vale até a virada da noite ou até o bar voltar a receber. Quem já espera continua na fila e toca na vez. Repetir não é erro.

**Tirar da fila**
- `RemoveOwnAsync`: o pedido precisa ser desta comanda e deste aparelho. Se não existe, ou é de outra comanda, de outro aparelho ou de outro bar: `REQUEST_NOT_FOUND` (NotFound) "Esse pedido não existe." Se já toca, já acabou ou é de outra noite: `NOT_WAITING` (Conflict) "Essa música não está mais esperando."
- `RemoveAsync` (gerente): os mesmos dois códigos; só o bar precisa ser o mesmo. `ClearAsync` tira todos os que esperam; a que toca, os bloqueios e a pausa dos pedidos não mudam.
- Pedido que o bar tira (`RemoveAsync`, `ClearAsync` ou `BlockAsync`) acaba como `Removed`. O que o próprio cliente tira não aparece em `ListFinishedAsync`. Nos dois casos a vaga da comanda abre na hora e o pedido continua guardado: nada se apaga antes da limpeza diária.

**Tocar**
- `StartAsync`: se uma música toca, devolve essa e nada muda. Senão começa o primeiro da ordem justa; sem pedidos, uma da playlist da casa; sem as duas, devolve `null`. Com `houseFirst`, tenta primeiro a da casa e depois os pedidos.
- A da casa é a música de `GetHousePlaylistAsync` que está há mais tempo sem começar neste bar. Conta qualquer começo: da casa ou de comanda, tocado, pulado ou que falhou. A que nunca começou vem primeiro; no empate, vale a ordem da playlist. Ela tem `Comanda` e `DeviceId` nulos e `RequestedAt` igual a `StartedAt`.
- `FinishAsync`: encerra a que toca e devolve verdadeiro; se `requestId` não é ela, nada muda e devolve falso. Aceita `Played`, `Skipped` e `Failed`; `Removed` é erro de programação (`ArgumentOutOfRangeException`).
- `ListFinishedAsync`: os pedidos da comanda, de todos os aparelhos dela, que acabaram nesta noite, do fim mais novo para o mais antigo, até `limit`.

**Bloquear (`IComandaBlocks`)**
- `BlockAsync`: número fora da faixa do bar volta `COMANDA_OUT_OF_RANGE` (Validation) "Comanda inválida." Senão, tudo ou nada: grava o bloqueio desta noite, tira os pedidos dela que esperam e, se a que toca é dela, encerra como `Skipped`. Repetir não é erro. A próxima música só começa no `StartAsync` seguinte.
- `UnblockAsync` devolve o direito de pedir, não os pedidos. Desbloquear quem não está bloqueada não é erro.

**Noite:** é `VenueRules.NightOf` do instante do relógio, nunca a `Night` que veio na identidade. Cada pedido, bloqueio e pausa dos pedidos grava a noite em que nasceu; mudar a hora da virada não muda essa noite. Depois da virada: a fila aparece vazia, nenhuma comanda está bloqueada, o bar recebe pedidos, `ListFinishedAsync` volta vazia e nenhuma comanda começou música. A que toca continua até `FinishAsync`. A janela de repetição (linha 9 da tabela "Pedir") atravessa a virada. Nenhuma tarefa agendada faz isso.

**Uma escrita por bar de cada vez:** o resultado de operações simultâneas no mesmo bar é o de alguma sequência delas, uma após a outra, já na primeira escrita da vida do bar. Quem chega junto espera a vez: nenhuma chamada falha por disputa.
- 40 pedidos ao mesmo tempo da mesma comanda, de 40 músicas → 3 aceitos e 37 `COMANDA_LIMIT_REACHED`. 10 comandas pedindo a mesma música → 1 aceito e 9 `ALREADY_IN_QUEUE`.
- Dois `StartAsync` ao mesmo tempo → a mesma música nos dois, com um começo só. Dois `FinishAsync` da mesma música → um verdadeiro e um falso.
- Pedidos e `BlockAsync` da mesma comanda ao mesmo tempo → no fim, nenhum pedido dela espera.

**Limpeza diária** (`IDailyJob`): apaga, em todos os bares, os pedidos (também os da casa) e os bloqueios criados há mais de 30 dias. Rodar de novo não tem efeito.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. `QueueModule.cs` ganha os registros; `MapQueueEndpoints` continua vazio.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas. Também é livre a técnica que garante uma escrita por bar de cada vez.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Ordem justa | os cinco exemplos da seção 6 | a ordem da última coluna | UT-01, IT-02 |
| Pedido aceito | 12 pede três e 7 pede uma | posições 1 a 4 e a espera de cada uma | IT-01 |
| Bar sem nada | bar novo, sem pedido nenhum | `Now` nulo, `Next` vazia e pedidos aceitos | IT-01 |
| Pedidos pausados | o bar parou de receber | `REQUESTS_PAUSED`; quem já esperava continua e toca | IT-03, IT-10 |
| Comanda bloqueada pede | qualquer aparelho dela | `COMANDA_BLOCKED` | IT-03, IT-09 |
| Música que não existe | código fora do catálogo | `MEDIA_NOT_FOUND` | IT-03 |
| Música que não toca | `Playable` falso | `MEDIA_UNAVAILABLE` | IT-03 |
| Música longa | 10:01; 10:00 | `MEDIA_TOO_LONG`; aceita | IT-03 |
| Música que outra comanda já pediu | esperando; tocando; tocando pela casa | `ALREADY_IN_QUEUE`, com o texto de cada caso | IT-03 |
| Limite da comanda | quarto pedido com 3 esperando | `COMANDA_LIMIT_REACHED`, com o número certo no texto | IT-03, IT-12 |
| Dois motivos juntos | bar pausado e comanda bloqueada | vale o primeiro da tabela | IT-03 |
| Repetir o próprio pedido | mesma comanda, outro aparelho | o mesmo pedido, sem gastar vaga | IT-04 |
| Tocou há pouco | 59:59 e 60:00 depois do fim | `RECENTLY_PLAYED`; aceita | IT-05 |
| Cliente tira o próprio pedido | esperando; tocando ou já tirado; de outro aparelho | sai; `NOT_WAITING`; `REQUEST_NOT_FOUND` | IT-06 |
| Gerente tira um pedido | esperando; tocando; código inexistente | sai como `Removed`; `NOT_WAITING`; `REQUEST_NOT_FOUND` | IT-06 |
| Começar com música tocando | dois `StartAsync` seguidos | a mesma música, com a mesma hora de começo | IT-07 |
| Terminar a que não toca | `requestId` diferente, ou repetido | falso, e nada muda | IT-07 |
| Terminar como `Removed` | `FinishAsync` com `Removed` | `ArgumentOutOfRangeException` | IT-07 |
| O que já acabou | tocada, pulada, falhou e tirada pelo bar | as quatro, a mais nova primeiro | IT-07 |
| Playlist da casa | sem pedidos, com uma música que falha | passa para a próxima e só volta à que falhou depois das outras | IT-08 |
| Casa primeiro | `houseFirst` com e sem playlist | a da casa; o primeiro pedido | IT-08 |
| Nada para tocar | sem pedidos e sem playlist | `null` | IT-08 |
| Bloquear | comanda com uma tocando e duas esperando | pula a que toca, tira as duas, recusa pedido novo | IT-09 |
| Bloquear fora da faixa | comanda 301 num bar 1–300 | `COMANDA_OUT_OF_RANGE` | IT-09 |
| Desbloquear | comanda bloqueada; comanda que não estava | pode pedir, sem os pedidos de volta; sem erro | IT-09 |
| Fila muito longa | 201 esperando | `Next` traz 200 | IT-10 |
| Tirar tudo | `ClearAsync` com uma tocando | todos saem como `Removed`; a que toca continua | IT-10 |
| Virada da noite | 05:59 e 06:00 | tudo vale; só a que toca continua | IT-11 |
| Virada mudada no meio da noite | às 02:00, a virada passa de 06:00 para 01:00 | o que nasceu antes some: fila vazia, sem bloqueio nem pausa dos pedidos | IT-11 |
| Chegaram juntos | as disputas da seção 6 | nenhuma chamada falha, com os resultados de lá | IT-12 |
| Limpeza de 30 dias | registros de 31 e de 29 dias | somem; ficam | IT-13 |
| Catálogo muda | título e `Playable` trocados depois do pedido | a fila mostra os dados do pedido | IT-14 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | a comanda 7, ou outro aparelho da 12, manda remover um pedido da 12 pelo código dele | `REQUEST_NOT_FOUND` e o pedido fica; o aparelho que pediu consegue remover | v5.0.0-8.2.2 | IT-06 |
| AB-02 | acesso | o gerente de um bar usa o código de um pedido de outro bar | `REQUEST_NOT_FOUND` e o pedido fica; o gerente do bar certo consegue | v5.0.0-8.2.2 | IT-14 |
| AB-03 | acesso | a comanda bloqueada pede música por outro aparelho | `COMANDA_BLOCKED`; a comanda 7 pede normalmente | v5.0.0-8.2.1 | IT-09 |
| AB-04 | acesso | a comanda manda 40 pedidos ao mesmo tempo para passar do limite | 3 aceitos e 37 recusados | v5.0.0-2.2.1 | IT-12 |
| AB-05 | dados-usuario | a comanda 7 pede a lista do que a comanda 12 já ouviu | recebe só a própria lista; a 12 recebe a dela | v5.0.0-8.2.2 | IT-07 |
| AB-06 | dados-usuario | alguém com acesso ao banco procura o que uma comanda pediu há mais de 30 dias | já foi apagado; o de 29 dias ainda existe | regra do produto | IT-13 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | a mesma comanda nunca começa duas músicas seguidas (sem contar a que falhou) enquanto outra comanda espera | regra do produto: uma música de cada comanda por rodada | noites de até 60 passos com 1 a 8 comandas: pedidos (até 3 esperando por comanda), saídas, começos, pulos e falhas | UT-02 |
| INV-02 | a ordem mostrada é a ordem em que as músicas começam, se ninguém pedir, nada sair da fila e nenhuma falhar | regra do produto: a posição mostrada é de verdade | as mesmas noites, tocando a fila até o fim a partir de cada passo | UT-03 |
| INV-03 | enquanto uma comanda espera sem parar, cada outra comanda começa no máximo uma música (sem contar a que falhou) antes da próxima dela | regra do produto: ninguém fica para trás | as mesmas noites | UT-04 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — código novo: o módulo Queue não tem comportamento hoje.

### 7.2 Testes Unitários
- **UT-01** — Dado os começos e os pedidos de cada um dos cinco exemplos da seção 6, quando a ordem justa é calculada, então a lista de comandas e horas é a da última coluna; no exemplo 5, nas duas situações.
- **UT-02** — Dado 10.000 noites geradas pelo CsCheck, quando cada começo segue a ordem justa, então a comanda que começa só é a mesma do começo anterior se nenhuma outra esperava. Começo que falhou sai do histórico.
- **UT-03** — Dado as mesmas noites, quando a fila de cada passo é tocada até o fim sem pedido novo, saída nem falha, então os começos seguem a lista calculada no início.
- **UT-04** — Dado as mesmas noites, quando se conta, para cada comanda que espera, quantas músicas cada outra começou desde a última dela (ou desde que ela passou a esperar, o que for mais recente), então a conta nunca passa de 1. Começo que falhou não conta, nem o das outras nem o dela.

### 7.3 Testes de Integração
- **IT-01** — Dado um bar novo, quando `GetAsync` é lido, então `Now` é nulo, `Next` está vazia e o bar aceita pedidos. Quando a 12 pede A (3:00), B (4:00) e C (5:00) às 20:00, 20:01 e 20:02 e a 7 pede D (2:30) às 20:05, então o pedido de D volta com posição 2 e espera 3:00, e `Next` é A, D, B, C, com esperas 0:00, 3:00, 5:30 e 9:30. Quando `StartAsync` começa A, então `Now` é A com posição 0, e as esperas de D, B e C são 0:00, 2:30 e 6:30.
- **IT-02** — Dado os exemplos 2 e 4 montados com pedidos, começos e fins de verdade, quando `StartAsync` e `FinishAsync(Played)` se alternam até a fila acabar, então os começos seguem a ordem da tabela, igual à lista de `GetAsync` antes do primeiro.
- **IT-03** — Dado cada situação das linhas 1 a 5, 7, 8 e 10 da tabela "Pedir" (na linha 7, tocando por outra comanda e pela casa; na linha 10, a quarta música pedida pelo segundo aparelho e, num bar com limite 1, o texto no singular), quando a comanda 12 pede, então volta o código, o tipo e o texto da linha e a fila não muda. Uma música de 10:00 é aceita. Com bar pausado e comanda bloqueada, volta `REQUESTS_PAUSED`; com 3 esperando e a música já pedida pela 7, `ALREADY_IN_QUEUE`.
- **IT-04** — Dado a comanda 12 com A, B e C, pedidas nessa ordem no mesmo instante pelo primeiro aparelho, quando o segundo aparelho dela pede B, então volta o mesmo `RequestId`, com o aparelho original, e a fila continua A, B e C. Quando A começa, então a 12 consegue pedir D.
- **IT-05** — Dado uma música da comanda 12 que terminou às 21:00, como tocada e como pulada, quando a comanda 7 a pede às 21:59:59 e às 22:00:00, então recebe `RECENTLY_PLAYED` e depois o pedido aceito. Se a música falhou, saiu da fila sem tocar ou só a casa tocou, o pedido é aceito na hora. Com a janela em 0, também depois de tocada. Terminada às 05:30 e pedida às 06:15, é recusada.
- **IT-06** — Dado um pedido esperando da comanda 12, quando a comanda 7, outro aparelho da 12 e um código inexistente tentam `RemoveOwnAsync`, então recebem `REQUEST_NOT_FOUND`; quando o aparelho que pediu tenta, então o pedido sai, a vaga abre e ele não aparece em `ListFinishedAsync`; tirar de novo dá `NOT_WAITING`, porque ele continua guardado. Com a música tocando, ou com um pedido de ontem, também volta `NOT_WAITING`. `RemoveAsync` tira o pedido como `Removed`, e responde `NOT_WAITING` para a que toca e `REQUEST_NOT_FOUND` para um código inexistente.
- **IT-07** — Dado dois pedidos esperando, quando `StartAsync` é chamado duas vezes, então volta a mesma música com o mesmo `StartedAt`. Quando `FinishAsync` recebe outro código, então devolve falso e a música continua; com o código dela, verdadeiro; de novo, falso; com `Removed`, `ArgumentOutOfRangeException`. Dado a comanda 12 com uma tocada, uma pulada, uma que falhou e uma tirada pelo gerente, quando `ListFinishedAsync` é lida, então traz as quatro da mais nova para a mais antiga, só as 2 primeiras com limite 2, e a comanda 7 recebe lista vazia.
- **IT-08** — Dado a playlist da casa A, B e C e nenhum pedido, quando A começa e falha, então a seguinte é B. Quando a 12 pede D com B tocando, então B continua, e depois vêm D, C e A. Com um pedido esperando, `houseFirst` começa a da casa; sem playlist, começa o pedido. Com a playlist A e B sem nenhum começo, se a comanda 12 pede A e ela toca, a da casa seguinte é B. Sem playlist e sem pedidos, `StartAsync` devolve `null`.
- **IT-09** — Dado a comanda 12 com uma música tocando e duas esperando e a 7 com uma esperando, quando `BlockAsync(12)` é chamado, então nada toca, só o pedido da 7 espera, a lista da 12 mostra uma `Skipped` e duas `Removed`, `ListAsync` traz 12 e os dois aparelhos da 12 recebem `COMANDA_BLOCKED` ao pedir, enquanto a 7 pede. Repetir dá sucesso; a comanda 301 recebe `COMANDA_OUT_OF_RANGE`; com 40 e 3 também bloqueadas, `ListAsync` traz 3, 12 e 40. Depois de `UnblockAsync(12)`, ela pede de novo e os pedidos tirados não voltam; desbloquear a 99, que não estava bloqueada, não dá erro.
- **IT-10** — Dado um pedido esperando, quando os pedidos são pausados, duas vezes seguidas, então `AcceptingRequests` é falso e `StartAsync` ainda começa quem esperava; quando o bar volta a receber, então o pedido novo é aceito. Dado uma música tocando e 201 pedidos esperando, 3 de cada uma de 67 comandas, então `Next` traz 200; quando `ClearAsync` é chamado, então `Next` fica vazia, os pedidos aparecem como `Removed` para as comandas deles e a que toca continua.
- **IT-11** — Dado, às 05:59 de São Paulo, uma música tocando, um pedido esperando, a comanda 12 bloqueada e os pedidos pausados, quando o relógio chega às 06:00, então `Next` está vazia, a 12 não está bloqueada, o bar aceita pedidos, `Now` ainda é a mesma música e `FinishAsync` a encerra. Para a comanda 7, que ouviu uma música às 05:00, `ListFinishedAsync` volta vazia; se ela pede às 06:01 e a comanda 9 às 06:02, a ordem é 7 e 9. Em outra noite, às 02:00, com um pedido da 7 feito nessa hora, a 12 bloqueada e os pedidos pausados, quando a virada passa de 06:00 para 01:00, então `Next` está vazia, a 12 não está bloqueada e o bar aceita pedidos.
- **IT-12** — Dado um bar que nunca gravou nada, quando 40 pedidos da comanda 12, de 40 músicas, são feitos ao mesmo tempo, então 3 são aceitos, 37 recebem `COMANDA_LIMIT_REACHED` e nenhum lança exceção. Quando 10 comandas pedem a mesma música juntas, então 1 é aceito e 9 recebem `ALREADY_IN_QUEUE`. Dois `StartAsync` juntos devolvem o mesmo pedido; dois `FinishAsync` juntos, um verdadeiro e um falso. Com 20 pedidos da comanda 8 e `BlockAsync(8)` juntos, no fim nenhum pedido dela espera.
- **IT-13** — Dado, em dois bares, um pedido de comanda, uma música da casa e um bloqueio, criados há 31 dias e há 29 dias, quando as tarefas diárias rodam duas vezes, então as linhas de 31 dias não existem mais no banco e as de 29 dias continuam.
- **IT-14** — Dado dois bares com a comanda 12 e a mesma música pedida nos dois, quando o gerente do bar B usa o código do pedido do bar A, então recebe `REQUEST_NOT_FOUND`, e o do bar A consegue remover. Bloquear a 12 no bar A não muda a fila nem o bloqueio do bar B. Quando o catálogo troca o título da música e a marca como não tocável, então o pedido que espera mostra o título antigo e ainda começa.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — a jornada é provada na SPEC-0024 (pedir, acompanhar e remover) e na SPEC-0023 (remover, bloquear e recomeçar a fila).

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade.

**Dublês e dados de teste:** `FakeVenues` e `FakeCatalog`, de `tests/Juker.Fakes`, postos por `AddJukerFake<T>()` só no lugar de `IVenuesModule` e `ICatalogModule`. `AddJukerFakes()` não serve aqui: ele trocaria também a fila e os bloqueios, que são o que se prova. A playlist da casa vem de `FakeCatalog.SetHousePlaylist`. Bar com comandas 1–300 e regras padrão, salvo quando o teste diz outra coisa. Para mudar a virada no meio do IT-11, embrulhe o `FakeVenues` numa classe do próprio teste que devolve as regras da vez. Cada chamada roda num escopo de DI próprio, como numa requisição. Horas são de São Paulo; o relógio falso só anda para a frente.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** primeira migration do módulo, no schema `queue`: só cria tabelas.
- **Compatibilidade:** N/A — nenhuma tela usa a fila ainda.
- **Observabilidade:** a limpeza diária registra no log quantos pedidos e bloqueios apagou.
- **Rollback:** reverter o merge; a migration aditiva pode ficar.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: ordem justa, sem banco**
- [x] Red: UT-01 a UT-04 com a tag `SPEC-0018:<ID>`, falhando porque a regra não existe
- [x] Green: a função pura no domínio do módulo; o projeto de testes de unidade ganha o CsCheck e perde `JukerAllowZeroTests`
- [x] Refactor e validação (G2/G3)

**Fase 2: pedir, ler e tirar**
- [x] Red: IT-01 a IT-06 com a tag `SPEC-0018:<ID>`, falhando porque `IQueueModule` não está registrado
- [x] Green: `DbContext`, primeira migration, `AddAsync`, `GetAsync`, `RemoveOwnAsync` e `RemoveAsync`, com o mínimo de começo, fim, pausa e bloqueio que esses testes pedem
- [x] Refactor e validação (G2/G3)

**Fase 3: tocar, playlist da casa, bloqueio e virada**
- [x] Red: IT-07 a IT-11 falhando pelo motivo certo
- [x] Green: o resto de `IQueueModule` e `IComandaBlocks`
- [x] Refactor e validação (G2/G3)

**Fase 4: disputa, limpeza e separação entre bares**
- [x] Red: IT-12 a IT-14 falhando pelo motivo certo
- [x] Green: uma escrita por bar de cada vez e a tarefa diária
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: unit_queue exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 2s 370ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — 866ecdb | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:38.01); suítes afetadas 4/14: unit_queue exit 0 (duration: 5s 113ms); it_produto exit 0 (duration: 9s 906ms); arquitetura exit 0 (duration: 2s 313ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — b8686be | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 2s 615ms) — b8686be | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 5748def (3 minor) e de novo em b8686be, com os três corrigidos — b8686be | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:39.42); test exit 0 (duration: 4m 11s 925ms); test_integration exit 0 (duration: 4m 03s 535ms); test_e2e exit 0 (duration: 30s 223ms); arch_test exit 0 (duration: 2s 576ms); security_scan exit 0 ([90m6:23PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 47b3b7a | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 5c9bbad (árvore suja) | 2026-12-25 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T20:57:24Z | review | minor | contexto-reusado | VenueNight.InTurnAsync guarda entidades de uma operação para a outra no mesmo escopo: reproduzido RemoveAsync tirando a música que já tocava. Corrigir com ChangeTracker.Clear ao obter a vez | teste:tests/Juker.IntegrationTests/Queue/PlaybackTests.cs | Quem_faz_varias_operacoes_seguidas_ve_o_que_os_outros_mudaram_entre_elas falha em 2245c36 e passa em b8686be (manual) | 2027-06-23 |
| ACH-02 | 2026-12-25T20:57:24Z | review | minor | teste-faltando | nenhum teste faz BlockAsync falhar no meio; separar a gravação em duas passaria. O código está certo | teste:tests/Juker.IntegrationTests/Queue/BlockTests.cs | Bloqueio_que_falha_no_meio_nao_deixa_nada_pela_metade falha com o bloqueio em transação separada e passa em b8686be (manual) | 2027-06-23 |
| ACH-03 | 2026-12-25T20:57:24Z | review | minor | spec-noite-do-fim | ListFinishedAsync pela noite do fim mostra à comanda 12 de hoje a música da 12 de ontem, encerrada quando a TV liga. Vale a noite do pedido: depois da virada a lista volta vazia (seção 6). Sai a coluna finished_night | teste:tests/Juker.IntegrationTests/Queue/NightTests.cs | Musica_que_atravessa_a_virada_nao_aparece_para_a_comanda_da_noite_nova falha em 2245c36 e passa em b8686be (manual) | 2027-06-23 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
A fila justa funciona: a próxima música é sempre da comanda que está há mais tempo sem tocar uma, então ninguém monopoliza a TV e quem chega tarde não espera a fila inteira. O servidor também recusa pedido repetido, longo ou acima do limite, com um texto claro; toca a playlist da casa quando não há pedidos; deixa o gerente tirar músicas, pausar os pedidos e bloquear uma comanda; e recomeça tudo na virada da noite.

### Como foi feito
Testes em `1e8c525` (esqueleto), `f38c876`, `866ecdb`, `5748def` e `2245c36`; código em `36d216b`, `a36e360`, `6284f30` e `b8686be`.

- A ordem é uma função pura, calculada a cada leitura; nenhuma posição é gravada.
- Toda escrita passa por uma trava do bar e lê o relógio dentro dela; a leitura não pega a trava e vê um retrato só do banco.
- O próprio banco garante uma música tocando por bar.
- Cada pedido só aparece para a comanda na noite em que foi feito: no dia seguinte o número é de outra pessoa (ACH-03).
- A revisão achou que, no mesmo escopo, tirar um pedido podia tirar a música que já tocava; corrigido em `b8686be` (ACH-01).

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | A lista de comandas e horas é a da última coluna; no exemplo 5, nas duas situações | PASS | `FairOrderTests.cs`; CI 51850040910 do PR 33 |
| UT-02 | A comanda que começa só é a mesma do começo anterior se nenhuma outra esperava. Começo que falhou sai do histórico | PASS | `FairOrderPropertyTests.cs`; CI 51850040910 do PR 33 |
| UT-03 | Os começos seguem a lista calculada no início | PASS | `FairOrderPropertyTests.cs`; CI 51850040910 do PR 33 |
| UT-04 | A conta nunca passa de 1. Começo que falhou não conta, nem o das outras nem o dela | PASS | `FairOrderPropertyTests.cs`; CI 51850040910 do PR 33 |
| IT-01 | `Now` é nulo, `Next` está vazia e o bar aceita pedidos. Quando a 12 pede A (3:00), B (4:00) e C (5:00) às 20:00, 20:01 e 20:02 e a 7 pede D (2:30) às 20:05, então o… | PASS | `OrderTests.cs`; CI 51850040910 do PR 33 |
| IT-02 | Os começos seguem a ordem da tabela, igual à lista de `GetAsync` antes do primeiro | PASS | `OrderTests.cs`; CI 51850040910 do PR 33 |
| IT-03 | Volta o código, o tipo e o texto da linha e a fila não muda. Uma música de 10:00 é aceita. Com bar pausado e comanda bloqueada, volta `REQUESTS_PAUSED`; com 3… | PASS | `RefusalTests.cs`; CI 51850040910 do PR 33 |
| IT-04 | Volta o mesmo `RequestId`, com o aparelho original, e a fila continua A, B e C. Quando A começa, então a 12 consegue pedir D | PASS | `RepeatTests.cs`; CI 51850040910 do PR 33 |
| IT-05 | Recebe `RECENTLY_PLAYED` e depois o pedido aceito. Se a música falhou, saiu da fila sem tocar ou só a casa tocou, o pedido é aceito na hora. Com a janela em 0, também… | PASS | `RepeatTests.cs`; CI 51850040910 do PR 33 |
| IT-06 | Recebem `REQUEST_NOT_FOUND`; quando o aparelho que pediu tenta, então o pedido sai, a vaga abre e ele não aparece em `ListFinishedAsync`; tirar de novo dá… | PASS | `RemovalTests.cs`; CI 51850040910 do PR 33 |
| IT-07 | Volta a mesma música com o mesmo `StartedAt`. Quando `FinishAsync` recebe outro código, então devolve falso e a música continua; com o código dela, verdadeiro; de… | PASS | `PlaybackTests.cs`; CI 51850040910 do PR 33 |
| IT-08 | A seguinte é B. Quando a 12 pede D com B tocando, então B continua, e depois vêm D, C e A. Com um pedido esperando, `houseFirst` começa a da casa; sem playlist,… | PASS | `HousePlaylistTests.cs`; CI 51850040910 do PR 33 |
| IT-09 | Nada toca, só o pedido da 7 espera, a lista da 12 mostra uma `Skipped` e duas `Removed`, `ListAsync` traz 12 e os dois aparelhos da 12 recebem `COMANDA_BLOCKED` ao… | PASS | `BlockTests.cs`; CI 51850040910 do PR 33 |
| IT-10 | `AcceptingRequests` é falso e `StartAsync` ainda começa quem esperava; quando o bar volta a receber, então o pedido novo é aceito. Dado uma música tocando e 201… | PASS | `PauseAndClearTests.cs`; CI 51850040910 do PR 33 |
| IT-11 | `Next` está vazia, a 12 não está bloqueada, o bar aceita pedidos, `Now` ainda é a mesma música e `FinishAsync` a encerra. Para a comanda 7, que ouviu uma música às… | PASS | `NightTests.cs`; CI 51850040910 do PR 33 |
| IT-12 | 3 são aceitos, 37 recebem `COMANDA_LIMIT_REACHED` e nenhum lança exceção. Quando 10 comandas pedem a mesma música juntas, então 1 é aceito e 9 recebem… | PASS | `TogetherTests.cs`; CI 51850040910 do PR 33 |
| IT-13 | As linhas de 31 dias não existem mais no banco e as de 29 dias continuam | PASS | `CleanupTests.cs`; CI 51850040910 do PR 33 |
| IT-14 | Recebe `REQUEST_NOT_FOUND`, e o do bar A consegue remover. Bloquear a 12 no bar A não muda a fila nem o bloqueio do bar B. Quando o catálogo troca o título da música… | PASS | `VenueSeparationTests.cs`; CI 51850040910 do PR 33 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — 40 pedidos ao mesmo tempo da mesma comanda dão 3 aceitos e nenhuma falha (IT-12); 10.000 noites sorteadas sem ninguém furar a vez (UT-02 a UT-04)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Para a SPEC-0020: chamar `StartAsync` só quando for preciso, porque ele sempre lê a playlist da casa.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 33, com merge commit.

### Pendências
Nenhuma spec nova. Para a SPEC-0020: chamar `StartAsync` só quando for preciso, porque ele sempre lê a playlist da casa.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | A próxima é da comanda há mais tempo sem começar uma música; a fila ganha o bloqueio de comanda (era da SPEC-0022), a playlist da casa e a limpeza em 30 dias; saem as rotas HTTP, os eventos e os votos (agora na SPEC-0019) | Na regra antiga, quem chega às 23h toca três seguidas; e o bloqueio precisa ficar junto dos pedidos que ele tira da fila | SPEC-0021, SPEC-0023, SPEC-0024 | thomas, 2026-12-24 |
