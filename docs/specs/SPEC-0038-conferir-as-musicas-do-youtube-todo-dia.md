---
id: SPEC-0038
title: Conferir as músicas do YouTube todo dia
tier: full
type: feature
user_facing: true
security: [integracao, recurso-caro]
status: implemented
created: 2026-12-24
parent: SPEC-0037
depends_on: [SPEC-0014]
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Catalog/Juker.Modules.Catalog/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "src/Web/Juker.Web/Admin/**", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Admin/**", "tests/Juker.E2ETests/Pages/Admin/**", "tests/Juker.TestKit/**", "tests/Juker.TestKit.E2E/**", "tests/Juker.Fakes/FakeCatalog.cs", "tests/Juker.IntegrationTests/Playback/FlakyCatalog.cs", "docs/testing.md"]
adrs: [ADR-0007, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:9195fe52ea25780eb54b68ec4e866d3379c327155dbbb5f8bd499d773ec8951d;emendas=1
---

# SPEC-0038 — Conferir as músicas do YouTube todo dia

## 1. Visão Geral
Vídeo sai do YouTube sem avisar. Todo dia o Juker confere as músicas do catálogo: a que saiu do ar some da busca e da playlist da casa, e a que voltou aparece de novo, no mesmo lugar. Quem cuida do servidor também pode mandar conferir na hora. Se passar de 7 dias sem conseguir conferir, o painel avisa o gerente.

## 2. Motivação & Escopo
**Motivação:** hoje o Juker só descobre que um vídeo morreu quando a TV tenta tocar, na frente do bar cheio. E a regra da API do YouTube manda consultar de novo, em até 30 dias, os dados que vieram dela.

**Objetivos (dentro do escopo):**
- Tarefa diária que confere no YouTube as músicas do catálogo, sem nunca passar de 200 chamadas.
- Comando `check-catalog`, que confere na hora.
- Aviso no painel quando o catálogo está sem conferência há mais de 7 dias.
- `ICatalogModule.GetHealthAsync`, com a situação do catálogo.

**Não-objetivos (fora do escopo):**
- Conferir ou apagar música que veio de fora, por busca (SPEC-0014) ou por link (SPEC-0046, que pode vir depois desta): a limpeza da SPEC-0014 já apaga esses dados 30 dias depois da última consulta.
- Mudar o tipo (clipe, karaokê) ou achar outro vídeo da mesma música: são escolhas de uma pessoa.
- Mexer na fila: o pedido já feito continua, e a TV pula o vídeo que não abrir.

## 3. Dependências
- **Implementações necessárias:** SPEC-0014 (filtro de vídeo, marca de música de fora e YouTube falso dos E2E). Por ela chegam o cliente da API (SPEC-0016), o catálogo (SPEC-0015), o painel (SPEC-0023) e as tarefas diárias (SPEC-0034).
- **Contratos consumidos:** N/A — tudo o que esta spec usa já está implementado.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet, contra o servidor falso.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O catálogo é um só para todos os bares. Cada música guarda se toca e a hora da última importação; `MarkUnplayableAsync` tira do ar a que falhou na TV.

**Decisão:** a tarefa diária e o comando usam a mesma conferência. Escolher as músicas da vez e decidir o que muda em cada uma são funções puras; em volta delas, um laço chama o `videos.list` com 50 códigos e grava cada grupo antes de pedir o seguinte.

**Justificativa:** o que já foi conferido não se perde quando a cota acaba no meio, e a regra fica provada sem rede e sem banco.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** consultar na hora do pedido (o cliente esperaria o YouTube, e a noite passaria a depender dele); apagar do catálogo a música que saiu (ela perderia o lugar na playlist da casa e o veto do bar se voltasse).

**ADRs:** ADR-0007 (fonte de vídeo trocável) e ADR-0024 (dado da API por até 30 dias; título e canal como vieram, menos o que uma pessoa corrigiu).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** 10.000 músicas por dia, em 200 chamadas — UT-01.
- **Segurança:** a chave da API não aparece na saída, no erro nem no log — IT-04.
- **Privacidade e dados pessoais:** N/A — só dados públicos de vídeo.
- **Disponibilidade e resiliência:** YouTube fora do ar não tira nenhuma música do catálogo — IT-03; resposta errada dele se corrige na conferência do dia seguinte — IT-01.
- **Acessibilidade (UI):** aviso com `role="status"`, legível em 390×844, sem violação do axe — E2E-01.
- **Custo:** no máximo 200 das 10.000 unidades gratuitas do dia, fora as novas tentativas — UT-01.

## 6. Artefato A — Contrato
**Interface:** uma tarefa diária, o comando `check-catalog`, uma leitura nova em `ICatalogModule` e um aviso em "Agora".
Só as músicas importadas por planilha são conferidas; as que vieram de fora, por busca ou por link, seguem a limpeza da SPEC-0014.
A conferência muda se a música toca, o título, o canal e a duração; o tipo, o veto do bar e o lugar na playlist da casa não mudam.
Falha do YouTube, falta de chave ou de cota param a conferência sem mudar o que faltava conferir.
O que já foi conferido antes da falha fica gravado, e a conferência seguinte continua do ponto em que parou.

```csharp
// Juker.Modules.Catalog.Contracts: situação das músicas importadas, vista por um bar.
// Songs: quantas são. Unplayable: as que não tocam neste bar (fora do ar ou vetadas nele).
// OldestCheck: a conferência mais antiga entre elas; null se não há nenhuma.
public sealed record CatalogHealth(int Songs, int Unplayable, DateTimeOffset? OldestCheck);
// ICatalogModule ganha
Task<CatalogHealth> GetHealthAsync(VenueId venue, CancellationToken cancellationToken);
```

**Quais músicas**

| Quem pede | Confere |
|---|---|
| tarefa diária | todas as que estão fora do ar e as que têm mais de 20 horas sem conferência |
| `juker admin check-catalog` | todas as importadas |

Nos dois casos a ordem é a mesma: primeiro as fora do ar, depois as que tocam; em cada grupo, da conferência mais antiga para a mais nova e, no empate, pelo código do vídeo. São 50 por chamada e no máximo 200 chamadas, fora as novas tentativas; o que sobrar fica para a vez seguinte. Importar conta como conferência. As 20 horas fazem cada música ser conferida uma vez por dia, mesmo que a tarefa rode duas vezes ou mude um pouco de hora.

**O que muda em cada música.** Passa no filtro o vídeo da SPEC-0014: público ou não listado, incorporável, sem restrição de idade, liberado no Brasil, com duração, que não é feito para crianças nem transmissão ao vivo. A duração máxima do bar não conta aqui.

| Antes | O YouTube respondeu | Depois | Entra na conta como |
|---|---|---|---|
| tocava | passa no filtro | toca, com título, artista e duração atualizados | mudou, se algum dos três mudou |
| tocava | veio, mas não passa | sai do ar, com os dados atualizados | saiu |
| tocava | não veio (removido) | sai do ar, com os dados que tinha | saiu |
| fora do ar, com menos de 2 falhas na TV desde a última importação | passa no filtro | volta a tocar, com os dados atualizados | voltou |
| fora do ar, com 2 ou mais falhas na TV desde a última importação | passa no filtro | continua fora, com os dados atualizados | mudou, se algum dos três mudou |
| fora do ar | não passa, ou não veio | continua fora; se veio, com os dados atualizados | mudou, se algum dos três mudou |

- Cada música entra em uma conta só, e em toda música respondida a conferência passa a ser a de agora. Vídeo que veio sem ter sido pedido é ignorado.
- **Dados atualizados:** a duração é sempre a do YouTube. Título e artista acompanham o título e o canal do YouTube, menos o que uma pessoa corrigiu na planilha. Para saber a diferença, o Juker guarda o último título e o último canal que o YouTube respondeu: texto mostrado igual ao último passa a ser o novo; diferente, foi corrigido e fica. Na primeira conferência depois da importação ainda não há último, e vale a resposta de agora: planilha diferente dela é correção. Título e artista são decididos em separado, e importar de novo esquece os dois últimos.
- **Falha na TV:** conta uma vez cada vez que `MarkUnplayableAsync` tira do ar uma música que tocava. Assim, a que falhou uma vez volta no dia seguinte, se o YouTube disser que está boa; a que falhou de novo só volta com outra importação, que zera a conta. Sem isso, o mesmo vídeo com defeito falharia toda noite. Na SPEC-0015 só a importação trazia a música de volta; esta regra substitui aquela.

**Chamada:** `GET {YouTube:BaseUrl}videos?part=snippet,contentDetails,status&id={até 50 códigos}`, pelo cliente da SPEC-0016: a chave em `key`, 5 s por chamada e 1 nova tentativa em 5xx ou falha de conexão. Lê `id`, `snippet.title`, `snippet.channelTitle`, `snippet.liveBroadcastContent`, `contentDetails.duration`, `contentDetails.contentRating.ytRating`, `contentDetails.regionRestriction`, `status.privacyStatus`, `status.embeddable` e `status.madeForKids`. Para a conferência, resposta boa é 200 com `kind` igual a `youtube#videoListResponse`; nela, `items` vazio ou ausente quer dizer que nenhum vídeo veio. Qualquer outro 200 é falha: sem essa diferença, uma resposta errada tiraria 50 músicas do ar. Item sem `id` também é falha. Vídeo que veio com dados ilegíveis fica sem conferir, como estava e fora das contas, e os outros seguem; se nenhum grupo trouxe vídeo pedido e legível, é falha, e ninguém sai do ar.

**Comando:** `juker admin check-catalog`, sem opções. Deu certo: saída 0 e, no stdout, "Conferidas 312: 5 saíram, 1 voltou, 4 mudaram." Só o número 1 pede singular: "Conferida 1: 1 saiu, 0 voltaram, 0 mudaram." Catálogo vazio: nenhuma chamada e "Conferidas 0: 0 saíram, 0 voltaram, 0 mudaram." Falha: saída 1, stdout vazio e, no stderr, o texto da tabela:

| Falha | Texto |
|---|---|
| sem `YouTube:ApiKey`, ou em branco | "Falta a chave do YouTube (YouTube:ApiKey)." |
| 403 com motivo `quotaExceeded` ou `dailyLimitExceeded` | "A cota de hoje do YouTube acabou. Tente amanhã." |
| 400, 401 ou 403 com outro motivo, menos `rateLimitExceeded` | "O YouTube recusou a chave (YouTube:ApiKey). Confira se ela está certa e ativa." |
| qualquer outra: 5xx duas vezes, 404, 429, `rateLimitExceeded`, sem conexão, mais de 5 s, 200 com outro corpo | "O YouTube não respondeu. Tente de novo." |

**Tarefa diária:** roda com as outras da SPEC-0034 e escreve uma linha no log: a mesma frase do comando ou, na falha, um aviso com o texto da tabela. Falha do YouTube e falta de chave não são erro da tarefa: ela termina normalmente e tenta no dia seguinte.

**Painel:** em "Agora", quando `OldestCheck` tem mais de 7 dias, aparece "Faz {n} dias que o catálogo não é conferido no YouTube. Avise quem instalou o Juker." {n} é o número de dias completos. Fica fora do trecho ao vivo, logo acima dele e abaixo do erro da última ação, e é calculado quando a página abre. Sem música importada, não aparece. Com 7 dias ainda dá tempo de resolver antes dos 30 da regra do YouTube.

**Design:** o aviso é um `Notice` do tipo `Warning` (SPEC-0007); nenhum componente visual novo.

**Arquivos/módulos afetados:** ver `touches`. `FakeCatalog` ganha `GetHealthAsync`, com `OldestCheck` nulo enquanto o teste não escolher outra data. Só `Juker.Modules.Catalog.Infrastructure` cita o YouTube em nome de tipo (ARQ-07).

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Quais entram na vez | fora do ar; 20 horas exatas; 20 horas e 1 s; 10.050 músicas | a escolha, a ordem e o teto da seção 6 | UT-01 |
| O que muda | cada linha da tabela de mudanças | estado, dados e conta da linha | UT-02 |
| Vídeo saiu do ar | removido, privado, feito para crianças ou com restrição de idade | some da busca e da playlist da casa | IT-01, E2E-01 |
| Vídeo mudou | título, canal e duração novos | a busca acha pelo título novo | IT-01 |
| Título corrigido na planilha | o YouTube diz outro título, ou muda o dele depois | a correção fica; artista e duração seguem a regra deles | UT-06, IT-01 |
| Vídeo voltou | no dia seguinte o YouTube responde bem | toca de novo, no mesmo lugar da playlist | IT-01 |
| Conferida há pouco | 10 horas depois de importada | nada é perguntado | IT-01 |
| Falhou na TV | uma vez; duas vezes; importada de novo | volta no dia seguinte; fica fora; volta | IT-02 |
| Falha no meio | cota acaba na segunda chamada | as 50 primeiras ficam conferidas; as outras, na vez seguinte | IT-03 |
| YouTube fora do ar | 503 duas vezes | nada muda e a tarefa termina sem erro | IT-03 |
| Conferir na hora | `check-catalog` | a frase com as contas, saída 0 | UT-03, IT-04 |
| Conferir na hora, com falha | cada linha da tabela de falhas | o texto, saída 1 e stdout vazio | IT-04 |
| Servidor sem chave | tarefa diária sem `YouTube:ApiKey` | o catálogo fica como estava | CH-01 |
| O que não muda | música vetada, tipo e lugar na playlist | iguais depois da conferência | IT-05 |
| Situação do catálogo | dois bares, um com veto; catálogo vazio | números de cada bar; zero, zero e nulo | IT-05 |
| Aviso no painel | conferência de 7 dias exatos; 7 dias e 1 min; 45 dias; sem músicas | nada; "Faz 7 dias"; "Faz 45 dias"; nada | UT-05, IT-06, E2E-01 |
| Conferência volta a funcionar | `check-catalog` depois do aviso | o aviso some | IT-06, E2E-01 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | integracao | a resposta do YouTube traz um vídeo que ninguém pediu | é ignorado, e o catálogo não ganha música; os pedidos são atualizados | regra do produto | UT-02, IT-01 |
| AB-02 | integracao | procurar a chave na saída, no erro ou no log de uma falha | a chave não aparece, e com ela o comando funciona | v5.0.0-13.3.1 | IT-04 |
| AB-03 | recurso-caro | catálogo com 10.050 músicas, para gastar a cota do dia | 200 chamadas e nada mais; as que sobraram entram primeiro na vez seguinte | v5.0.0-2.4.1 | UT-01 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | conferir de novo com a mesma resposta não muda nada: 0 saíram, 0 voltaram, 0 mudaram | contrato (a tarefa pode rodar duas vezes no mesmo dia) | 0 a 60 músicas tocando ou fora do ar, com 0 a 3 falhas na TV; respostas com vídeo bom, reprovado, com outros dados, faltando e a mais | UT-04 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- **CH-01** — Dado um host sem `YouTube:ApiKey`, com "Evidências" e "Boate Azul" importadas e a segunda tirada por `MarkUnplayableAsync`, quando as tarefas diárias rodam 1 e 25 dias depois, então a busca ainda acha a primeira e não acha a segunda (guarda: passa antes da mudança).

### 7.2 Testes Unitários
- **UT-01** — Dado as músicas A (fora do ar, conferida há 1 hora), B (20 horas exatas), C (20 horas e 1 s), D e E (25 horas), quando a vez é montada, então a tarefa leva A, D, E, C e o comando leva A, D, E, C, B; com 10.050 músicas de 25 horas, saem 200 grupos de 50, e as 50 que sobraram vêm primeiro na vez seguinte.
- **UT-02** — Dado cada linha da tabela de mudanças, com reprovação por `private`, `embeddable` falso, `ytAgeRestricted`, `blocked` com BR e `madeForKids` verdadeiro, uma música de 12 min e uma resposta com um vídeo a mais, quando a regra roda, então estado, dados e conta são os da linha, a de 12 min continua tocando e o vídeo a mais não aparece em lugar nenhum.
- **UT-03** — Dado 312 conferidas com 5, 1 e 4; 1 com 1, 0 e 0; e nenhuma, quando a frase é escrita, então sai "Conferidas 312: 5 saíram, 1 voltou, 4 mudaram.", "Conferida 1: 1 saiu, 0 voltaram, 0 mudaram." e "Conferidas 0: 0 saíram, 0 voltaram, 0 mudaram."
- **UT-04** — Dado músicas e respostas geradas pelo CsCheck, quando a regra roda duas vezes com a mesma resposta, então INV-01 vale.
- **UT-05** — Dado o aviso do catálogo desenhado pelo bUnit, com o relógio falso e `OldestCheck` de 7 dias exatos, de 7 dias e 1 min, de 45 dias e nulo, então só o segundo e o terceiro mostram o texto, com "Faz 7 dias" e "Faz 45 dias", num elemento com `role="status"`.
- **UT-06** — Dado o título "Evidências" e o artista "Ao Vivo" mostrados, quando o YouTube responde "Evidências (Ao Vivo)" e "Ao Vivo", então: sem último guardado, o título fica e o artista passa a acompanhar o canal; com o último título igual a "Evidências", ele passa a ser "Evidências (Ao Vivo)"; com o último diferente, fica "Evidências"; e, quando o canal muda para "Outro Canal", o artista muda e o título corrigido continua.

### 7.3 Testes de Integração
- **IT-01** — Dado seis músicas importadas com `--venue rock`, de `confereA001` a `confereF001`, todas na playlist da casa, e A com o título corrigido na planilha para "Evidências", quando a tarefa roda 10 horas depois, então nada é perguntado; no dia seguinte vêm as seis boas, e nada muda, nem o título de A. No terceiro dia B vem com título "Nome Novo", canal e duração novos, C não vem, D está privada, E é feita para crianças, F tem restrição de idade e A mudou de título no YouTube: a busca acha "Nome Novo" e "Evidências", a playlist fica só com A e B, `FindAsync` de C traz o título antigo com `Playable` falso, e um sétimo vídeo que veio na resposta não existe no catálogo. No quarto dia são pedidas C, D, E, F, A e B, nessa ordem, D vem boa e a playlist é A, B e D.
- **IT-02** — Dado `confereG001` tocando, quando `MarkUnplayableAsync` é chamado duas vezes seguidas e a tarefa roda no dia seguinte, com o YouTube respondendo bem, então ela volta a tocar; tirada de novo, continua fora depois de mais duas tarefas; importada outra vez, toca, e depois de uma falha volta no dia seguinte.
- **IT-03** — Dado 51 músicas, de `confereH001` a `confereH051`, importadas há 1 dia, quando a tarefa roda três vezes (agora, 24 horas depois e mais 10 horas depois), então: na primeira vez, a resposta é 503 duas vezes e nenhuma música muda; na segunda, as 50 primeiras ficam com a duração nova, a segunda chamada responde 403 `quotaExceeded`, a última não muda e `OldestCheck` ainda é a hora da importação; na terceira só a última é pedida, e `OldestCheck` passa a ser a hora da segunda vez. `RunDailyJobsAsync` termina sem erro nos três, e o log tem "O YouTube não respondeu. Tente de novo." e "A cota de hoje do YouTube acabou. Tente amanhã."
- **IT-04** — Dado as seis músicas do IT-01 importadas agora, um host sem chave e outro com `chave-de-teste`, os dois com um registrador de log em que cabe tudo, quando `check-catalog` roda no primeiro, então sai com 1 e "Falta a chave do YouTube (YouTube:ApiKey)."; quando roda seis vezes no segundo e as respostas são, nesta ordem, 403 `quotaExceeded`, 403 `forbidden`, 404, 200 com `{}`, 503 duas vezes e a boa, então as cinco primeiras saem com 1, stdout vazio e o texto da tabela, e a última com 0 e "Conferidas 6: 4 saíram, 0 voltaram, 1 mudou."; e `chave-de-teste` não aparece em stdout, stderr nem log.
- **IT-05** — Dado os bares do Rock e do Samba com as seis músicas na playlist da casa e `confereB001` vetada no Rock, quando `check-catalog` roda, então ela continua vetada no Rock e toca no Samba, com o mesmo tipo e no mesmo lugar; `GetHealthAsync` dá 6 e 5 no Rock, 6 e 4 no Samba, com `OldestCheck` igual à hora do relógio falso; com o catálogo vazio, dá 0, 0 e nulo.
- **IT-06** — Dado uma música importada e nenhuma conferência desde então, quando `ana` entra no painel 8 dias depois, então `/admin` mostra "Faz 8 dias que o catálogo não é conferido no YouTube. Avise quem instalou o Juker.", e `/admin/trecho` não; depois que `check-catalog` roda, com o YouTube respondendo, o aviso some de `/admin`.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado, em Chromium, um bar criado por comando com "Continua no Ar" (`E2Efica0001`) e "Vai Sumir" (`E2Esumiu001`, que o YouTube falso não conhece) importadas, e o YouTube falso respondendo que a cota acabou, quando o relógio avança 8 dias e `ana` entra no painel em 390×844, então vê "Faz {n} dias que o catálogo não é conferido no YouTube. Avise quem instalou o Juker.", com {n} de 8 ou mais, e o axe não acha violação; quando o YouTube falso volta ao normal, `check-catalog` roda e ela recarrega a página, o aviso some; e a comanda 12, com o código da TV que aparece no painel, entra, busca "continua no ar" e acha, e busca "vai sumir" e não acha.

### 7.6 Outros
- N/A — a carga é limitada pelo teto de 200 chamadas, e a acessibilidade está no E2E.

**Dublês e dados de teste:** módulos reais; bar, equipe e catálogo por `RunAdminAsync`. O IT-06, que abre o painel, fica em `tests/Juker.IntegrationTests/Web/Admin/`. Nos IT, o YouTube é o `FakeHttpServer` do TestKit, com gravações escritas à mão em `tests/Juker.TestKit/Recordings/youtube-check-*.json`; o `README.md` dessa pasta passa a citá-las. O que as faz provar as chamadas:
- cada gravação exige `key=chave-de-teste` e a lista exata de códigos, com a vírgula codificada (`%2C`), porque o WireMock parte o valor na vírgula crua. Pedir música a mais, a menos ou fora de ordem dá 404, e nada muda;
- o catálogo é um só no banco: cada teste sobe o próprio host, com banco novo. Vários perguntam pelos mesmos códigos e recebem respostas diferentes: cada um usa um caminho próprio em `YouTube:BaseUrl`, como `{BaseUrl do FakeHttpServer}check-cota/youtube/v3/`;
- resposta que muda de uma chamada para a outra usa `Scenario`, `WhenStateIs` e `SetStateTo`.

`YouTube:ApiKey` e `YouTube:BaseUrl` entram no host por configuração, como nos testes da SPEC-0016.

No E2E, o YouTube falso (`tests/Juker.TestKit.E2E/FakeVideoApi/`, da SPEC-0014) ganha o vídeo `E2Efica0001` ("Continua no Ar", 3:10), o campo `kind` das respostas de verdade e um interruptor, no `AspireAppFixture`, que faz tudo responder 403 `quotaExceeded`; o teste o desliga no fim, mesmo quando falha. O interruptor existe porque a primeira rodada diária do servidor cai 1 minuto depois da subida, em tempo real, e poderia conferir o catálogo no meio do teste. {n} não é fixo porque o catálogo é de todos os testes. Os outros E2E importam as próprias músicas no começo e não sentem a conferência.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006. Sem `YouTube:ApiKey`, a conferência não roda, e o painel avisa depois de 7 dias.
- **Dados/schema:** migration aditiva no Catalog: a hora da conferência, que nasce igual à da última importação; o último título e o último canal do YouTube, que nascem vazios; e as falhas na TV, que nascem em zero.
- **Compatibilidade:** `ICatalogModule` só ganha um membro.
- **Observabilidade:** uma linha de log por conferência, com a frase das contas ou o motivo da falha.
- **Rollback:** reverter o merge (a migration aditiva pode ficar).
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regra da conferência**
- [x] Red: CH-01 passando antes de qualquer mudança; UT-01 a UT-04 e UT-06 com a tag `SPEC-0038:<ID>`, falhando porque a escolha, a regra e a frase não existem
- [x] Green: as três funções puras
- [x] Refactor e validação (G2/G3)

**Fase 2: tarefa, comando e contrato**
- [x] Red: IT-01 a IT-05 e as gravações, falhando porque a tarefa, `check-catalog` e `GetHealthAsync` não existem
- [x] Green: migration, conferência em grupos de 50, tarefa diária, comando, contagem de falhas na TV e `FakeCatalog`
- [x] Refactor e validação (G2/G3)

**Fase 3: painel e jornada**
- [x] Red: UT-05, IT-06 e E2E-01 falhando porque o aviso não existe
- [x] Green: aviso em "Agora", vídeo novo e interruptor de cota no YouTube falso dos E2E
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 7/14: unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 39s 425ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 798ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 15 aviso(s)) — 34bf7c9 | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:48.89); suítes afetadas 7/14: unit_catalog exit 0 (duration: 2s 435ms); web exit 0 (duration: 10s 994ms); it_produto exit 0 (duration: 4s 623ms); harness exit 0 (duration: 1m 37s 112ms); e2e exit 0 (duration: 6m 48s 571ms); arquitetura exit 0 (duration: 4s 062ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 18 aviso(s)); lint exit 0 () — 1082f62 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 752ms) — 1082f62 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em f2cd8b3 (nenhum blocker ou major em aberto; ACH-02 a ACH-10 minor); depois só testes, em 1e31ba7 — 4212e50 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:52.77); test exit 0 (duration: 7m 03s 959ms); test_integration exit 0 (duration: 6m 29s 376ms); test_e2e exit 0 (duration: 6m 44s 763ms); arch_test exit 0 (duration: 3s 808ms); security_scan exit 0 ([90m3:49AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 47ddfa4 | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — a4a4965 (árvore suja) | 2026-12-27 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T04:51:15Z | review | major | regra-sem-teste | Nenhum teste prova que importar de novo esquece o último título e o último canal (Domain/Media.cs:68-69); o código está certo. | teste:tests/Juker.IntegrationTests/Catalog/DailyCheckTests.cs | Importar_de_novo_esquece_o_ultimo_titulo_e_o_ultimo_canal falha sem as duas linhas (ea1f668; conferido pela revisão) (manual) | 2027-06-25 |
| ACH-02 | 2026-12-27T04:51:15Z | review | minor | item-estranho-para-tudo | Um vídeo com título de mais de 200 letras, sem título ou com duração ilegível impede a conferência do grupo dele e dos seguintes, todo dia (YouTubeVideos.cs:30-33, CheckSongsHandler.cs:75). | teste:tests/Juker.IntegrationTests/Catalog/CheckUnreadableTests.cs | Video_ilegivel_fica_sem_conferir_e_nao_para_os_outros e o teste do corte em 200: vermelhos em ac7c0bd, verdes em f2bd5de (manual) | 2027-06-25 |
| ACH-03 | 2026-12-27T04:51:16Z | review | minor | resposta-parcial | Resposta com o kind certo, mas sem status ou contentDetails nos itens, tira músicas boas do ar (YouTubeVideos.cs:22-23 e 56). | teste:tests/Juker.IntegrationTests/Catalog/CheckUnreadableTests.cs | os casos de status e contentDetails falham sem a checagem das partes: vermelhos em ac7c0bd, verdes em f2bd5de (manual) | 2027-06-25 |
| ACH-04 | 2026-12-27T04:51:16Z | review | minor | trava-sem-teste | Nenhum teste falha sem a trava das importações na gravação da conferência (CheckSongsHandler.cs:61). | teste:tests/Juker.IntegrationTests/Catalog/CheckTogetherTests.cs | Conferencia_espera_a_vez_da_importacao_e_depois_e_gravada falha sem a trava (ea1f668; conferido pela revisão) (manual) | 2027-06-25 |
| ACH-05 | 2026-12-27T04:51:16Z | review | minor | volta-de-versao | Música gravada pela versão anterior nasce com checked_at no ano 1, e o painel mostraria um número absurdo de dias (migration DailyCheck, linha 20). | teste:tests/Juker.IntegrationTests/Catalog/CheckMigrationTests.cs | Musica_gravada_pela_versao_anterior_nasce_conferida_agora: vermelho em ac7c0bd, verde em 1bfc013 (manual) | 2027-06-25 |
| ACH-06 | 2026-12-27T04:51:16Z | review | minor | regra-sem-teste | Nenhum teste falha sem o DistinctBy: um vídeo repetido na resposta derrubaria a conferência (SongCheck.cs:17). | teste:tests/Juker.Modules.Catalog.UnitTests/SongCheckTests.cs | Video_repetido_na_resposta_conta_uma_vez_so falha sem o DistinctBy (ea1f668; conferido pela revisão) (manual) | 2027-06-25 |
| ACH-07 | 2026-12-27T05:40:27Z | review | minor | item-estranho-para-tudo | Item com JSON que o leitor recusa (emoji partido, título numérico) ainda derruba a resposta inteira, todo dia no mesmo ponto (YouTubeVideos.cs:41). | teste:tests/Juker.Modules.Catalog.UnitTests/CheckAnswerTests.cs | Item_que_o_leitor_recusa_e_ilegivel_e_nao_derruba_os_outros: vermelho em 38acdd7, verde em f2cd8b3 (manual) | 2027-06-25 |
| ACH-08 | 2026-12-27T05:40:27Z | review | minor | resposta-parcial | Vídeo que ninguém pediu, se legível, torna a resposta aproveitável: com os pedidos ilegíveis, os que faltaram saem do ar (CheckAnswer.cs:11). | teste:tests/Juker.Modules.Catalog.UnitTests/CheckAnswerTests.cs | Intruso_legivel_nao_faz_a_resposta_servir: vermelho em 38acdd7, verde em f2cd8b3 (manual) | 2027-06-25 |
| ACH-09 | 2026-12-27T05:40:28Z | review | minor | reprovado-tratado-como-ilegivel | Vídeo privado que vem sem contentDetails continua no ar até a TV falhar nele (YouTubeVideos.cs:56). Não tira música boa; aceitar junto com a DEC-01. | nenhum: Vídeo privado que venha sem a duração fica sem conferir e só sai do ar quando falhar na TV; efeito mostrado e aceito junto com a DEC-01 | aceito por thomas | 2027-06-25 |
| ACH-10 | 2026-12-27T05:40:28Z | review | minor | corte-vazio | Título cujo primeiro símbolo passa de 200 posições vira texto vazio no corte (SongCheck.cs:68-81). | teste:tests/Juker.Modules.Catalog.UnitTests/SongCheckTests.cs | Letra_com_acentos_demais_e_cortada_em_200_e_nao_some: vermelho em 38acdd7, verde em f2cd8b3 (manual) | 2027-06-25 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O Juker confere as músicas do catálogo no YouTube todo dia. Vídeo removido, privado ou impróprio sai do ar antes de falhar na TV, volta quando o YouTube diz que está bom, e título, artista e duração acompanham o YouTube, menos o que foi corrigido na planilha. `juker admin check-catalog` faz a conferência na hora e diz quantas saíram, voltaram e mudaram. Se o catálogo ficar mais de 7 dias sem conferência, o painel avisa.

### Como foi feito
Testes em `20f1126`, `c543ae4`, `462c9d4`, `8575d22`, `0567c01`, `5d7ca54`, `ee4c61d`, `ea1f668`, `ac7c0bd`, `f7793ba`, `b198f2a`, `38acdd7` e `1e31ba7`; código em `2b8820f`, `871b559`, `ad660e0`, `1bfc013`, `f2bd5de` e `f2cd8b3`.

- As regras são puras, em `Domain/`: `CheckTurn` (a vez), `SongCheck` (o que muda) e `CheckAnswer` (se a resposta serve).
- A tarefa diária e o comando usam o mesmo handler. A chamada ao YouTube não segura transação, e cada grupo de 50 é gravado com a trava das importações, só nas músicas que não mudaram no meio.
- Decisão DEC-01: vídeo com dados ilegíveis fica sem conferir e fora das contas, e os outros seguem. Se nenhum grupo trouxe vídeo pedido e legível, é falha, e ninguém sai do ar.
- A migration `DailyCheck` só soma colunas; a hora da conferência nasce igual à da importação.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | A busca ainda acha a primeira e não acha a segunda (guarda: passa antes da mudança) | PASS | `CheckWithoutKeyTests.cs`; CI 52078944628 do PR 46 |
| UT-01 | A tarefa leva A, D, E, C e o comando leva A, D, E, C, B; com 10.050 músicas de 25 horas, saem 200 grupos de 50, e as 50 que sobraram vêm primeiro na vez seguinte | PASS | `CheckTurnTests.cs`; CI 52078944628 do PR 46 |
| UT-02 | Estado, dados e conta são os da linha, a de 12 min continua tocando e o vídeo a mais não aparece em lugar nenhum | PASS | `CheckAnswerTests.cs`, `SongCheckTests.cs`; CI 52078944628 do PR 46 |
| UT-03 | Sai "Conferidas 312: 5 saíram, 1 voltou, 4 mudaram.", "Conferida 1: 1 saiu, 0 voltaram, 0 mudaram." e "Conferidas 0: 0 saíram, 0 voltaram, 0 mudaram." | PASS | `CheckSummaryTests.cs`; CI 52078944628 do PR 46 |
| UT-04 | INV-01 vale | PASS | `SongCheckPropertyTests.cs`; CI 52078944628 do PR 46 |
| UT-05 | Só o segundo e o terceiro mostram o texto, com "Faz 7 dias" e "Faz 45 dias", num elemento com `role="status"` | PASS | `CatalogWarningTests.cs`; CI 52078944628 do PR 46 |
| UT-06 | Dado o título "Evidências" e o artista "Ao Vivo" mostrados, quando o YouTube responde "Evidências (Ao Vivo)" e "Ao Vivo", então: sem último guardado, o título fica e… | PASS | `CorrectedTextTests.cs`; CI 52078944628 do PR 46 |
| IT-01 | Nada é perguntado; no dia seguinte vêm as seis boas, e nada muda, nem o título de A. No terceiro dia B vem com título "Nome Novo", canal e duração novos, C não vem, D… | PASS | `CheckAnswerTests.cs`, `CheckUnreadableTests.cs`, `DailyCheckTests.cs`; CI 52078944628 do PR 46 |
| IT-02 | Ela volta a tocar; tirada de novo, continua fora depois de mais duas tarefas; importada outra vez, toca, e depois de uma falha volta no dia seguinte | PASS | `CheckTogetherTests.cs`, `TvFailureCheckTests.cs`; CI 52078944628 do PR 46 |
| IT-03 | Dado 51 músicas, de `confereH001` a `confereH051`, importadas há 1 dia, quando a tarefa roda três vezes (agora, 24 horas depois e mais 10 horas depois), então: na… | PASS | `CheckTogetherTests.cs`, `CheckUnreadableTests.cs`, `InterruptedCheckTests.cs`; CI 52078944628 do PR 46 |
| IT-04 | Sai com 1 e "Falta a chave do YouTube (YouTube:ApiKey)."; quando roda seis vezes no segundo e as respostas são, nesta ordem, 403 `quotaExceeded`, 403 `forbidden`,… | PASS | `CheckCommandTests.cs`, `CheckTogetherTests.cs`, `CheckUnreadableTests.cs`; CI 52078944628 do PR 46 |
| IT-05 | Ela continua vetada no Rock e toca no Samba, com o mesmo tipo e no mesmo lugar; `GetHealthAsync` dá 6 e 5 no Rock, 6 e 4 no Samba, com `OldestCheck` igual à hora do… | PASS | `CatalogHealthTests.cs`, `CheckMigrationTests.cs`; CI 52078944628 do PR 46 |
| IT-06 | `/admin` mostra "Faz 8 dias que o catálogo não é conferido no YouTube. Avise quem instalou o Juker.", e `/admin/trecho` não; depois que `check-catalog` roda, com o… | PASS | `CatalogWarningTests.cs`; CI 52078944628 do PR 46 |
| E2E-01 | Vê "Faz {n} dias que o catálogo não é conferido no YouTube. Avise quem instalou o Juker.", com {n} de 8 ou mais, e o axe não acha violação; quando o YouTube falso… | PASS | `CatalogCheckTests.cs`; CI 52078944628 do PR 46 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — teto de 200 chamadas por conferência com 10.050 músicas (UT-01); falha do YouTube, falta de chave e de cota não mudam o catálogo (IT-03, IT-04 e CH-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Vídeo privado que venha sem a duração fica sem conferir em vez de sair do ar, até a TV falhar nele (ACH-09, aceito). Um vídeo ilegível por mais de 7 dias faz o painel avisar, mesmo com os outros em dia; o log mostra o código dele. Reimportar por uma versão antiga do Juker não zera as falhas na TV. A conferência com o YouTube de verdade é da SPEC-0044.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 46, com merge commit.

### Pendências
Vídeo privado que venha sem a duração fica sem conferir em vez de sair do ar, até a TV falhar nele (ACH-09, aceito). Um vídeo ilegível por mais de 7 dias faz o painel avisar, mesmo com os outros em dia; o log mostra o código dele. Reimportar por uma versão antiga do Juker não zera as falhas na TV. A conferência com o YouTube de verdade é da SPEC-0044.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| texto | 2026-12-29 | Vídeo com dados ilegíveis fica sem conferir; nenhuma resposta aproveitável, ou item sem `id`, é falha (DEC-01) | O texto passa a dizer o que o código já faz, na decisão confirmada em 27/12; nenhum comportamento muda | nenhuma | thomas, 2026-12-29 |
