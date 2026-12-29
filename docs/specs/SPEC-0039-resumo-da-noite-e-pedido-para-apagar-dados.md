---
id: SPEC-0039
title: Resumo da noite e pedido para apagar dados
tier: full
type: feature
user_facing: true
security: [acesso, dados-usuario]
status: implemented
created: 2026-12-24
parent: SPEC-0037
depends_on: [SPEC-0038]
consumes_contract: []
contract_version: 1
touches: [src/Modules/Queue/Juker.Modules.Queue/**, src/Modules/Queue/Juker.Modules.Queue.Contracts/**, tests/Juker.Modules.Queue.UnitTests/**, tests/Juker.IntegrationTests/Queue/**, src/Modules/Sessions/Juker.Modules.Sessions/**, src/Modules/Sessions/Juker.Modules.Sessions.Contracts/**, tests/Juker.IntegrationTests/Sessions/**, src/Modules/Catalog/Juker.Modules.Catalog/**, src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**, tests/Juker.IntegrationTests/Catalog/**, src/Web/Juker.Web/Admin/**, src/Web/Juker.Web/wwwroot/css/admin.css, tests/Juker.Web.UnitTests/Admin/**, tests/Juker.IntegrationTests/Web/Admin/**, tests/Juker.E2ETests/Admin/**, tests/Juker.E2ETests/Pages/Admin/**, src/Web/Juker.Web/Guest/**, tests/Juker.IntegrationTests/Web/Guest/**, docs/piloto.md, tests/Juker.Fakes/FakeQueue.cs, tests/Juker.Fakes/FakeSessions.cs, tests/Juker.Fakes/FakeCatalog.cs, tests/Juker.IntegrationTests/Playback/ObservedQueue.cs, tests/Juker.IntegrationTests/Playback/FlakyCatalog.cs, tests/Juker.IntegrationTests/Contracts/ModuleFakesTests.cs]
adrs: [ADR-0020, ADR-0023]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:738d8bd3823c2f2ebbf8dbecd29969c4e9c8834b4d86877ed7afdf8c391abe06;emendas=1
---

# SPEC-0039 — Resumo da noite e pedido para apagar dados

## 1. Visão Geral
Depois da festa, o dono abre o painel e vê como foi a noite: quantas comandas entraram e quantas pediram, o que tocou, quanto tempo a casa ficou sem música, as mais pedidas e o que os clientes procuraram e não acharam. Dá para voltar até 30 noites, e nada ali mostra o que uma comanda pediu. Se um cliente pedir, quem instalou o Juker apaga o que a comanda dele deixou numa noite.

## 2. Motivação & Escopo
**Motivação:** o dono precisa saber se a jukebox está sendo usada e o que melhorar. "Procuraram e não acharam" diz quais músicas pôr no catálogo; o silêncio e a música parada no meio dizem se a TV ou a internet falharam. E `/privacidade` ensina o cliente a pedir para apagar os dados dele, mas hoje não há como atender.

**Objetivos (dentro do escopo):**
- Página "Resumo da noite" no painel, para a noite atual e as 29 anteriores.
- Contagem das buscas sem resultado, por texto e por noite, com uma frase sobre ela em `/privacidade`.
- Comando `juker admin forget`, que apaga o que uma comanda deixou numa noite que já acabou.

**Não-objetivos (fora do escopo):**
- Gráfico, comparação entre noites, exportação e envio por e-mail.
- Comando que mostre o resumo: quem instala abre o painel.
- Mostrar o que uma comanda ou um aparelho pediu ou procurou.
- Alertas durante a noite: a situação da TV já aparece em "Agora" (SPEC-0023).

## 3. Dependências
- **Implementações necessárias:** SPEC-0038 (última mudança no módulo Catalog antes desta). Por ela chegam a fila (SPEC-0018), as entradas (SPEC-0013), a busca (SPEC-0015), o painel (SPEC-0023), as telas do cliente (SPEC-0024), os comandos (SPEC-0034) e o guia do bar (SPEC-0035).
- **Contratos consumidos:** N/A — tudo o que esta spec usa vem de specs já implementadas.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. A fila já guarda por 30 dias o começo, o fim e o motivo de cada música, e o módulo Sessions guarda as entradas. A busca sem resultado só existe como linha de log.

**Decisão:** cada módulo conta o que é seu, numa leitura nova do próprio contrato; a página só junta (ADR-0023). Os números saem na hora, dos dados da noite. A única tabela nova é a das buscas sem resultado, no Catalog. O comando `forget` mora no módulo Queue: apaga o que é da fila e pede ao módulo Sessions que apague as entradas.

**Justificativa:** contar na leitura não cria um segundo registro da noite, que poderia discordar da fila.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** gravar os totais a cada noite (mais uma tarefa que pode falhar); guardar a comanda junto do texto procurado (dado de cliente sem uso); gráfico (onze números e duas listas cabem numa tela de celular).

**ADRs:** ADR-0020 (telas) e ADR-0023 (chamada direta entre módulos).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — uma noite tem algumas centenas de pedidos, e a página abre poucas vezes por dia.
- **Segurança:** só a equipe do bar vê o resumo, e o bar vem sempre da sessão — IT-06. `forget` só mexe na comanda, na noite e no bar pedidos — IT-07.
- **Privacidade e dados pessoais:** nenhum número de comanda nem código de aparelho sai nos tipos ou na página do resumo — UT-06 e IT-06. O texto procurado é guardado sem quem procurou e some em 30 dias — IT-04 e IT-05; `/privacidade` avisa — IT-08. O que uma comanda deixou pode ser apagado a pedido — IT-07.
- **Disponibilidade e resiliência:** buscas ao mesmo tempo contam certo — IT-04.
- **Acessibilidade (UI):** WCAG 2.2 AA em 390×844; cada número ligado ao seu nome — UT-05 e E2E-01.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** a página `/admin/noite`, feita de três leituras novas (da fila, das entradas e da busca), e o comando `juker admin forget`.
Todo número é de um bar e de uma noite, que vai de uma virada à outra (06:00, no padrão); dá para ver a noite atual e as 29 anteriores.
No resumo só saem totais, títulos de música e textos de busca: nada diz o que uma comanda pediu ou procurou.
A busca do catálogo que não acha nada passa a ser contada por texto e por noite, e `/privacidade` ganha uma frase sobre isso.
`forget` apaga os pedidos, o bloqueio e as entradas de uma comanda numa noite que já acabou.

```csharp
// Juker.Modules.Queue.Contracts: o que se pediu e o que tocou numa noite do bar
public sealed record NightSummary
{
    public required DateOnly Night { get; init; }
    public required DateOnly FirstNight { get; init; }    // a mais antiga que dá para ver
    public required DateOnly LastNight { get; init; }     // a atual
    public required int ComandasRequesting { get; init; }
    public required int Requests { get; init; }
    public required int Played { get; init; }
    public required int Skipped { get; init; }
    public required int RemovedByVenue { get; init; }
    public required int Failed { get; init; }
    public required int HouseSongs { get; init; }
    public required TimeSpan LongestSilence { get; init; }    // zero quando não houve
    public required TimeSpan TotalSilence { get; init; }
    public required TimeSpan StalledTime { get; init; }    // o tempo a mais das músicas que pararam no meio
    public required IReadOnlyList<RequestedSong> TopSongs { get; init; }
}
public sealed record RequestedSong(string Title, string Artist, int Requests);
// IQueueModule ganha; night nulo é a noite em que o resumo abre. Noite sem nada, ou fora da faixa: tudo zero.
Task<NightSummary> GetNightSummaryAsync(VenueId venue, DateOnly? night, CancellationToken cancellationToken);
// Apaga os pedidos e o bloqueio da comanda naquela noite; devolve quantos pedidos apagou.
Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken);
// ISessionsModule ganha; ForgetAsync apaga as entradas da comanda naquela noite e devolve quantas.
Task<int> CountComandasAsync(VenueId venue, DateOnly night, CancellationToken cancellationToken);
Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken);
// Juker.Modules.Catalog.Contracts; ICatalogModule ganha a leitura
public sealed record SearchMiss(string Text, int Times);
Task<IReadOnlyList<SearchMiss>> ListSearchMissesAsync(VenueId venue, DateOnly night, int limit, CancellationToken cancellationToken);
```

**O que cada linha conta**

| Linha | Conta | Não conta |
|---|---|---|
| "Comandas que entraram" | números diferentes com pelo menos uma entrada aceita na noite; quem corrigiu o número conta nos dois | segundo aparelho e nova entrada da mesma comanda. Sair ou recomeçar a fila não desconta |
| "Comandas que pediram" | números diferentes com pelo menos um pedido aceito, e a parte das que entraram: "2 (67% das que entraram)" | música da casa |
| "Pedidos" | todo pedido aceito de comanda, também o que ela mesma tirou, o que ainda espera e o que a virada apagou da fila | pedido recusado, toque repetido que devolve o mesmo pedido, música da casa |
| "Tocadas", "Puladas", "Tiradas pelo bar" e "Falharam" | pedidos de comanda que acabaram como `Played`, `Skipped`, `Removed` e `Failed` | música da casa, a que toca agora e o que a própria comanda tirou; por isso a soma pode ser menor que "Pedidos" |
| "Da casa" | músicas da casa que acabaram como `Played` ou `Skipped` | a que falhou e a que toca agora |
| "Maior silêncio" e "Silêncio no total" | o maior intervalo sem música e a soma deles | ver "Silêncio" |
| "Música parada no meio" | a soma do tempo a mais das músicas que demoraram além da própria duração | ver "Música parada no meio" |
| "Mais pedidas" | até 10 músicas, com quantos pedidos cada uma teve, contados como em "Pedidos" | música da casa |
| "Procuraram e não acharam" | até 10 textos, com quantas vezes cada um foi buscado sem achar nada | texto sem palavra, como `a` e `!!`, e busca que achou algo |

- **De que noite é:** o pedido, a entrada e a busca são da noite da hora em que foram feitos; a música da casa, da hora em que começou. Quem começa às 05:58 e acaba às 06:02 fica na noite em que começou.
- **Porcentagem:** número inteiro, com meio para cima (1 de 8 é 13%) e no máximo 100%. Se ninguém entrou, sai só o número.
- **Silêncio:** entram as músicas da noite, de comanda ou da casa, que soaram: `Played`, `Skipped` e a que toca agora. Em ordem de começo, o intervalo vai do fim de uma ao começo da seguinte. Só conta o que passa de 10 s, e conta inteiro. A que falhou não soou: o tempo dela fica dentro do intervalo. Não contam o tempo antes da primeira e depois da última, nem o tempo em que uma música ficou parada no meio, que tem linha própria.
- **Música parada no meio:** é o fim − o começo − a duração de cada música `Played` ou `Skipped`, de comanda ou da casa, que começou e acabou na mesma noite. Só entra na soma o que passa de 10 s, e entra inteiro: a de 4 min que levou 42 min dá 38 min. A que só acabou em outra noite fica de fora: a TV foi desligada com ela no meio.
- **Tempo escrito:** menos de 1 min em s ("45 s"); menos de 1 h em min e s ("2 min 40 s"); daí em diante em h e min ("1 h 5 min"). Parte zerada não aparece ("3 min", "1 h"), e a sobra é cortada, não arredondada. Zero é "Nenhum".
- **Mais pedidas:** a mesma música é o mesmo `MediaId`. Mais pedidos primeiro; no empate, a que foi pedida primeiro na noite. Título e artista são os do pedido mais novo.
- **Procuraram e não acharam:** o texto é o que a busca usa, sem acento, maiúscula nem pontuação, cortado em 80 letras; na busca só de karaokê, ganha " karaoke" no fim, se não tiver a palavra. Conta 1 cada vez que sai a linha de log "busca sem resultado", que continua. Mais vezes primeiro; no empate, ordem alfabética. Cada bar guarda até 1.000 textos diferentes por noite; passando disso, só os que já existem continuam contando. A limpeza diária apaga os textos das noites de mais de 30 dias atrás.
- **Noite em que abre:** entre a hora da virada e as 12:00 do bar, a que acabou; no resto do dia, a atual. Às 02:00, com o bar aberto, é a atual.

**Exemplo:** noite de 2030-01-01 no bar `rock`, playlist da casa com "Garçom" e "Sozinho".

| Hora | O que aconteceu | Entra em |
|---|---|---|
| 19:50:00 | entram a comanda 12, a 7, com dois aparelhos, e a 30 | comandas que entraram: 3 |
| 19:55:00 | buscas sem resultado: "Legião Urbana", "legiao urbana!" e, só karaokê, "Raça Negra" | "legiao urbana" 2 vezes, "raca negra karaoke" 1 vez |
| 20:00:00 a 20:04:00 | "Garçom", da casa, toca até o fim | da casa |
| 20:01:00 | a 12 pede "Evidências", e o bar tira às 20:01:20 | pedidos, tiradas pelo bar |
| 20:01:30, 20:02:00 e 20:02:30 | a 12 pede "Boate Azul"; a 7 pede "Evidências" e "Fio de Cabelo" | 3 pedidos |
| 20:03:00 | a 12 pede "Telefone Mudo", e ela mesma tira às 20:03:20 | só pedidos |
| 20:04:05 a 20:08:45 | "Boate Azul" toca até o fim | tocadas; 5 s de intervalo não contam |
| 20:09:00 a 20:10:00 | "Evidências" é pulada | puladas; 15 s de silêncio |
| 20:10:02 a 20:10:14 | "Fio de Cabelo" falha | falharam |
| 20:12:40 a 20:16:40 | "Sozinho", da casa, toca até o fim; às 20:13:00 a 7 pede "Pense em Mim" | da casa, pedidos; 2 min 40 s de silêncio, desde as 20:10:00 |
| 20:16:50 a 20:20:00 | "Pense em Mim" toca até o fim | tocadas; 10 s exatos não contam |

São 6 pedidos: 2 tocadas, 1 pulada, 1 tirada pelo bar, 1 que falhou e 1 que a comanda tirou. Pediram 2 das 3 comandas: 66,7%, que vira 67%. O silêncio soma 15 s + 2 min 40 s = 2 min 55 s. As que tocaram até o fim levaram a própria duração: nenhuma parou no meio.

**Página:** `GET /admin/noite?data=AAAA-MM-DD`, política `Staff`. Sem `data`, a noite em que o resumo abre. `data` em outro formato ou fora da faixa → 303 `/admin/noite`. O link "Resumo da noite" fica no alto de "Agora", ao lado de "Sair".
- De cima para baixo: título "Resumo da noite"; a data, como "terça-feira, 01/01/2030"; os links "Noite anterior", "Noite seguinte" e "Voltar para Agora"; as linhas; as duas listas. "Noite anterior" não aparece na noite mais antiga, nem "Noite seguinte" na atual.
- Linhas da noite de exemplo, na ordem: "Comandas que entraram" 3; "Comandas que pediram" 2 (67% das que entraram); "Pedidos" 6; "Tocadas" 2; "Puladas" 1; "Tiradas pelo bar" 1; "Falharam" 1; "Da casa" 2; "Maior silêncio" 2 min 40 s; "Silêncio no total" 2 min 55 s; "Música parada no meio" Nenhum.
- "Mais pedidas" do exemplo: 1. Evidências, Chitãozinho & Xororó, 2 pedidos; 2. Boate Azul, Bruno & Marrone, 1 pedido; 3. Fio de Cabelo, Chitãozinho & Xororó, 1 pedido; 4. Telefone Mudo, Trio Parada Dura, 1 pedido; 5. Pense em Mim, Leandro & Leonardo, 1 pedido.
- "Procuraram e não acharam" do exemplo: 1. legiao urbana, 2 vezes; 2. raca negra karaoke, 1 vez.
- Abaixo de "Silêncio no total": "Conta o tempo entre uma música e a seguinte, quando passa de 10 segundos." Abaixo de "Música parada no meio": "Pausa, propaganda, internet ou Juker fora do ar."
- Listas vazias: "Nenhum pedido nesta noite." e "Nenhuma busca sem resultado nesta noite."

**Comando:** `juker admin forget --venue rock --date AAAA-MM-DD --comanda 12`, com as três opções obrigatórias. Apaga os pedidos, o bloqueio e as entradas daquela comanda, naquela noite e naquele bar, e mais nada.
- Saída 0: "Apagado: 3 pedidos e 1 entrada da comanda 12 em 01/01/2030." Sem pedido nem entrada: "Nada guardado da comanda 12 em 01/01/2030." Só o número 1 pede singular. O bloqueio sai junto e não entra na conta.
- Saída 1, com o texto no stderr, nada no stdout e nada apagado: bar que não existe, "Não achei esse bar."; data que não existe ou em outro formato, "Data inválida: use AAAA-MM-DD."; noite atual ou futura, "Essa noite ainda não acabou."; `--comanda` que não é número, "Comanda inválida."
- O resumo daquela noite passa a sair sem a comanda: onde as músicas dela tocaram, aparece silêncio.
- A ligação da comanda com as buscas no YouTube já some sozinha até um dia depois da noite (SPEC-0014).

**Aviso de privacidade:** em `/privacidade`, "O que guardamos" ganha no fim: "Guardamos também, sem saber de quem, as buscas que não acharam nada."

**Design:** tokens e componentes da SPEC-0007, em `AdminLayout`. Números grandes em lista de nome e valor: uma coluna em 390 px, duas em 1280 px, sem rolagem lateral.

**Arquivos/módulos afetados:** ver `touches`. `FakeQueue`, `FakeSessions` e `FakeCatalog` ganham os membros novos. A porcentagem e o tempo escrito são formatados em `Juker.Web`, junto da página. `docs/piloto.md` ganha, em "Para quem cuida do servidor", a linha `docker compose exec -T juker dotnet Juker.Host.dll admin forget --venue rock --date AAAA-MM-DD --comanda 12`, com dois avisos: a data é a do dia em que a noite começou, e nas cópias de segurança os dados somem em até 30 dias.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Noite com movimento | a noite de exemplo | os números do exemplo, no contrato e na página | IT-01, IT-06, E2E-01 |
| Música que toca agora | exemplo lido às 20:17:00 | ainda não está em "Tocadas", e o silêncio antes dela já conta | UT-01, IT-01 |
| Virada no meio da música | da casa, das 05:58 às 06:02; a seguinte às 06:05 | cada uma na noite em que começou; o intervalo entre as duas não conta | IT-02 |
| Mais de 10 músicas | 11 pedidas uma vez | as 10 pedidas primeiro | IT-02 |
| Contar as entradas | dois aparelhos, saída e volta, número corrigido, recomeço da fila | cada número conta uma vez | IT-03 |
| Porcentagem | 2 de 3; 1 de 8; 3 de 3; ninguém entrou | 67%; 13%; 100%; só o número | UT-04 |
| Silêncio | tabela do UT-01 | intervalos acima de 10 s, inteiros | UT-01, UT-02 |
| Música parada no meio | 4 min que levaram 42 min; 10 s a mais; acabou depois da virada | 38 min; não conta; não conta | UT-01, IT-02, UT-05 |
| Tempo escrito | tabela do UT-04 | textos do UT-04; "Nenhum" | UT-04 |
| Busca sem resultado | mesmo texto com acento e caixa diferentes; só karaokê | soma no mesmo texto; ganha " karaoke" | IT-04 |
| Busca que não conta | `z`; `!!`; busca que achou | nada é contado, e a resposta da busca é a mesma | CH-01, IT-04 |
| Buscas ao mesmo tempo | 40 iguais | 40 vezes | IT-04 |
| Limpeza | textos de 31 e de 29 noites atrás | somem; ficam | IT-05 |
| Noite em que abre | 05:59, 06:00, 11:59 e 12:00 | a atual, a que acabou, a que acabou, a atual | UT-03, IT-06 |
| Escolher a noite | a mais antiga; a atual; 30 noites atrás; amanhã; `ontem` | abre sem "Noite anterior"; abre sem "Noite seguinte"; 303 nas outras três | UT-05, IT-06 |
| Noite vazia | nada aconteceu | zeros, "Nenhum" e os textos de lista vazia | UT-05, IT-06 |
| Apagar a pedido | comanda 12 da noite de exemplo; a mesma de novo | "Apagado: 3 pedidos e 1 entrada da comanda 12 em 01/01/2030."; "Nada guardado da comanda 12 em 01/01/2030." | IT-07 |
| Apagar recusado | bar `nada`; `--date 01/01/2030`; a noite atual | o texto de cada caso no stderr, saída 1 e nada apagado | IT-07 |
| Aviso de privacidade | `/privacidade` | traz a frase nova, inteira | IT-08 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | abrir `/admin/noite` sem sessão e com a sessão de uma comanda | 303 `/admin/entrar`; com a sessão da equipe, 200 | v5.0.0-8.2.1 | IT-06 |
| AB-02 | acesso | Ana, do `rock`, manda `venue=samba` e `slug=samba` no endereço | vê os números do `rock`; Bia, do `samba`, vê os do `samba` | v5.0.0-8.2.2 | IT-06 |
| AB-03 | dados-usuario | a equipe tenta descobrir o que a comanda 12 pediu ou procurou | nenhum tipo nem página do resumo traz comanda ou aparelho; os totais aparecem | regra do produto | UT-06, IT-06 |
| AB-04 | dados-usuario | música com o título `<script>alert(1)</script>` entre as mais pedidas | aparece como texto | v5.0.0-1.2.1 | UT-05 |
| AB-05 | dados-usuario | um cliente busca 1.001 textos inventados para encher o banco | 1.000 ficam; o que já existia continua contando | v5.0.0-2.4.1 | IT-04 |
| AB-06 | dados-usuario | procurar no banco um texto buscado há mais de 30 noites | já foi apagado; o de 29 noites ainda existe | regra do produto | IT-05 |
| AB-07 | dados-usuario | apagar a comanda 12 do `rock` leva junto dados de outra comanda, noite ou bar | só sai o que a 12 deixou naquela noite no `rock`; o resto continua | regra do produto | IT-07 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | o maior silêncio nunca passa do total; o total mais o tempo das músicas que soaram nunca passa do começo da primeira ao fim da última; tirar as que falharam não muda nenhum dos dois | regra de negócio: silêncio é só tempo sem música | noites de 0 a 50 músicas, uma depois da outra, com intervalos de 0 a 30 min (10 s e 10,001 s entre eles) e todos os modos de acabar | UT-02 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- **CH-01** — Dado "Evidências" no catálogo, quando `SearchAsync` recebe "evidencias", "zzzz" e "z", então devolve a música, vazio e vazio, e o "zzzz" ainda gera a linha de log "busca sem resultado" (guarda: passa antes da mudança).

### 7.2 Testes Unitários
- **UT-01** — Dado as músicas do exemplo; duas com 10 s entre elas; duas com 10,001 s; uma falha entre duas que soaram; uma música com uma falha antes e outra depois; uma só; nenhuma; e uma que toca agora 20 s depois da anterior, quando o silêncio é calculado, então maior e total são: 2 min 40 s e 2 min 55 s; zero; 10,001 s nos dois; o intervalo inteiro entre as que soaram; zero; zero; zero; e 20 s nos dois. Dado músicas de 4 min, quando o tempo parado é somado, então a que levou 42 min dá 38 min; a de 4 min 10 s, zero; a de 4 min 10,001 s, 10,001 s; a pulada aos 20 min, 16 min; a primeira e essa na mesma noite, 54 min; e dão zero a pulada com 1 min, a que falhou aos 42 min, a que toca há 42 min e a que foi das 05:50 às 06:32.
- **UT-02** — Dado noites geradas pelo CsCheck, quando o silêncio é calculado, então INV-01 vale em todas.
- **UT-03** — Dado a virada às 06:00, quando a noite em que o resumo abre é calculada em 2030-01-02 às 05:59, 06:00, 11:59, 12:00 e 23:00, então são 01, 01, 01, 02 e 02 de janeiro; com a virada às 00:00, às 00:00 e às 12:00 são 01 e 02; e a primeira noite é sempre 29 dias antes da atual.
- **UT-04** — Dado 2 de 3, 1 de 8, 3 de 3, 0 de 3 e 0 de 0 comandas, e os tempos 0, 45 s, 60 s, 160,9 s, 3.605 s e 3.900 s, quando são escritos, então dão "2 (67% das que entraram)", "1 (13% das que entraram)", "3 (100% das que entraram)", "0 (0% das que entraram)" e "0"; e "Nenhum", "45 s", "1 min", "2 min 40 s", "1 h" e "1 h 5 min".
- **UT-05** — Dado a página no bUnit com os números do exemplo, uma noite vazia, a mais antiga, a atual e uma música com `<script>alert(1)</script>` no título, quando é desenhada, então mostra as linhas do exemplo com "2 pedidos", "1 pedido", "2 vezes" e "1 vez", e "Pausa, propaganda, internet ou Juker fora do ar." abaixo de "Música parada no meio"; os zeros, "Nenhum" e os dois textos de lista vazia; esconde "Noite anterior" e "Noite seguinte" nas pontas; e o título aparece como texto.
- **UT-06** — Dado `NightSummary`, `RequestedSong` e `SearchMiss`, quando as propriedades são listadas, então nenhuma se chama `Comanda` ou `DeviceId`, nem é do tipo `QueueItem`, `FinishedItem` ou `GuestIdentity`.

### 7.3 Testes de Integração
- **IT-01** — Dado a noite de exemplo refeita na ordem das horas, com `EnterAsync`, `SearchAsync`, `AddAsync`, `RemoveAsync`, `RemoveOwnAsync`, `StartAsync` e `FinishAsync`, quando os três contratos são lidos às 20:17:00, com "Pense em Mim" tocando, então `Played` é 1 e os silêncios já são os do exemplo; lidos às 20:20:00, dão todos os números, as músicas e os textos do exemplo.
- **IT-02** — Dado uma música da casa das 05:58 às 06:02 de 2030-01-02, outra das 06:05 às 06:08 e uma de 4 min que começa às 06:08 e só acaba às 06:50, quando as duas noites são lidas, então a primeira tem 1 em `HouseSongs` e `StalledTime` zero, a segunda tem 2 e 38 min, e nenhuma tem silêncio. Dado 11 músicas pedidas uma vez na segunda noite, por quatro comandas, então `TopSongs` traz as 10 pedidas primeiro, nessa ordem.
- **IT-03** — Dado a comanda 12 em dois aparelhos, a 7 que sai e volta, a 20 corrigida para 30 e, depois de `ResetAsync`, a 12 de novo, quando `CountComandasAsync` é lido, então dá 4 (7, 12, 20 e 30); a comanda 7 que entra na noite seguinte conta só nela, e o bar `samba` dá 0.
- **IT-04** — Dado "Evidências" em clipe no catálogo, quando `SearchAsync` recebe "Legião Urbana", " legiao  URBANA! ", "z", "!!", "evidencias" e, só karaokê, "evidencias" e "legiao karaoke", então a lista é "legiao urbana" 2, "evidencias karaoke" 1 e "legiao karaoke" 1. Com 40 buscas de "zzzz" ao mesmo tempo, "zzzz" tem 40 e vem primeiro. Com mais textos inventados, até 1.001 diferentes na noite, ficam 1.000, e "zzzz", buscado de novo, passa a 41. `limit` 2 traz os dois primeiros; outra noite e outro bar vêm vazios.
- **IT-05** — Dado um texto sem resultado de 31 noites atrás e outro de 29, em dois bares, quando `RunDailyJobsAsync` roda duas vezes, então os de 31 não existem mais no banco e os de 29 continuam.
- **IT-06** — Dado a noite de exemplo no `rock`, o `samba` sem movimento e o relógio às 09:00 de 2030-01-02, quando Ana abre `/admin/noite`, então vê as linhas do exemplo e "terça-feira, 01/01/2030", sem "Comanda 12" nem código de aparelho, também com `venue=samba&slug=samba` a mais; `data=2030-01-02` e `data=2029-12-04` abrem vazias; `data=2029-12-03`, `data=2030-01-03` e `data=ontem` dão 303 `/admin/noite`; "Agora" tem o link. Bia, do `samba`, vê zeros; sem sessão, e com a sessão de uma comanda que entrou no `samba` às 09:00, 303 `/admin/entrar`.
- **IT-07** — Dado a noite de exemplo no `rock`, com a comanda 12 bloqueada às 20:21, e uma comanda 12 que entra e pede uma música no `samba` naquela noite e outra no `rock` às 08:00 de 2030-01-02, quando `forget --venue rock --date 2030-01-01 --comanda 12` roda às 09:00, então sai com 0 e "Apagado: 3 pedidos e 1 entrada da comanda 12 em 01/01/2030."; nenhuma linha daquela noite do `rock`, nas tabelas de Queue e de Sessions, tem a comanda 12; o resumo dessa noite mostra 3 pedidos, 2 comandas que entraram e 5 min no maior silêncio; e o que a 12 deixou no `samba` e na noite seguinte continua. De novo, sai com 0 e "Nada guardado da comanda 12 em 01/01/2030."; com `--comanda 30`, apaga 0 pedidos e 1 entrada; com `--comanda 7`, 3 pedidos e 2 entradas. Bar `nada`, `--date 01/01/2030` e `--date 2030-01-02` saem com 1, sem stdout e com o texto de cada caso, e nada é apagado.
- **IT-08** — Dado o host no ar, quando `/privacidade` abre, então "O que guardamos" traz "Guardamos também, sem saber de quem, as buscas que não acharam nada." depois das frases que já estavam lá.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando com "Modinha do Resumo" e "Valsa do Resumo", sem playlist da casa, a usuária `ana` e a TV de mentira, quando a comanda 12 entra, busca "zzzz" e pede a modinha, a TV toca até o fim, passam 30 s, ela pede a valsa e a TV toca até o fim, então Ana entra no painel em 390×844, toca em "Resumo da noite" e vê "Comandas que entraram" com 1, "Comandas que pediram" com "1 (100% das que entraram)", "Pedidos" e "Tocadas" com 2, "Maior silêncio" diferente de "Nenhum", as duas músicas em "Mais pedidas" e "zzzz" em "Procuraram e não acharam"; o axe não acha violação.

### 7.6 Outros
- N/A — sem requisito de carga; a acessibilidade está no E2E-01.

**Dublês e dados de teste:** módulos reais, com bar, equipe e catálogo por `RunAdminAsync`. A noite de exemplo é um ajudante de teste, usado por IT-01, IT-06 e IT-07, que só adianta o relógio falso; horas são de São Paulo. UT-04 e UT-05 ficam em `tests/Juker.Web.UnitTests/Admin`; o IT-06, em `tests/Juker.IntegrationTests/Web/Admin/`; o IT-08, em `tests/Juker.IntegrationTests/Web/Guest/`. Os textos das páginas são comparados depois de `WebUtility.HtmlDecode`, com `AllowAutoRedirect` desligado para ver o 303. No E2E, os títulos são só deste teste, porque o catálogo é um só para todos os bares; a TV é o `TestTv`, o tempo passa por `AdvanceClockAsync`, e o Playwright responde às miniaturas de `i.ytimg.com` com uma imagem local.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI; o E2E roda em Chromium.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** migration aditiva no Catalog (textos sem resultado por bar e noite). Queue e Sessions não ganham tabela.
- **Compatibilidade:** os contratos só ganham membros. "Procuraram e não acharam" começa vazia: as buscas antigas não são recuperadas.
- **Observabilidade:** a limpeza diária registra no log quantos textos apagou.
- **Rollback:** reverter o merge (a migration aditiva pode ficar).
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: contar em cada módulo**
- [x] Red: CH-01 passando antes de qualquer mudança; UT-01, UT-02, UT-03, UT-06 e IT-01 a IT-05 com a tag `SPEC-0039:<ID>`, falhando porque as três leituras não existem
- [x] Green: silêncio, música parada no meio, noite em que abre, `GetNightSummaryAsync`, `CountComandasAsync`, tabela e leitura das buscas sem resultado, limpeza e dublês
- [x] Refactor e validação (G2/G3)

**Fase 2: página**
- [x] Red: UT-04, UT-05 e IT-06 falhando porque a rota não existe
- [x] Green: porcentagem e tempo escrito, página e link em "Agora"
- [x] Refactor e validação (G2/G3)

**Fase 3: apagar a pedido e aviso de privacidade**
- [x] Red: IT-07 e IT-08 falhando porque o comando e a frase não existem
- [x] Green: `ForgetAsync` nos dois módulos e nos dublês, comando `forget`, a linha dele em `docs/piloto.md` e a frase em `/privacidade`
- [x] Refactor e validação (G2/G3)

**Fase 4: jornada**
- [x] Red: E2E-01 com o page object do resumo, falhando porque a página não existe
- [x] Green: ajustes de disposição e contraste em 390 e 1280 px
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 8/14: unit_sessions exit 0 (verde: duration: 460ms); unit_catalog exit 0 (verde: duration: 2s 324ms); unit_queue exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 503ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 17 aviso(s)) — 469ef0f | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:01:01.80); suítes afetadas 9/14: unit_sessions exit 0 (duration: 477ms); unit_catalog exit 0 (duration: 2s 443ms); unit_queue exit 0 (duration: 5s 233ms); web exit 0 (duration: 11s 392ms); it_produto exit 0 (duration: 4s 723ms); pacote exit 0 (duration: 4m 16s 818ms); e2e exit 0 (duration: 6m 50s 221ms); arquitetura exit 0 (duration: 3s 907ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 17 aviso(s)); lint exit 0 () — c9b0705 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 636ms) — c9b0705 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 1079695 (ACH-03 e ACH-04, minor, sem mudança no código) — 0e3f18c | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:51.06); test exit 0 (duration: 7m 24s 762ms); test_integration exit 0 (duration: 7m 08s 713ms); test_e2e exit 0 (duration: 6m 56s 371ms); arch_test exit 0 (duration: 4s 353ms); security_scan exit 0 ([90m9:24AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — b08e079 | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — f942542 (árvore suja) | 2026-12-27 |

### Histórico de reprovações
- G4 FAIL 2026-12-27 — Reviewer independente: CHANGES_REQUESTED em e3f5567 (2 major, 2 minor) — a21c334
- G4 PASS 2026-12-27 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T11:18:21Z | review | major | rolagem-lateral | Texto de 40 letras ou mais sem espaço em 'Procuraram e não acharam' faz a página rolar de lado em 390 px (admin.css, .night-lists ol sem grid-template-columns) | teste:tests/Juker.E2ETests/Admin/NightSummaryTests.cs | E2E-01 (e42c603, e0e7356) falha com 725 px de sobra no celular e 444 px no computador sem a linha nova do admin.css, e passa em 82b0f5d; releitura APPROVED (manual) | 2027-06-25 |
| ACH-02 | 2026-12-27T11:18:21Z | review | major | teste-que-nao-prova | Sem teste: música da casa que falhou ou toca agora fora da conta, da casa pulada fora de Puladas e Falharam, e silêncio na ordem de começo (GetNightSummaryHandler.cs:37,49,51,52). O código está certo. | teste:tests/Juker.IntegrationTests/Queue/NightSummaryTests.cs | Dois testes novos (7179462): cada regra trocada sozinha derruba o teste certo; releitura APPROVED (manual) | 2027-06-25 |
| ACH-03 | 2026-12-27T11:18:21Z | review | minor | spec-lacuna | A seção 6 não diz o que responder a --comanda que não é número; o código usa 'Comanda inválida.', o texto que BlockComandaHandler já usa |  |  |  |
| ACH-04 | 2026-12-27T11:18:22Z | review | minor | scaffold-com-logica | FakeCatalog e FakeQueue já guardavam e devolviam os dados preparados no commit do esqueleto (7435e6c); os testes desses membros nunca ficaram vermelhos |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O painel ganhou a página "Resumo da noite", para a noite atual e as 29 anteriores: comandas que entraram e que pediram, o que tocou, foi pulado, tirado ou falhou, o tempo de silêncio, as músicas que pararam no meio, as mais pedidas e o que os clientes procuraram e não acharam. Nada ali diz o que uma comanda pediu. O comando `juker admin forget` apaga os pedidos, o bloqueio e as entradas de uma comanda numa noite que já acabou. `/privacidade` avisa que as buscas sem resultado ficam guardadas, sem dizer de quem.

### Como foi feito
Testes em `85400e8`, `1103a7e`, `d34505b`, `bf46e85`, `acf1e39`, `7179462`, `05e8265`, `e42c603`, `ea5a218` e `e0e7356`; esqueleto em `7435e6c`; código em `eac4e13`, `274d734`, `85f0167`, `a048cac`, `e3f5567`, `82b0f5d`, `64e7568` e `1079695`.

- O resumo lê a noite numa consulta e faz as contas em memória; silêncio e música parada são regra pura em `Domain/NightSound.cs`.
- A conta das buscas é gravada depois da resposta pronta, em transação curta com trava por bar. Se falhar, o erro vai para o log e a busca responde igual.
- Única tabela nova: `catalog.missed_searches`, por migration aditiva. Queue e Sessions não ganharam índice: com 31 noites de 600 linhas, as leituras e os apagamentos novos levaram de 1 a 1,5 ms.
- O `forget` apaga primeiro na fila e depois nas entradas; se cair no meio, rodar de novo termina o serviço.
- Escolha que a spec não dizia: `--comanda` que não é número a partir de 1 responde "Comanda inválida.", o texto que o painel já usa. Comanda que saiu da faixa do bar depois daquela noite ainda pode ser apagada.
- Se a música da comanda apagada ainda estiver tocando, ela sai do ar.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | Devolve a música, vazio e vazio, e o "zzzz" ainda gera a linha de log "busca sem resultado" (guarda: passa antes da mudança) | PASS | `SearchLogTests.cs`; CI 52108051393 do PR 48 |
| UT-01 | Maior e total são: 2 min 40 s e 2 min 55 s; zero; 10,001 s nos dois; o intervalo inteiro entre as que soaram; zero; zero; zero; e 20 s nos dois. Dado músicas de 4… | PASS | `NightSoundTests.cs`; CI 52108051393 do PR 48 |
| UT-02 | INV-01 vale em todas | PASS | `NightSoundPropertyTests.cs`; CI 52108051393 do PR 48 |
| UT-03 | São 01, 01, 01, 02 e 02 de janeiro; com a virada às 00:00, às 00:00 e às 12:00 são 01 e 02; e a primeira noite é sempre 29 dias antes da atual | PASS | `SummaryNightsTests.cs`; CI 52108051393 do PR 48 |
| UT-04 | Dão "2 (67% das que entraram)", "1 (13% das que entraram)", "3 (100% das que entraram)", "0 (0% das que entraram)" e "0"; e "Nenhum", "45 s", "1 min", "2 min 40 s",… | PASS | `NightTextsTests.cs`; CI 52108051393 do PR 48 |
| UT-05 | Mostra as linhas do exemplo com "2 pedidos", "1 pedido", "2 vezes" e "1 vez", e "Pausa, propaganda, internet ou Juker fora do ar." abaixo de "Música parada no meio";… | PASS | `NightPageTests.cs`; CI 52108051393 do PR 48 |
| UT-06 | Nenhuma se chama `Comanda` ou `DeviceId`, nem é do tipo `QueueItem`, `FinishedItem` ou `GuestIdentity` | PASS | `SummaryPrivacyTests.cs`; CI 52108051393 do PR 48 |
| IT-01 | `Played` é 1 e os silêncios já são os do exemplo; lidos às 20:20:00, dão todos os números, as músicas e os textos do exemplo | PASS | `ModuleFakesTests.cs`, `NightSummaryTests.cs`; CI 52108051393 do PR 48 |
| IT-02 | A primeira tem 1 em `HouseSongs` e `StalledTime` zero, a segunda tem 2 e 38 min, e nenhuma tem silêncio. Dado 11 músicas pedidas uma vez na segunda noite, por quatro… | PASS | `NightSummaryTests.cs`; CI 52108051393 do PR 48 |
| IT-03 | Dá 4 (7, 12, 20 e 30); a comanda 7 que entra na noite seguinte conta só nela, e o bar `samba` dá 0 | PASS | `ModuleFakesTests.cs`, `ComandaCountTests.cs`; CI 52108051393 do PR 48 |
| IT-04 | A lista é "legiao urbana" 2, "evidencias karaoke" 1 e "legiao karaoke" 1. Com 40 buscas de "zzzz" ao mesmo tempo, "zzzz" tem 40 e vem primeiro. Com mais textos… | PASS | `SearchMissTests.cs`, `ModuleFakesTests.cs`; CI 52108051393 do PR 48 |
| IT-05 | Os de 31 não existem mais no banco e os de 29 continuam | PASS | `SearchMissTests.cs`; CI 52108051393 do PR 48 |
| IT-06 | Vê as linhas do exemplo e "terça-feira, 01/01/2030", sem "Comanda 12" nem código de aparelho, também com `venue=samba&slug=samba` a mais; `data=2030-01-02` e… | PASS | `NightTests.cs`; CI 52108051393 do PR 48 |
| IT-07 | Sai com 0 e "Apagado: 3 pedidos e 1 entrada da comanda 12 em 01/01/2030."; nenhuma linha daquela noite do `rock`, nas tabelas de Queue e de Sessions, tem a comanda… | PASS | `ModuleFakesTests.cs`, `ForgetTests.cs`; CI 52108051393 do PR 48 |
| IT-08 | "O que guardamos" traz "Guardamos também, sem saber de quem, as buscas que não acharam nada." depois das frases que já estavam lá | PASS | `PrivacyPageTests.cs`; CI 52108051393 do PR 48 |
| E2E-01 | Ana entra no painel em 390×844, toca em "Resumo da noite" e vê "Comandas que entraram" com 1, "Comandas que pediram" com "1 (100% das que entraram)", "Pedidos" e… | PASS | `NightSummaryTests.cs`; CI 52108051393 do PR 48 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — leituras e apagamentos novos entre 1 e 1,5 ms no Postgres com 31 noites de 600 linhas; 40 buscas ao mesmo tempo contam 40 (IT-04); sem rolagem lateral em 390 e 1280 px com textos de 80 letras e axe sem violação (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Escrever na seção 6, numa emenda a aprovar, o texto "Comanda inválida." (ACH-03). Em 1280 px, o teste não mede um título comprido das "Mais pedidas" avançando sobre a lista ao lado; na conferência a olho, ele quebra dentro da coluna. A jornada em iPhone (WebKit) não roda nesta máquina.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 48, com merge commit.

### Pendências
Escrever na seção 6, numa emenda a aprovar, o texto "Comanda inválida." (ACH-03). Em 1280 px, o teste não mede um título comprido das "Mais pedidas" avançando sobre a lista ao lado; na conferência a olho, ele quebra dentro da coluna. A jornada em iPhone (WebKit) não roda nesta máquina.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| texto | 2026-12-29 | `forget` com `--comanda` que não é número responde "Comanda inválida." (ACH-03) | O texto passa a dizer o que o código já faz; nenhum comportamento muda | nenhuma | thomas, 2026-12-29 |
