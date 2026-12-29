---
id: SPEC-0019
title: Votos
tier: full
type: feature
user_facing: true
security: [acesso]
status: implemented
created: 2026-09-30
parent: SPEC-0037
depends_on: [SPEC-0021, SPEC-0039]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Queue/Juker.Modules.Queue/**", "src/Modules/Queue/Juker.Modules.Queue.Contracts/**", "tests/Juker.Modules.Queue.UnitTests/**", "tests/Juker.IntegrationTests/Queue/**", "src/Modules/Venues/Juker.Modules.Venues/**", "src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Venues/**", "src/Modules/Playback/Juker.Modules.Playback/**", "tests/Juker.IntegrationTests/Playback/**", "src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/Tv/**", "src/Web/Juker.Web/Admin/**", "src/Web/Juker.Web/wwwroot/js/tv/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "src/Web/Juker.Web/wwwroot/css/tv.css", "src/Web/Juker.Web/wwwroot/css/admin.css", "tests/Juker.Web.UnitTests/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.IntegrationTests/Web/Tv/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "tests/Juker.E2ETests/Pages/Tv/**", "tests/Juker.Fakes/FakeQueue.cs", "tests/Juker.Fakes/FakeVenues.cs", "tests/Juker.IntegrationTests/Contracts/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Tv/**", "tests/Juker.TestKit.E2E/TvNextSong.cs", "tests/Juker.E2ETests/Admin/**", "tests/Juker.E2ETests/Pages/Admin/**"]
adrs: [ADR-0020, ADR-0023]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:1c4bebfa5d656add4183fdd85a0a5f419e290d6c7bf617e8a853defc20e1e72b;emendas=2
---

# SPEC-0019 — Votos

## 1. Visão Geral
O salão vota nas músicas que esperam: cada comanda curte ou não curte as das outras. A mais curtida toca antes dentro da rodada, sem furar a vez de ninguém. Quando os votos contra passam dos votos a favor em cinco, a música sai da fila e a comanda que pediu fica sabendo. O bar escolhe esse número, pode desligar a saída e vê no painel quem votou contra.

## 2. Motivação & Escopo
**Motivação:** o fundador pediu "se a galera curtir, a música sobe". O voto precisa mexer na ordem sem que uma comanda popular tome a noite e sem que o gerente tenha de tirar à mão a música que ninguém quer.

**Objetivos (dentro do escopo):**
- Votar a favor, votar contra e tirar o voto, com um voto por comanda em cada pedido de outra comanda.
- Ordem da fila com votos. Sem votos, ela continua igual à de hoje.
- Tirar da fila o pedido rejeitado e avisar a comanda que pediu.
- Saldo de votos no celular, na TV e no painel; quem votou contra, só no painel.
- Opção `--votes-to-remove` no comando `venue`.

**Não-objetivos (fora do escopo):**
- Votar na música que toca ou na da própria comanda.
- Mostrar aos clientes quem votou: só a equipe vê, no painel, quem votou contra.
- Mudar o limite pela tela: SPEC-0040.
- Linha própria para a saída por votos no resumo da noite.

## 3. Dependências
- **Implementações necessárias:** SPEC-0039 (resumo da noite e `ForgetAsync`) e, por ela, SPEC-0011 e SPEC-0014 (comando `venue` e as opções dele), SPEC-0018 (fila e bloqueio), SPEC-0020 (resposta à TV), SPEC-0023 (painel) e SPEC-0024 (tela Fila). Também a SPEC-0021 (página da TV) e, por ela, a SPEC-0045 (`core.js`), para a TV mostrar o saldo.
- **Contratos consumidos:** N/A — tudo o que esta spec usa vem de specs já implementadas.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. A ordem da fila é uma função pura do módulo Queue, refeita a cada leitura (SPEC-0018). As telas são páginas do servidor com formulário comum (ADR-0020) e os módulos se chamam direto (ADR-0023).

**Decisão:** a função da ordem passa a receber também o saldo de cada pedido e tira a volta atual dos começos da noite. Nada sobre a ordem é gravado. O voto é guardado no módulo Queue, um por pedido e comanda, e a saída por votos acontece na mesma gravação do voto que a causou. Votar é um formulário da tela Fila.

**Justificativa:** voto, bloqueio e saída ficam dentro da "uma escrita por bar de cada vez" que a fila já garante. Dois votos juntos não tiram a mesma música duas vezes.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** nota que mistura tempo de espera e votos (ninguém no bar consegue prever a ordem); voto por aparelho (quem tem mais celulares manda mais); gravar a volta atual (pode ficar errada depois de uma queda, e o histórico já a conta).

**ADRs:** ADR-0020 (telas) e ADR-0023 (chamada direta entre módulos).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — a mesma conta em memória de até 200 pedidos, com um número a mais em cada um.
- **Segurança:** a comanda que vota vem sempre da sessão — IT-09.
- **Privacidade e dados pessoais:** guarda o número da comanda e o voto, por até 30 dias, e `juker admin forget` apaga antes — IT-06. Nenhuma tela do cliente nem a resposta à TV diz quem votou — IT-08 e IT-09. A equipe vê quem votou contra, e `/privacidade` diz isso ao cliente — IT-09.
- **Disponibilidade e resiliência:** repetir um voto não muda nada — IT-01; votos que chegam juntos tiram a música uma vez só — IT-05.
- **Acessibilidade (UI):** botões com `aria-pressed` e nome com o título da música — UT-05; com 44×44 px ou mais e sem violação do axe — E2E-01.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** `IQueueModule` ganha `VoteAsync`, `ListVotesAsync` e `ListVotesAgainstAsync`, a tela Fila ganha "Curtir" e "Não curtir" e o comando `venue` ganha `--votes-to-remove`.
Cada comanda tem um voto por pedido de outra comanda; vale o último toque, de qualquer aparelho dela.
O voto só muda a ordem entre comandas que ainda não tocaram na volta atual. Sem voto nenhum, a ordem é a da fila justa.
O voto que baixa o saldo de um pedido para −5 ou menos o tira da fila na hora; o bar muda o número ou desliga a saída.
O saldo aparece no celular, na TV e no painel; quem votou contra, só no painel da equipe.

```csharp
// Juker.Modules.Queue.Contracts — QueueItem ganha:
public int Score { get; init; }              // votos a favor menos votos contra; 0 na música da casa
// FinishReason ganha, no fim da lista:
VotedOut,                                    // saiu pelos votos do salão
// IQueueModule ganha:
//   value: 1 a favor, -1 contra, 0 tira o voto.
Task<Result> VoteAsync(GuestIdentity guest, Guid requestId, int value, CancellationToken cancellationToken);
//   Os votos desta comanda nos pedidos que esperam nesta noite: RequestId → 1 ou -1.
Task<IReadOnlyDictionary<Guid, int>> ListVotesAsync(GuestIdentity guest, CancellationToken cancellationToken);
//   Para a equipe, só desta noite: os pedidos que esperam com voto contra, na ordem da fila; depois os 5 últimos que saíram pelos votos, o mais novo primeiro.
Task<IReadOnlyList<VotesAgainst>> ListVotesAgainstAsync(VenueId venue, CancellationToken cancellationToken);
public sealed record VotesAgainst(Guid RequestId, string Title, int Comanda, bool VotedOut, IReadOnlyList<int> Against); // Comanda pediu; Against votou contra, em ordem crescente
// Juker.Modules.Venues.Contracts — VenueRules ganha:
public int VotesToRemove { get; init; } = 5; // o voto que baixa o saldo para -VotesToRemove ou menos tira o pedido; 0 desliga
```

**Ordem com votos.** **Volta** é o trecho da noite em que nenhuma comanda repete; na tela ela se chama "rodada". "Começo" é o mesmo da SPEC-0018: a música de comanda que toca, a tocada e a pulada.
1. A volta atual sai do histórico: percorra os começos da noite em ordem e junte as comandas. Quando começa uma que já está na volta, abre-se uma volta nova, só com ela.
2. Candidatas à próxima música são as comandas que esperam e não estão na volta atual.
3. Se não há nenhuma, a volta acabou. São candidatas todas as que esperam, menos a que começou a última música, se houver outra esperando.
4. Entre as candidatas, a próxima é a de maior saldo no primeiro pedido esperando. No empate, vale a fila justa: a que está há mais tempo sem começar, com quem não começou nenhuma na frente, e depois o primeiro pedido mais antigo.
5. Dentro da comanda vale a ordem dos pedidos. Voto no segundo pedido dela só pesa quando ele virar o primeiro.
6. A lista repete essa regra para cada posição, supondo que a música anterior já começou e que os saldos não mudam. `Position`, `WaitAhead` e `StartAsync` seguem essa lista.

| Exemplo | Já começaram | Volta atual | Esperando: hora e (saldo) | Ordem certa | Por quê |
|---|---|---|---|---|---|
| 1. Ninguém tocou ainda | nenhuma | vazia | 7 às 20:00 (0); 9 às 20:01 (+2); 12 às 20:02 (−1) | 9 (20:01), 7 (20:00), 12 (20:02) | as três são candidatas e manda o saldo; sem votos seria 7, 9, 12 |
| 2. Voto não fura a vez | 12 às 21:00 | 12 | 12 às 21:01 (+10); 7 às 21:02 (−3); 9 às 21:03 (0) | 9 (21:03), 7 (21:02), 12 (21:01) | a 12 já tocou nesta volta e espera a 7 e a 9, mesmo com +10 |
| 3. Volta nova no meio | 3 às 22:40, 8 às 22:45, 3 às 22:50 | 3 | 3 às 22:51 (+5); 8 às 22:52 (0); 40 às 23:00 (−1), 23:01 (0) | 8 (22:52), 40 (23:00), 3 (22:51), 40 (23:01) | a 3 repetiu às 22:50 e abriu a volta; faltam 8 e 40, e só depois a 3 volta |
| 4. Quem acabou de tocar não abre a volta | 5 às 21:00, 6 às 21:04 | 5 e 6 | 5 às 21:05 (0); 6 às 21:06 (+8) | 5 (21:05), 6 (21:06) | a volta acabou; a 6 foi a última e fica de fora, mesmo com +8 |
| 5. Rejeitada espera mais, não para sempre | 5 às 21:00 | 5 | 5 às 21:01 (−4); 6 às 21:02 (0), 21:03 (+3); 7 às 21:04 (+1), 21:05 (+2) | 7 (21:04), 6 (21:02), 7 (21:05), 6 (21:03), 5 (21:01) | na volta seguinte 7 e 6 passam de novo na frente da 5; uma terceira vez não podem |

**Votar (`VoteAsync`)** — confere nesta ordem e para no primeiro motivo; recusa não muda nada:

| Quando | Resultado | Texto |
|---|---|---|
| `value` não é 1, 0 nem −1 | `VOTE_VALUE_INVALID` (Validation) | "Voto inválido." |
| a comanda está bloqueada | `COMANDA_BLOCKED` (Forbidden) | "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar." |
| o pedido não existe ou é de outro bar | `REQUEST_NOT_FOUND` (NotFound) | "Esse pedido não existe." |
| o pedido é da própria comanda, de qualquer aparelho | `VOTE_OWN` (Forbidden) | "Não dá para votar na música da sua comanda." |
| a música já toca, já acabou, é de outra noite ou é da casa | `NOT_WAITING` (Conflict) | "Essa música não está mais esperando." |

O voto novo troca o anterior da comanda naquele pedido. Repetir o mesmo voto, ou tirar o que não existe, dá certo e não muda nada. Votar continua valendo com os pedidos pausados.

**Saída pelos votos.** Quando um voto baixa o saldo de um pedido que espera e ele fica em −`VotesToRemove` ou menos, ele sai da fila na mesma gravação, com o motivo `VotedOut`. Baixa o saldo quem vota contra ou tira a própria curtida; curtir nunca tira a música. Vale também para o segundo e o terceiro pedido da comanda.
- A vaga abre na hora, a saída não conta como começo e a música pode ser pedida de novo em seguida, com saldo 0.
- Com `VotesToRemove` em 0 ninguém sai pelos votos, mas a ordem continua mudando. Trocar o limite não tira ninguém na hora: vale quando um voto baixar o saldo do pedido de novo.
- `FinishAsync` recusa `VotedOut` como já recusa `Removed` (`ArgumentOutOfRangeException`).
- No resumo da noite (SPEC-0039), o pedido conta em "Pedidos" e em nenhuma outra linha.

**Bloqueio.** `BlockAsync` passa a apagar também, na mesma gravação, os votos da comanda nos pedidos que esperam, e os saldos mudam na hora. Nenhuma música sai por isso: bloqueio não é voto. `UnblockAsync` devolve o direito de votar, não os votos.

**Apagar.** Os votos somem junto com o pedido, na limpeza diária, depois de 30 dias. `ForgetAsync` da fila, que o `juker admin forget` chama (SPEC-0039), passa a apagar também os votos que a comanda deu naquela noite; o número que ele devolve não conta votos.

**Tela Fila.** Em "Próximas", cada item tem `id="pedido-{id}"` e mostra o saldo: "+3", "0" ou "−2" (com o sinal de menos `−`), com "Votos: " antes, só para leitor de tela.

```text
POST /b/{slug}/pedidos/{id}/voto (valor = 1, 0 ou -1)   política Guest
  deu certo: 303 /b/{slug}/fila#pedido-{id}   ·   recusou: 422, a Fila com o texto no alto, em role="alert"
```

- Pedido de outra comanda: "Curtir" e "Não curtir", com os nomes acessíveis "Curtir “{título}”" e "Não curtir “{título}”". O botão do voto em vigor tem `aria-pressed="true"` e envia 0; o outro tem `aria-pressed="false"` e envia o valor dele.
- Pedido da própria comanda, ou qualquer um para a comanda bloqueada: só o saldo.
- Com algum botão de voto na tela, "Próximas" ganha a frase "Voto muda a ordem dentro da rodada. Não fura a vez de ninguém."
- `valor` ausente ou que não é número inteiro responde "Voto inválido."
- "Já passaram" ganha o texto de `VotedOut`: "Saiu pelos votos do salão."
- Em `/privacidade`, "O que guardamos" termina com: "Guardamos também os votos da sua comanda. Os outros clientes veem só o saldo de cada música; a equipe do bar vê quem votou contra."

**TV e painel.** Ao lado da comanda, a fila do painel mostra "Votos: +3" ou "Votos: −2", e "A seguir", na TV, um ícone de polegar com "+3" ou "−2"; saldo 0 não aparece.
- TV: cada item de `next`, na resposta de `POST /api/v1/tv/sync` e na `view` do `core.js` (SPEC-0045), ganha o número `score`, como `"score": 3`. Quem escreve o texto é o `screen.js` (SPEC-0021).
- Painel, no trecho ao vivo: o pedido com voto contra traz "Contra: comandas 20, 21 e 22" (com duas, "Contra: comandas 20 e 21"; com uma, "Contra: comanda 20"). Logo depois da fila, a seção "Saíram pelos votos", com título, comanda que pediu e o mesmo texto; sem nenhum, ela não aparece.

**Comando.** `juker admin venue --slug rock --votes-to-remove 0..50` (ao criar, 5), conferida depois de `--external-searches`. O estado final ganha, como última linha de "Regras da noite", "Votos contra que tiram a música da fila: 5" (com 0, "Votos contra que tiram a música da fila: 0 (desligado)"). Fora da faixa ou com texto: "--votes-to-remove vai de 0 a 50.", saída 1 e nada muda.

**Design:** tokens e componentes da SPEC-0007. "Curtir", o saldo e "Não curtir" ficam numa linha própria, embaixo do título, só com texto; o botão apertado é preenchido e o outro tem só o contorno, para não depender da cor. De 320 a 430 px, sem rolagem lateral.

**Arquivos/módulos afetados:** ver `touches`. Os testes que comparam a saída inteira do `venue` ganham a linha nova, e os dublês de `tests/Juker.Fakes` ganham os membros novos.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Fila sem votos | os exemplos da fila justa, da SPEC-0018 | a mesma ordem de antes | CH-01 |
| Ordem com votos | os cinco exemplos da seção 6 | a ordem da tabela | UT-01 |
| Votar a favor | a 12 curte o pedido da 9, que está atrás da 7, também com os pedidos pausados | saldo +1; a 9 passa à frente e toca antes | IT-01, E2E-01 |
| Trocar, repetir e tirar o voto | outro aparelho da 12 não curte o mesmo pedido; −1 de novo; depois 0 | um voto só, e o saldo vai de +1 a −1; nada muda; saldo volta a 0 | IT-01, IT-09 |
| Valor inválido | 2, −100, `abc` ou ausente | `VOTE_VALUE_INVALID`; na tela, 422 | IT-02, IT-09 |
| Comanda bloqueada | voto em pedido de outra comanda | `COMANDA_BLOCKED`; na tela, sem botões | IT-02, IT-09, UT-05 |
| Pedido que não existe | código inventado; pedido de outro bar | `REQUEST_NOT_FOUND` | IT-02 |
| Votar no próprio | o segundo aparelho da 12, no pedido da 12 | `VOTE_OWN`; na tela, sem botões | IT-02, IT-09, UT-05 |
| Não espera mais | tocando; acabou; de ontem; da casa | `NOT_WAITING` | IT-02 |
| Saída pelos votos | quinto voto contra, sem nenhum a favor | sai como `VotedOut`; a comanda lê "Saiu pelos votos do salão." | IT-03, UT-05, E2E-01 |
| Depois da saída | a mesma comanda pede a mesma música; o resumo da noite é lido | aceito na hora, com saldo 0 e a vez que ela tinha; a que saiu conta só em "Pedidos" | IT-03 |
| Limite do bar | 2; 0; baixar de 5 para 3 com saldo −4 | sai no segundo; nunca sai; uma curtida não a tira, e o voto contra seguinte tira | IT-03 |
| Terminar como `VotedOut` | `FinishAsync` com `VotedOut` | `ArgumentOutOfRangeException` | IT-03 |
| Bloqueio anula votos | a 9, que votou em dois pedidos, é bloqueada e depois desbloqueada | os votos dela somem e nenhuma música sai por isso; pode votar, e os votos antigos não voltam | IT-04 |
| Quem votou contra | pedidos que esperam com voto contra; seis que saíram pelos votos | as comandas de cada um, em ordem; só os 5 últimos | IT-03, IT-04 |
| Chegaram juntos | 10 comandas contra; 10 aparelhos da mesma comanda a favor | 5 votos aceitos e uma saída; saldo +1 | IT-05 |
| Apagar | pedidos de 31 e de 29 dias, com votos; `ForgetAsync` da comanda 9 | somem com o pedido; ficam; somem só os que a 9 deu | IT-06 |
| Opção do comando | sem a opção; 0; 50; 51; `dez` | 5; "0 (desligado)"; 50; recusadas com saída 1 | IT-07 |
| Saldo na TV | próximas com saldo a favor, 0 e contra | `score` na resposta e na `view`; na tela, o ícone com "+1", nada e o ícone com "−1" | IT-08, E2E-02 |
| Votos no painel | saldos 3, 0 e −2; votos contra; um pedido que saiu | "Votos: +3", nada e "Votos: −2"; "Contra: …"; "Saíram pelos votos" | UT-05, IT-09 |
| Voto pela tela | toque em "Curtir" | 303 para a música votada, com o botão apertado | IT-09, E2E-01 |
| Aviso de privacidade | `/privacidade` | traz a frase dos votos | IT-09 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | uma comanda vota com dez celulares para valer dez | conta um voto; o de outra comanda soma | regra do produto | IT-05 |
| AB-02 | acesso | mandar `comanda=9` a mais no formulário para votar por outra | campo ignorado: o voto é da comanda da sessão | v5.0.0-15.3.3 | IT-09 |
| AB-03 | acesso | mandar `valor=-100` para tirar a música sozinho | 422 "Voto inválido." e saldo igual; `valor=-1` conta um | v5.0.0-2.2.1 | IT-09 |
| AB-04 | acesso | a comanda curte o próprio pedido por outro aparelho, sem passar pela tela | `VOTE_OWN`; a comanda 3 consegue votar nele | regra do produto | IT-02 |
| AB-05 | acesso | a comanda bloqueada envia o voto direto | `COMANDA_BLOCKED`; desbloqueada, vota | v5.0.0-8.2.1 | IT-02, IT-04 |
| AB-06 | acesso | votar no pedido de outro bar | `REQUEST_NOT_FOUND` e saldo igual; no próprio bar, vota | v5.0.0-8.2.2 | IT-02 |
| AB-07 | acesso | votar sem ter entrado | 303 `/b/rock` e saldo igual; com entrada válida, o voto vale | v5.0.0-8.2.1 | IT-09 |
| AB-08 | acesso | um cliente tenta descobrir quem votou contra, pela página, pelo trecho ao vivo ou pela resposta à TV | só o saldo aparece, e cada comanda vê o próprio voto; a equipe vê, no painel | regra do produto | IT-08, IT-09 |
| AB-09 | acesso | uma pessoa entra como cinco comandas e tira as músicas dos outros | o painel mostra quais votaram contra cada música; o gerente as bloqueia e os votos delas no que espera somem; com o limite em 0 nada sai | regra do produto | IT-03, IT-04, UT-05 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | sem voto nenhum, a ordem é igual à da fila justa | regra do produto: quem não quer votar não perde nada | noites de até 60 passos com 1 a 8 comandas: pedidos (até 3 esperando por comanda), saídas, começos, pulos e falhas, com todos os saldos em 0 | UT-02 |
| INV-02 | a mesma comanda nunca começa duas músicas seguidas (sem contar a que falhou) enquanto outra comanda espera | regra do produto: voto não fura a vez | as mesmas noites, com bloqueios e com saldos de −20 a +20 que mudam entre os passos | UT-03 |
| INV-03 | a ordem mostrada é a ordem em que as músicas começam, se ninguém pedir nem votar, nada sair da fila e nenhuma falhar | regra do produto: a posição mostrada é de verdade | as noites de INV-02, tocando a fila até o fim a partir de cada passo | UT-04 |
| INV-04 | enquanto uma comanda espera sem parar, cada outra comanda começa no máximo duas músicas (sem contar a que falhou) antes da próxima dela | regra do produto: voto atrasa, mas ninguém fica para trás | as noites de INV-02 | UT-03 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- **CH-01** — Dado os cinco exemplos da fila justa do teste `SPEC-0018:UT-01`, sem voto nenhum, quando a ordem é calculada, então é a mesma de antes desta spec (guarda: passa antes da mudança). O teste já existe e ganha também a tag `SPEC-0019:CH-01`.

### 7.2 Testes Unitários
- **UT-01** — Dado os começos, os pedidos e os saldos de cada um dos cinco exemplos da seção 6, quando a ordem é calculada, então a lista de comandas e horas é a de "Ordem certa".
- **UT-02** — Dado 10.000 noites geradas pelo CsCheck sem voto nenhum, quando a ordem de cada passo é calculada pelo módulo e por uma versão simples da fila justa escrita no próprio teste (a comanda há mais tempo sem começar vem primeiro), então as duas listas são iguais (guarda: passa antes da mudança).
- **UT-03** — Dado 10.000 noites com votos, quando cada começo segue a ordem, então a comanda que começa só é a mesma do começo anterior se nenhuma outra esperava; e, para cada comanda que espera, nenhuma outra começou mais de 2 músicas desde a última dela, ou desde que ela passou a esperar, o que for mais recente. Começo que falhou não conta, nem o das outras nem o dela (guarda: passa antes da mudança).
- **UT-04** — Dado as mesmas noites, quando a fila de cada passo é tocada até o fim sem pedido, voto, saída nem falha, então os começos seguem a lista calculada no início (guarda: passa antes da mudança).
- **UT-05** — Dado itens de "Próximas" com saldo 3, 0 e −2, quando são desenhados para outra comanda sem voto, com voto 1 e com voto −1, para a própria comanda e para uma comanda bloqueada, então os saldos são "+3", "0" e "−2", com "Votos: " antes, só para leitor de tela; os dois botões têm o nome com o título, o `aria-pressed` e o `valor` da seção 6; e nos dois últimos casos não há botão nem a frase do voto. Um pedido `VotedOut` em "Já passaram" mostra "Saiu pelos votos do salão." Na fila do painel, os mesmos saldos aparecem como "Votos: +3", nada e "Votos: −2", e pedidos com voto contra de uma, duas e três comandas trazem "Contra: comanda 20", "Contra: comandas 20 e 21" e "Contra: comandas 20, 21 e 22"; "Saíram pelos votos" traz título, comanda e o mesmo texto de um que saiu, e não aparece quando ninguém saiu.

### 7.3 Testes de Integração
- **IT-01** — Dado a comanda 12 com uma música tocando e, esperando, os pedidos da 7, da 9 e da 12, feitos nessa ordem, quando a 12 vota 1 no da 9, então `Next` é 9, 7 e 12, com saldos 1, 0 e 0, e o `WaitAhead` do pedido da 7 passa a ser a duração da música da 9. Quando o segundo aparelho da 12 vota −1 no mesmo pedido, então o saldo é −1, a ordem é 7, 9 e 12 e `ListVotesAsync` traz só esse pedido, com −1, para os dois aparelhos; repetir −1 não muda nada; com 0, uma e outra vez, o saldo volta a 0 e a lista fica vazia. Com os pedidos pausados, a 12 vota 1 outra vez; quando a música dela termina, `StartAsync` começa a da 9.
- **IT-02** — Dado um pedido da comanda 12 esperando, quando ele recebe 2 e −100 da comanda 9, 1 do segundo aparelho da 12 e 1 da 9 bloqueada, então volta o código, o tipo e o texto de cada caso da tabela "Votar" e o saldo continua 0; quando a comanda 3 vota 1, então o saldo é 1. A 3 recebe `REQUEST_NOT_FOUND` para um código inventado e para um pedido do bar `samba`, que continua com 0, e `NOT_WAITING` para um pedido da 7 que toca, um que acabou, um de ontem e uma música da casa.
- **IT-03** — Dado a comanda 7 com A e B esperando, a 8 com C, pedida depois, e o limite padrão, quando 3, 4, 5 e 9 votam −1 em B, então B ainda espera, com −4. Quando a 12 vota −1, então a fila é A e C, `ListFinishedAsync` da 7 traz B como `VotedOut` e `ListVotesAsync` da 12 volta vazia; a 7 pede B de novo, com saldo 0, a fila fica A, C e B, e o resumo da noite conta 4 em "Pedidos" e 0 em "Tiradas pelo bar". Com o limite em 2, um pedido sai no segundo voto contra, e outro, com dois contra e uma curtida, sai quando a curtida é tirada; em 0, continua esperando com −7. Ao baixar de 5 para 3, um pedido com −4 continua, uma curtida o leva a −3 e ele continua, e o voto contra seguinte o tira. Com o limite em 1, mais seis pedidos saem, um por minuto, e `ListVotesAgainstAsync` traz, depois dos que esperam, só os 5 últimos que saíram, o mais novo primeiro. `FinishAsync` com `VotedOut` lança `ArgumentOutOfRangeException` e a música continua tocando.
- **IT-04** — Dado o pedido da 7 com 1 da comanda 9 e −1 da 3, e o da 5 com 1 da 9 e −1 de 11, 3, 10, 4 e 8 (saldo −4), quando a 9 é bloqueada, então o da 7 fica com −1, o da 5 fica com −5 e continua esperando, e `ListVotesAsync` da 9 volta vazia. Quando ela é desbloqueada, então os saldos não mudam e um novo 1 dela no da 7 é aceito. Quando a 12 vota −1 no da 5, então ele sai, e `ListVotesAgainstAsync` traz o da 7, com `Against` 3, e o da 5, com `VotedOut` verdadeiro e `Against` 3, 4, 8, 10, 11 e 12; com a 3 bloqueada, some só o da 7. A lista do bar `samba` é vazia.
- **IT-05** — Dado um pedido da comanda 7 e um da 8, quando dez outras comandas votam −1 no da 7 ao mesmo tempo, então cinco votos dão certo, cinco recebem `NOT_WAITING`, nenhuma chamada lança exceção e o pedido aparece uma vez só no que acabou da 7. Quando dez aparelhos da comanda 9 votam 1 no da 8 ao mesmo tempo, então o saldo é 1; com o voto da 3, é 2.
- **IT-06** — Dado um pedido de 31 dias e um de 29 dias, os dois da comanda 7 e com votos da 9 e da 3, quando as tarefas diárias rodam duas vezes, então os votos do primeiro não existem mais no banco e os do segundo continuam. Quando `ForgetAsync` apaga a comanda 9 na noite do segundo, então some do banco só o voto que a 9 deu; o pedido e o voto da 3 continuam.
- **IT-07** — Dado o bar `rock` criado sem a opção, quando `venue --slug rock` roda, então a última linha das regras é "Votos contra que tiram a música da fila: 5" e `GetRulesAsync` traz 5. Com `--votes-to-remove 0` e `50`, as duas mudam, com "0 (desligado)" e "50"; com `51` e `dez`, a saída é 1, o stderr traz "--votes-to-remove vai de 0 a 50." e o limite continua 50.
- **IT-08** — Dado a TV conectada, uma música tocando e três pedidos de comandas diferentes com saldos 2, 0 e −1, quando a TV chama `POST /api/v1/tv/sync`, então `next` traz os três nessa ordem com `score` 2, 0 e −1, e nada na resposta diz quem votou. Entregue ao `core.js` no Jint, como no `SPEC-0045:IT-01`, ela vira uma `view` com os mesmos três `score`.
- **IT-09** — Dado a comanda 12 dentro do bar `rock` e um pedido da 7 esperando, quando ela envia `valor=-1` com `comanda=9` a mais, então recebe 303 `/b/rock/fila#pedido-{id}` e a Fila dela mostra "−1" com "Não curtir" apertado; na Fila e no trecho da comanda 3 o saldo também é "−1", nenhum botão está apertado e nada diz que a 12 votou; em `/admin`, com a sessão da equipe, aparece "Contra: comanda 12". `valor=0` tira o voto. `valor=-100`, `valor=abc` e sem `valor` dão 422 com "Voto inválido." em `role="alert"`; o próprio pedido dá 422 com o texto de `VOTE_OWN`; com a 12 bloqueada, 422 com o texto de `COMANDA_BLOCKED`. Sem sessão, 303 `/b/rock` e o saldo não muda. `/privacidade` traz a frase dos votos.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando com o limite padrão, a música da comanda 12 tocando e pedidos da 7 e da 9 esperando nessa ordem, quando a 12, em Chromium, toca em "Curtir" na música da 9, então a da 9 passa para a posição 1, com "+1" e o botão apertado. Quando 9, 3, 4, 5 e 12 tocam em "Não curtir" na música da 7, então ela some da fila da 12, e o celular da 7 mostra "Saiu pelos votos do salão." sem recarregar. Os botões têm 44×44 px ou mais e o axe não acha violação na Fila.
- **E2E-02** — Dado outro bar, com a página `/tv` aberta em Chromium com o player falso, a comanda 12 tocando e pedidos da 3, da 7 e da 9 esperando nessa ordem, quando a 12 curte o da 9 e não curte o da 3, então "A seguir" passa a mostrar a da 9, com o ícone e "+1", a da 7, sem ícone nem saldo, e a da 3, com o ícone e "−1", nessa ordem e sem recarregar a página.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade além do axe do E2E-01.

**Dublês e dados de teste:** nenhum módulo falso; bar, limite, equipe e catálogo por `RunAdminAsync` (`venue`, `staff` e `import-catalog --file -`), pedidos por `IQueueModule.AddAsync` e bloqueio por `IComandaBlocks`. O bar tem comandas 1–300. Chamadas simultâneas usam um escopo de DI cada uma. Os textos das páginas são comparados depois de `WebUtility.HtmlDecode`, com `AllowAutoRedirect` desligado. Nos E2E cada caso cria o próprio bar e importa músicas com títulos só dele, porque o catálogo é um só para todos os bares; não há playlist da casa, para a música da comanda 12 ser a primeira; cada comanda entra pela tela, num contexto de navegador próprio; no E2E-01 a TV é o `TestTv`; as miniaturas de `i.ytimg.com` são respondidas pelo Playwright com uma imagem local.

**Ambiente de execução:** local com Docker e CI; os E2E rodam em Chromium.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** duas migrations aditivas: a tabela de votos no módulo Queue e uma coluna com padrão 5 no módulo Venues.
- **Compatibilidade:** os membros novos são acréscimos. A regra "no máximo uma música de cada outra comanda enquanto uma espera" (SPEC-0018:INV-03) continua valendo sem votos; com votos, o máximo é duas.
- **Observabilidade:** cada saída por votos gera uma linha de log com o bar, o pedido e o saldo, sem dizer quem votou.
- **Rollback:** reverter o merge depois da virada, porque a versão anterior não conhece o motivo `VotedOut`; as migrations aditivas podem ficar. Para desligar só a saída: `--votes-to-remove 0`.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: ordem com votos, sem banco**
- [x] CH-01: pôr a tag `SPEC-0019:CH-01` no teste que já existe e vê-lo passar antes da mudança
- [x] Red: UT-01 com a tag `SPEC-0019:<ID>`, falhando porque a ordem ignora os votos (o exemplo 4 já passa: nele o voto não muda a ordem). UT-02 a UT-04 entram junto, como guardas: já passam com a ordem de hoje e têm de continuar passando com a nova
- [x] Green: a volta e o saldo na função da ordem
- [x] Refactor e validação (G2/G3)

**Fase 2: limite por bar**
- [x] Red: IT-07 falhando porque a opção não existe
- [x] Green: `VenueRules.VotesToRemove`, a coluna nova e a opção do comando `venue`
- [x] Refactor e validação (G2/G3)

**Fase 3: votar, sair e bloquear**
- [x] Red: IT-01 a IT-06 falhando pelo motivo certo
- [x] Green: `VoteAsync`, `ListVotesAsync`, `ListVotesAgainstAsync`, `Score`, `VotedOut`, votos apagados no bloqueio, na limpeza e no `ForgetAsync`, e os dublês
- [x] Refactor e validação (G2/G3)

**Fase 4: celular, TV e painel**
- [x] Red: UT-05, IT-08 e IT-09 falhando pelo motivo certo
- [x] Green: botões e saldo na Fila, a rota do voto, a frase em `/privacidade`, `score` na resposta à TV e na `view`, o saldo na TV e no painel, e quem votou contra no painel
- [x] Refactor e validação (G2/G3)

**Fase 5: jornada**
- [x] Red: E2E-01 e E2E-02, falhando no primeiro passo que falta
- [x] Green: ajustes de foco, contraste e largura até as duas passarem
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 8/14: unit_venues exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_queue exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 41s 679ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 968ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 18 aviso(s)) — 1e607b5 | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:53.58); suítes afetadas 9/14: unit_venues exit 0 (duration: 2s 586ms); unit_queue exit 0 (duration: 12s 237ms); unit_playback exit 0 (duration: 2s 461ms); web exit 0 (duration: 12s 237ms); it_produto exit 0 (duration: 4s 783ms); harness exit 0 (duration: 1m 56s 994ms); e2e exit 0 (duration: 7m 17s 125ms); arquitetura exit 0 (duration: 4s 090ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 17 aviso(s)); lint exit 0 () — 302dd18 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 045ms) — 302dd18 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em c716521 e efbf09d (ACH-01 corrigido em 528f2d3; ACH-02 é emenda do plano de rollback; ACH-03 minor) — 302dd18 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:56.87); test exit 0 (duration: 7m 30s 885ms); test_integration exit 0 (duration: 6m 48s 193ms); test_e2e exit 0 (duration: 7m 10s 041ms); arch_test exit 0 (duration: 3s 671ms); security_scan exit 0 ([90m1:30PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 144a91d | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — efbcdad (árvore suja) | 2026-12-27 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T15:37:59Z | review | minor | consulta-sem-indice | ListVotesAgainstHandler: a consulta dos 5 últimos que saíram não diz FinishedAt != null, e o índice parcial não serve: varre a tabela a cada 3 s por painel (1,5 ms com 9.150 pedidos; 0,08 ms com a condição) |  |  |  |
| ACH-02 | 2026-12-27T15:37:59Z | review | minor | rollback-incompleto | Seção 8: voltar à versão anterior depois da virada não basta. Ela não conhece o motivo VotedOut, e a tela Minhas e o resumo daquela noite falhariam por até 30 dias. O plano precisa mandar trocar VotedOut por Removed no banco ao reverter |  |  |  |
| ACH-03 | 2026-12-27T16:05:47Z | review | minor | teste-incompleto | VotedOutLogTests confere bar, pedido e a falta de quem votou, mas não o saldo que a seção 8 pede na linha. O código escreve o saldo certo |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Cada comanda pode curtir ou não curtir as músicas das outras que esperam, com um voto por música. O voto muda a ordem entre as comandas que ainda não tocaram na rodada e não fura a vez de ninguém; sem votos, a ordem é a de antes. O voto contra que deixa o saldo em −5 tira a música da fila; o bar muda o número ou desliga com `juker admin venue --votes-to-remove 0..50`. O saldo aparece no celular, na TV e no painel. Só o painel mostra quem votou contra e o que saiu pelos votos. `juker admin forget` apaga também os votos que a comanda deu, e `/privacidade` avisa que eles ficam guardados.

### Como foi feito
Testes em `eb31ade`, `1e607b5`, `128fdf4` e `efbf09d`; esqueleto em `01d48da`; código em `6908d39`, `66e8c3b`, `ad33cc4`, `f474e22`, `c716521` e `528f2d3`.

- A ordem é regra pura em `Domain/FairOrder.cs`, refeita a cada leitura. Posição, espera e começo da música usam a mesma lista.
- Voto, saída e bloqueio usam a vez única por bar que a fila já tinha, cada um numa gravação só.
- Duas migrations que só acrescentam: a coluna `VotesToRemove`, com padrão 5, e a tabela `queue.votes`, apagada junto com o pedido.
- Cliente e TV recebem só o saldo e o voto da própria comanda. O log da saída não diz quem votou.
- Consultas por atualização, medidas pelo Implementer: 23 no celular (2 novas), 23 no painel (5 novas) e 12 na TV (nenhuma nova). Nenhuma é feita por pedido.
- A posição de "Saíram pelos votos" no painel é medida na jornada da equipe (`AdminNightTests`), com a tag `SPEC-0019:E2E-01`, porque só um navegador mede posição.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | É a mesma de antes desta spec (guarda: passa antes da mudança). O teste já existe e ganha também a tag `SPEC-0019:CH-01` | PASS | `FairOrderTests.cs`; CI 52137908849 do PR 50 |
| UT-01 | A lista de comandas e horas é a de "Ordem certa" | PASS | `FairOrderTests.cs`; CI 52137908849 do PR 50 |
| UT-02 | As duas listas são iguais (guarda: passa antes da mudança) | PASS | `FairOrderPropertyTests.cs`; CI 52137908849 do PR 50 |
| UT-03 | A comanda que começa só é a mesma do começo anterior se nenhuma outra esperava; e, para cada comanda que espera, nenhuma outra começou mais de 2 músicas desde a… | PASS | `FairOrderPropertyTests.cs`; CI 52137908849 do PR 50 |
| UT-04 | Os começos seguem a lista calculada no início (guarda: passa antes da mudança) | PASS | `FairOrderPropertyTests.cs`; CI 52137908849 do PR 50 |
| UT-05 | Os saldos são "+3", "0" e "−2", com "Votos: " antes, só para leitor de tela; os dois botões têm o nome com o título, o `aria-pressed` e o `valor` da seção 6; e nos… | PASS | `VotesTests.cs`, `VoteTests.cs`; CI 52137908849 do PR 50 |
| IT-01 | `Next` é 9, 7 e 12, com saldos 1, 0 e 0, e o `WaitAhead` do pedido da 7 passa a ser a duração da música da 9. Quando o segundo aparelho da 12 vota −1 no mesmo pedido,… | PASS | `FakeQueueVotesTests.cs`, `VoteTests.cs`; CI 52137908849 do PR 50 |
| IT-02 | Volta o código, o tipo e o texto de cada caso da tabela "Votar" e o saldo continua 0; quando a comanda 3 vota 1, então o saldo é 1. A 3 recebe `REQUEST_NOT_FOUND`… | PASS | `FakeQueueVotesTests.cs`, `VoteTests.cs`; CI 52137908849 do PR 50 |
| IT-03 | B ainda espera, com −4. Quando a 12 vota −1, então a fila é A e C, `ListFinishedAsync` da 7 traz B como `VotedOut` e `ListVotesAsync` da 12 volta vazia; a 7 pede B de… | PASS | `FakeQueueVotesTests.cs`, `VotedOutLogTests.cs`, `VotedOutTests.cs`; CI 52137908849 do PR 50 |
| IT-04 | O da 7 fica com −1, o da 5 fica com −5 e continua esperando, e `ListVotesAsync` da 9 volta vazia. Quando ela é desbloqueada, então os saldos não mudam e um novo 1… | PASS | `FakeQueueVotesTests.cs`, `BlockedVotesTests.cs`; CI 52137908849 do PR 50 |
| IT-05 | Cinco votos dão certo, cinco recebem `NOT_WAITING`, nenhuma chamada lança exceção e o pedido aparece uma vez só no que acabou da 7. Quando dez aparelhos da comanda 9… | PASS | `VoteTogetherTests.cs`, `VotedOutLogTests.cs`; CI 52137908849 do PR 50 |
| IT-06 | Os votos do primeiro não existem mais no banco e os do segundo continuam. Quando `ForgetAsync` apaga a comanda 9 na noite do segundo, então some do banco só o voto… | PASS | `FakeQueueVotesTests.cs`, `VoteCleanupTests.cs`; CI 52137908849 do PR 50 |
| IT-07 | A última linha das regras é "Votos contra que tiram a música da fila: 5" e `GetRulesAsync` traz 5. Com `--votes-to-remove 0` e `50`, as duas mudam, com "0… | PASS | `VotesToRemoveOptionTests.cs`; CI 52137908849 do PR 50 |
| IT-08 | `next` traz os três nessa ordem com `score` 2, 0 e −1, e nada na resposta diz quem votou. Entregue ao `core.js` no Jint, como no `SPEC-0045:IT-01`, ela vira uma… | PASS | `TvScoreTests.cs`; CI 52137908849 do PR 50 |
| IT-09 | Recebe 303 `/b/rock/fila#pedido-{id}` e a Fila dela mostra "−1" com "Não curtir" apertado; na Fila e no trecho da comanda 3 o saldo também é "−1", nenhum botão está… | PASS | `VoteTests.cs`; CI 52137908849 do PR 50 |
| E2E-01 | A da 9 passa para a posição 1, com "+1" e o botão apertado. Quando 9, 3, 4, 5 e 12 tocam em "Não curtir" na música da 7, então ela some da fila da 12, e o celular da… | PASS | `AdminNightTests.cs`, `VoteTests.cs`; CI 52137908849 do PR 50 |
| E2E-02 | "A seguir" passa a mostrar a da 9, com "Votos: +1", a da 7, sem a palavra "Votos", e a da 3, com "Votos: −1", nessa ordem e sem recarregar a página | PASS | `ScoreTests.cs`; CI 52137908849 do PR 50 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — a ordem confere com uma segunda versão das seis regras em 20.000 noites geradas (sonda da revisão); 40 rodadas de voto contra início, retirada e bloqueio sem estado misturado; 150 pedidos com 10 votos cada em 1 ms; botões com 44x44 px ou mais, sem rolagem lateral de 320 a 430 px e axe sem violação (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Completar o plano de volta à versão anterior, numa emenda a aprovar: ao reverter, trocar `VotedOut` por `Removed` no banco (ACH-02). Na TV, o saldo divide a linha com o artista, que fica cortado com reticências: a pessoa decide na demonstração se quer mudar. A jornada em iPhone (WebKit) não roda nesta máquina. O teste do log da saída não confere o saldo escrito na linha (ACH-03).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 50, com merge commit.

### Pendências
Completar o plano de volta à versão anterior, numa emenda a aprovar: ao reverter, trocar `VotedOut` por `Removed` no banco (ACH-02). Na TV, o saldo divide a linha com o artista, que fica cortado com reticências: a pessoa decide na demonstração se quer mudar. A jornada em iPhone (WebKit) não roda nesta máquina. O teste do log da saída não confere o saldo escrito na linha (ACH-03).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | O voto age dentro da volta da noite, sem furar a vez; entram VoteAsync, ListVotesAsync, Score, VotedOut e --votes-to-remove (0 desliga); a equipe vê quem votou contra; saem o PUT da API, os eventos e o tempo real; votar é um formulário da página da fila | A regra da fila mudou e as telas viraram páginas do servidor | SPEC-0040 | thomas, 2026-12-24 |
| texto | 2026-12-29 | Na TV, "A seguir" mostra os votos com um ícone de polegar e "+4", sem a palavra "Votos"; celular e painel não mudam | "Votos: +4" cortava o nome do artista (SPEC-0049) | SPEC-0049 | thomas, 2026-12-29 |
