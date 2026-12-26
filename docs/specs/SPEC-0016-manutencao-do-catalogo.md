---
id: SPEC-0016
title: Montar o catálogo a partir do YouTube
tier: full
type: feature
user_facing: false
security: [integracao, recurso-caro]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0015]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Catalog/Juker.Modules.Catalog/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "tests/Juker.TestKit/**", "tools/recordings/**", "docs/testing.md", "tests/Juker.IntegrationTests/Harness/FakeHttpServerTests.cs", "tests/Juker.IntegrationTests/Harness/ProcessConsole.cs"]
adrs: [ADR-0007, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:50521ef8c6edbf510c40568cdb651ed6ed05e6f9d1483876c5a54ba2d8d7c4dd;emendas=1
---

# SPEC-0016 — Montar o catálogo a partir do YouTube

## 1. Visão Geral
Digitar 300 músicas à mão levaria dias. Com este comando, quem instala o Juker aponta uma playlist ou um canal do YouTube e recebe a planilha pronta: título, canal, link e duração de cada vídeo. O que não tocaria na TV do bar já fica de fora, e o Juker conta quantos e por quê. A pessoa confere a planilha e só então a põe no catálogo.

## 2. Motivação & Escopo
**Motivação:** as playlists do bar já existem no YouTube. Ler uma playlist inteira quase não gasta a cota gratuita, enquanto a busca do YouTube só pode ser usada 100 vezes por dia. E é melhor descobrir antes da noite que um vídeo não toca fora do YouTube do que ver a TV pular a música.

**Objetivos (dentro do escopo):**
- Comando `youtube-csv`: escreve o CSV do `import-catalog` a partir de uma playlist ou de um canal.
- Deixar de fora o que não toca no bar e contar os motivos.
- Cliente da API do YouTube, com chave, tempo limite e nova tentativa, que a SPEC-0014 e a SPEC-0038 também vão usar.

**Não-objetivos (fora do escopo):**
- Gravar no catálogo: quem grava é o `import-catalog` (SPEC-0015), depois que uma pessoa olhou a planilha.
- Deduzir se o vídeo é clipe ou karaokê: a regra da API proíbe, e quem escolhe é a pessoa, em `--kind`.
- Buscar por texto (SPEC-0014) e conferir se os vídeos continuam no ar (SPEC-0038).
- Criar a chave e montar o catálogo de verdade: SPEC-0044.

## 3. Dependências
- **Implementações necessárias:** SPEC-0015 (formato do CSV, leitor de `tipo` e comando `import-catalog`). Por ela chegam os comandos de administração e o `RunAdminAsync` (SPEC-0034).
- **Contratos consumidos:** N/A — tudo o que esta spec usa já está implementado.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet, contra o servidor falso; a chave de verdade é da SPEC-0044.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O módulo Catalog tem o catálogo e o `import-catalog`; nada nele fala com o YouTube. Só `Juker.Modules.Catalog.Infrastructure` pode conhecê-lo (ADR-0007, ARQ-07).

**Decisão:** o cliente da API fica em `Infrastructure`, atrás de uma interface interna de nome neutro. O comando usa essa interface, decide o que fica de fora com uma função pura e escreve o CSV. Nada passa pelo banco.

**Justificativa:** a planilha no meio deixa a pessoa corrigir título, artista e tipo antes de a música aparecer para os clientes.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** gravar direto no catálogo (vídeo sem revisão apareceria para o cliente); usar `search.list` para achar as músicas (100 chamadas por dia, e o resultado muda a cada vez); biblioteca `Google.Apis.YouTube.v3` (três chamadas simples não pagam um pacote novo).

**ADRs:** ADR-0007 (fonte de vídeo trocável) e ADR-0024 (planilha a partir de canal ou playlist, sem `search.list`; tipo escolhido por uma pessoa). O limite de 5 s com 1 nova tentativa é do ADR-0018.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** cada chamada termina em até 5 s — IT-04.
- **Segurança:** a chave não aparece na saída, no erro nem no log — IT-05. O que vem em `--source` é lido como texto, nunca aberto — UT-01 e IT-03.
- **Privacidade e dados pessoais:** N/A — só dados públicos de vídeo; nada de cliente ou equipe.
- **Disponibilidade e resiliência:** com qualquer erro o CSV não sai pela metade: o stdout fica vazio — IT-03 e IT-04.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** cota gratuita: cada chamada gasta 1 das 10.000 unidades do dia; uma playlist de 200 vídeos pede 8 chamadas, e nenhum comando passa de 21, fora as repetidas; nenhuma busca — IT-01, IT-02 e IT-05.

## 6. Artefato A — Contrato
**Interface:** o comando `youtube-csv` e duas configurações, `YouTube:ApiKey` e `YouTube:BaseUrl`.
O CSV sai no stdout, no formato do `import-catalog` da SPEC-0015; a conta do que entrou e do que ficou de fora sai no stderr.
O comando só lê: não grava nada no banco nem no catálogo.
Título e canal saem como vieram do YouTube, e o tipo é sempre o que a pessoa escolheu.
Com erro, a saída é 1, o stdout fica vazio e o motivo sai no stderr.

```text
juker admin youtube-csv --source <link de playlist, link de canal ou @nome> --kind clipe|karaoke|letra|ao-vivo|outro [--limit 200] [--house]

$ juker admin youtube-csv --source "https://www.youtube.com/playlist?list=PLjukerTESTE01" --kind clipe --house > casa.csv
Escritas 187 músicas. Ficaram de fora 13: 8 sem permissão de tocar fora do YouTube, 3 acima de 10 min, 2 privadas.

$ head -2 casa.csv
titulo;artista;tipo;youtube;duracao;casa
Evidências (Ao Vivo);Chitãozinho & Xororó Oficial;clipe;https://youtu.be/abcDEF123_-;4:38;sim
```

**Opções**

| Opção | Aceita | Texto do erro |
|---|---|---|
| `--kind` | os cinco tipos, lidos como a coluna `tipo` da planilha ("Karaokê" vale, e no CSV sai `karaoke`) | "--kind aceita clipe, karaoke, letra, ao-vivo ou outro." |
| `--limit` | 1 a 500; sem ela, 200 | "--limit vai de 1 a 500." |
| `--source` | a tabela abaixo | "Não achei essa playlist ou canal." |
| `--house` | sem valor: põe `sim` na coluna `casa` de todas as linhas | — |

Vale o primeiro erro, nesta ordem, com a falta da chave logo depois de `--limit`. Sem `--source` ou `--kind`, quem recusa é o leitor de comandos (SPEC-0034), também com saída 1.

| `--source` | O que lê |
|---|---|
| `https://www.youtube.com/playlist?list=PLjukerTESTE01` · `youtube.com/watch?v=abcDEF123_-&list=PLjukerTESTE01` · `https://youtu.be/abcDEF123_-?list=PLjukerTESTE01` | a playlist |
| `https://www.youtube.com/channel/UCjukerTESTE02`, com ou sem `/videos` no fim | os vídeos do canal, pelo código |
| `@jukerteste` · `https://www.youtube.com/@jukerteste` · `http://m.youtube.com/@jukerteste/videos?x=1` | os vídeos do canal, pelo nome |
| código sem link · `jukerteste` sem `@` · `/c/jukerteste` · `/user/jukerteste` · link de um vídeo só · `https://vimeo.com/1` · `https://youtube.com.evil.com/playlist?list=PLjukerTESTE01` · `https://www.youtube.com@evil.com/playlist?list=PLjukerTESTE01` · vazio | recusa, sem chamar o YouTube |

Os endereços aceitos são os mesmos da coluna `youtube` na SPEC-0015. O código da playlist e o do canal têm só letras, números, `_` e `-`.

**O CSV**
- UTF-8 com BOM, para a planilha abrir com os acentos certos. Uma linha por vídeo, na ordem da playlist; no canal, do mais novo para o mais antigo.
- `titulo` é o título do vídeo; `artista`, o nome do canal; `tipo`, o de `--kind`; `youtube`, `https://youtu.be/{código}`, porque código solto a planilha pode ler como fórmula ou número; `duracao`, `m:ss`.
- Título ou canal que começa com `=`, `+`, `-`, `@` ou `'` ganha um `'` na frente, contra fórmula de planilha; o `import-catalog` tira. Quebra de linha e o caractere `U+FFFD` viram espaço, e os espaços das pontas saem: um título estranho não pode travar a planilha inteira.
- `--limit` é quantos itens da playlist são lidos, do primeiro em diante. Vídeo repetido na playlist sai uma vez só e não entra em nenhuma conta.

**O que fica de fora.** Cada vídeo conta só no primeiro motivo que vale para ele:

| Motivo | Na conta (com 1) |
|---|---|
| o `videos.list` não devolveu o vídeo, ou `privacyStatus` é `private`; o não listado (`unlisted`) entra | "privadas" ("1 privada") |
| `embeddable` falso, ou `contentDetails.contentRating.ytRating` igual a `ytAgeRestricted` (vídeo com restrição de idade) | "sem permissão de tocar fora do YouTube" |
| `regionRestriction.blocked` tem `BR`, ou `regionRestriction.allowed` existe e não tem `BR` | "bloqueadas no Brasil" ("1 bloqueada no Brasil") |
| `madeForKids` verdadeiro | "feitas para crianças" ("1 feita para crianças") |
| `liveBroadcastContent` é `live` ou `upcoming`, ou a duração é zero (`P0D`) ou não veio | "ao vivo agora" |
| mais de 10 min: 10:00 entra, 10:01 não | "acima de 10 min" |

Campo de sim ou não que não veio vale "não". No stderr os motivos vão do maior número para o menor; no empate, na ordem da tabela. Motivo sem nenhum vídeo não aparece. Com 1: "Escrita 1 música. Ficou de fora 1: 1 privada." Sem nada de fora, só "Escritas 187 músicas." Se nenhum vídeo serviu, a conta começa em "Escritas 0 músicas.", a saída é 0 e o CSV tem só o cabeçalho.

**Chamadas ao YouTube,** nesta ordem. Todas levam `key={YouTube:ApiKey}`, e nenhuma é `search`:

```text
GET {YouTube:BaseUrl}channels?part=contentDetails&forHandle=@jukerteste          (só para canal; pelo código: id=UCjukerTESTE02)
    lê items[0].contentDetails.relatedPlaylists.uploads: a playlist com os vídeos do canal · canal que não existe: 200 sem items
GET {YouTube:BaseUrl}playlistItems?part=contentDetails&playlistId={playlist}&maxResults=50[&pageToken={nextPageToken}]
    lê items[].contentDetails.videoId e nextPageToken · para no limite ou quando não vem nextPageToken
GET {YouTube:BaseUrl}videos?part=snippet,contentDetails,status&id={até 50 códigos separados por vírgula}
    lê items[] { id, snippet { title, channelTitle, liveBroadcastContent: none|live|upcoming },
      contentDetails { duration: "PT4M38S", contentRating { ytRating: ausente | "ytAgeRestricted" }, regionRestriction { allowed: ["BR"] | blocked: ["BR"] } },
      status { privacyStatus: public|unlisted|private, embeddable, madeForKids } } · a ordem pode ser outra; vídeo removido ou privado não vem
erro: { "error": { "code": 403, "errors": [{ "reason": "quotaExceeded" }] } }
```

- `YouTube:BaseUrl` termina em barra; sem ela na configuração, vale `https://www.googleapis.com/youtube/v3/`. Chave em branco é o mesmo que sem chave.
- Cada chamada tem 5 s, medidos pelo `TimeProvider`, com a nova tentativa dentro deles. Resposta 5xx ou falha de conexão ganha 1 nova tentativa, depois de uma espera sorteada de até 500 ms; só essa espera corre no relógio do sistema, porque com o relógio parado dos testes ela não acabaria. Resposta 4xx não se repete.

| O que aconteceu | Texto no stderr |
|---|---|
| sem `YouTube:ApiKey` (nenhuma chamada sai) | "Falta a chave do YouTube (YouTube:ApiKey)." |
| 403 com motivo `quotaExceeded` ou `dailyLimitExceeded` | "A cota de hoje do YouTube acabou. Tente amanhã." |
| 404, 403 com motivo `playlistItemsNotAccessible`, ou canal sem `items` | "Não achei essa playlist ou canal." |
| 400, 401 ou 403 com outro motivo | "O YouTube recusou a chave (YouTube:ApiKey). Confira se ela está certa e ativa." |
| 5xx duas vezes, sem conexão, mais de 5 s, 429, 403 com motivo `rateLimitExceeded`, ou resposta que não é o JSON esperado | "O YouTube não respondeu. Tente de novo." |

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. Pela ARQ-07, `CatalogModule` e o comando não podem citar tipo com "YouTube" no nome ou no namespace: a classe de `Infrastructure` que registra o cliente e as opções fica sem essa palavra nos dois. A planilha sai pelo `CsvHelper` 34, que mudou de API: `CsvWriter.Create(TextWriter, new CsvWriterOptions { Separator = ';' }, leaveOpen)`, com `WriteField` e `EndRecord`; não existe `NextRecord`. As gravações ficam em `tests/Juker.TestKit/Recordings/`, e o `README.md` dessa pasta passa a dizer que as `youtube-csv-*` são escritas à mão, com vídeos inventados. `tools/recordings/refresh-youtube.sh` ganha `channels` (`forHandle=@GoogleDevelopers`) e `playlistItems` com os parâmetros acima; rodar esse script exige chave e não faz parte desta spec.

**Liberdade de implementação:** nomes internos, arranjo de pastas dentro de `touches`, divisão das gravações em arquivos e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Playlist | 52 vídeos, 7 que não servem | 45 linhas na ordem da playlist, a conta dos 7 e 4 chamadas | IT-01, IT-05 |
| Da planilha ao catálogo | a saída vai direto para o `import-catalog` | 45 músicas importadas | IT-01 |
| Canal | pelo nome e pelo código | os vídeos do canal | UT-01, IT-02 |
| Limite e repetido | `--limit 3` com um vídeo repetido entre os três | 2 linhas; a página seguinte não é pedida | IT-02 |
| Playlist da casa | `--house` | `sim` em todas as linhas | IT-02 |
| O que fica de fora | cada linha da tabela de motivos | fora, contado só no primeiro motivo | UT-02 |
| A conta | números iguais, 1, nenhum de fora, nenhuma escrita | ordem, singular e frases da seção 6 | UT-03 |
| Título estranho | `;`, aspas, `=`, `'`, quebra de linha | o `import-catalog` lê o mesmo título | UT-04 |
| Endereço padrão | nenhuma configuração | `https://www.googleapis.com/youtube/v3/` e sem chave | UT-05 |
| `--source` recusado | última linha da tabela | "Não achei essa playlist ou canal.", sem chamada | UT-01, IT-03 |
| Opção inválida | `--kind show`; `--limit` 0, 501 e `x` | o texto da opção | IT-03 |
| Erro do YouTube | cada linha da tabela de erros | o texto da linha, saída 1 e stdout vazio | IT-03, IT-04, IT-05 |
| YouTube instável | 503 e depois 200 | funciona | IT-04 |
| Falta a chave | sem `YouTube:ApiKey`, ou em branco | "Falta a chave do YouTube (YouTube:ApiKey)." | IT-05 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | integracao | título `=HYPERLINK("http://evil.com")` ou com `;` e quebra de linha, para virar fórmula ou outra linha na planilha | sai como texto, numa linha só, e o `import-catalog` devolve o título original | regra do produto | UT-04, IT-01 |
| AB-02 | integracao | `--source` com link que imita o YouTube, para o servidor abrir outro endereço | recusado sem nenhuma chamada; o link verdadeiro passa | v5.0.0-2.2.1 | UT-01, IT-03 |
| AB-03 | integracao | procurar a chave na saída, no erro ou no log | a chave não aparece, e o comando funciona com ela | v5.0.0-13.3.1 | IT-05 |
| AB-04 | recurso-caro | `--limit 501`, ou canal com milhares de vídeos, para gastar a cota | recusado; com limite válido, para nele e não pede a página seguinte | v5.0.0-2.4.1 | IT-02, IT-03 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | o `import-catalog` lê do CSV o mesmo título e o mesmo canal, só sem os espaços das pontas e com espaço no lugar da quebra de linha | contrato (o CSV de um comando entra no outro) | 1 a 20 vídeos; textos de 1 a 100 caracteres com letra, acento, emoji, `;`, aspas, `=`, `+`, `-`, `@`, `'`, espaço e quebra de linha, com pelo menos uma letra | UT-04 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — comando novo; o `import-catalog` não muda e já tem testes.

### 7.2 Testes Unitários
- **UT-01** — Dado cada `--source` da tabela da seção 6, quando é lido, então os três primeiros grupos dão a playlist `PLjukerTESTE01`, o canal `UCjukerTESTE02` e o nome `@jukerteste`, e o último grupo não dá nada.
- **UT-02** — Dado vídeos bons mudados num campo só (não devolvido, `private`, `unlisted`, `embeddable` falso e ausente, `ytAgeRestricted`, `blocked` com BR, `allowed` sem BR, `allowed` com BR, `madeForKids` verdadeiro, `live`, `upcoming`, `P0D`, sem duração, `PT10M`, `PT10M1S`, `PT1H2M3S`) e um com `embeddable` falso e 12 min, quando a regra roda, então cada um cai no motivo da tabela, o último só em "sem permissão de tocar fora do YouTube", e passam o não listado, o de `allowed` com BR e o de `PT10M`, que sai "10:00"; `PT45S` sai "0:45".
- **UT-03** — Dado 187 escritas com 2 privadas, 8 sem permissão e 3 acima de 10 min; 45 com 3 sem permissão, 2 acima de 10 min, 1 privada e 1 feita para crianças; 1 com 1 privada; 187 sem nada de fora; e 0 com 5 privadas, quando a conta é escrita, então sai "Escritas 187 músicas. Ficaram de fora 13: 8 sem permissão de tocar fora do YouTube, 3 acima de 10 min, 2 privadas.", "Escritas 45 músicas. Ficaram de fora 7: 3 sem permissão de tocar fora do YouTube, 2 acima de 10 min, 1 privada, 1 feita para crianças.", "Escrita 1 música. Ficou de fora 1: 1 privada.", "Escritas 187 músicas." e "Escritas 0 músicas. Ficaram de fora 5: 5 privadas."
- **UT-04** — Dado listas de vídeos geradas pelo CsCheck, quando o CSV é escrito e lido pelo leitor do `import-catalog`, então INV-01 vale e o número de linhas é o de vídeos mais o cabeçalho.
- **UT-05** — Dado nenhuma configuração do YouTube, quando as opções são lidas, então o endereço é `https://www.googleapis.com/youtube/v3/` e não há chave.

### 7.3 Testes de Integração
- **IT-01** — Dado a playlist `PLjukerTESTE01` com 52 vídeos em duas páginas, 7 deles fora (3 com `embeddable` falso, 2 longos, 1 que o `videos.list` não devolve e 1 infantil) e um bom com o título `=HYPERLINK("http://evil.com")`, quando `youtube-csv --source "https://www.youtube.com/playlist?list=PLjukerTESTE01" --kind karaoke` roda, então saem o BOM, o cabeçalho e 45 linhas na ordem da playlist, com `karaoke` e `casa` vazia, o título da fórmula com `'` na frente, e o stderr do segundo caso do UT-03; essa saída, passada a `import-catalog --file -`, dá "Importadas 45 músicas (45 novas, 0 atualizadas)."
- **IT-02** — Dado o canal `@jukerteste`, de código `UCjukerTESTE02`, com os vídeos A, B, A e C na primeira página e um `nextPageToken` sem gravação, quando o comando roda com `--kind Karaokê --limit 3 --house` pelo nome, pelo link do nome e pelo link do código, então as três saídas são iguais: A e B, com `karaoke` e `sim`, e "Escritas 2 músicas."
- **IT-03** — Dado o servidor falso, quando o comando lê uma playlist que responde 404 `playlistNotFound` na primeira vez e 200 na segunda, uma com 403 `playlistItemsNotAccessible`, uma com 403 `quotaExceeded`, uma com 400 `badRequest`, uma com 403 `rateLimitExceeded`, uma com 200 e uma página HTML no corpo, e o canal `@ninguem`, sem `items`, então cada uma dá o texto da tabela, saída 1 e stdout vazio, e o 404 não é repetido. Com `YouTube:BaseUrl` numa porta fechada (`http://127.0.0.1:1/`), cada `--source` recusado dá "Não achei essa playlist ou canal.", `--kind show`, `--limit 0`, `--limit 501` e `--limit x` dão o texto da opção, e só um link válido dá "O YouTube não respondeu. Tente de novo."
- **IT-04** — Dado uma playlist que responde 503 e depois 200, uma que responde 503, 503 e depois 200, e uma cuja resposta demora 10 s, quando o comando lê cada uma, então a primeira funciona, a segunda dá "O YouTube não respondeu. Tente de novo.", e a terceira também, assim que o relógio falso passa de 5 s.
- **IT-05** — Dado um host sem `YouTube:ApiKey`, um com ela em branco e um com `chave-de-teste`, os três com um registrador de log em que cabe tudo, quando o comando lê a playlist do IT-01, uma com 403 `quotaExceeded` e uma com 403 `forbidden`, então os dois primeiros dizem "Falta a chave do YouTube (YouTube:ApiKey)."; no terceiro sai o CSV, "A cota de hoje do YouTube acabou. Tente amanhã." e "O YouTube recusou a chave (YouTube:ApiKey). Confira se ela está certa e ativa."; e `chave-de-teste` não aparece em stdout, stderr nem log, e o log tem exatamente 6 linhas de chamada: 4 da playlist do IT-01 (2 de `playlistItems` e 2 de `videos`) e 1 de cada recusa.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — não há tela; o caminho do YouTube ao catálogo está no IT-01, e o uso com chave de verdade é da SPEC-0044.

### 7.6 Outros
- N/A — a carga é limitada por `--limit`.

**Dublês e dados de teste:** nenhum módulo falso. O YouTube é o `FakeHttpServer` do TestKit, com gravações escritas à mão no formato da seção 6 e vídeos inventados, em `tests/Juker.TestKit/Recordings/youtube-csv-*.json`. O que as faz provar as chamadas:
- cada gravação exige todos os parâmetros, inclusive `key=chave-de-teste`; chamada diferente, ou página que não devia ser pedida, dá 404, e o comando falha. A mesma chamada repetida responde de novo, e por isso o IT-05 conta as linhas do log;
- valor com vírgula (`part` e `id`) precisa ir codificado (`%2C`): com a vírgula crua, o WireMock parte o valor em pedaços e a gravação não casa;
- o WireMock ignora parâmetro a mais; por isso a gravação com `pageToken` tem prioridade (`Priority`) sobre a da primeira página;
- 404 ou 503 na primeira vez e outra resposta na seguinte usam `Scenario`, `WhenStateIs` e `SetStateTo`; a demora usa `Delay`, e o teste adianta o relógio falso de 1 em 1 s até o comando acabar.

O host recebe `YouTube:ApiKey` e `YouTube:BaseUrl` (`{BaseUrl do FakeHttpServer}youtube/v3/`) por configuração, com o `UseSetting` do `JukerApiFactory` (SPEC-0034).

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006. Sem `YouTube:ApiKey`, o comando só avisa que ela falta, e o resto do Juker não muda.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** N/A — comando novo.
- **Observabilidade:** uma linha de log por chamada ao YouTube, com a operação, a duração e o resultado, sem a chave.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regras puras**
- [x] Red: UT-01 a UT-05 com a tag `SPEC-0016:<ID>`, falhando porque o leitor de `--source`, a regra do que fica de fora, a conta e o escritor do CSV não existem
- [x] Green: as quatro regras e as opções de configuração
- [x] Refactor e validação (G2/G3)

**Fase 2: cliente e comando**
- [x] Red: IT-01 a IT-05 e as gravações, falhando porque `youtube-csv` não existe
- [x] Green: cliente da API, comando `youtube-csv`, `README.md` das gravações e `refresh-youtube.sh`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 7/14: unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_playback exit 0 (verde: duration: 2s 409ms); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 42s 842ms); e2e exit 0 (verde: duration: 31s 884ms); arquitetura exit 0 (verde: duration: 2s 900ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — a604904 | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:42.77); suíte completa (tools/recordings/refresh-youtube.sh sem suíte): test exit 0 (duration: 1m 44s 191ms); lint exit 0 () — e4f0fef | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 2s 902ms) — e4f0fef | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em e4f0fef (0 blocker, 0 major; minors anotados) — e4f0fef | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:39.35); test exit 0 (duration: 1m 47s 210ms); test_integration exit 0 (duration: 1m 48s 079ms); test_e2e exit 0 (duration: 27s 448ms); arch_test exit 0 (duration: 2s 919ms); security_scan exit 0 ([90m11:00PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 84f422f | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 4e37b17 (árvore suja) | 2026-12-25 |

### Histórico de reprovações
- G4 FAIL 2026-12-25 — a suíte de integração trava: cada FakeHttpServer troca o Console.OutputEncoding do processo e entra em impasse com o log dos hosts (ACH-01) — d194141
- G4 PASS 2026-12-25 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T01:31:42Z | review | major | teste-trava-suite | tests/Juker.TestKit/FakeHttpServer.cs:23: cada servidor falso cria o WireMockConsoleLogger, que troca o Console.OutputEncoding do processo e entra em impasse com o log dos hosts; a suíte de integração para | teste:tests/Juker.IntegrationTests/Harness/FakeHttpServerTests.cs | falha sem a correção e também só com o WireMockNullLogger; com ela passa (dc5bcae). Revisor: 6 threads no console e 150 servidores não acabam em 60 s sem a correção e acabam em 5 s com ela (manual) | 2027-06-23 |
| ACH-02 | 2026-12-26T01:31:42Z | review | minor | teste-instavel | SheetUnstableTests.cs:73, 86 e 104 dependem de cerca de 1,5 s de folga no relógio real | teste:tests/Juker.IntegrationTests/Catalog/SheetUnstableTests.cs | o teste segura e solta cada resposta, sem Delay (5c75f2f); falha com limite de 4,5 s, de 5,1 s, no relógio do sistema e com 5 s novos na segunda tentativa (manual) | 2027-06-23 |
| ACH-03 | 2026-12-26T01:31:42Z | review | minor | teste-limite-frouxo | SheetFromChannelTests.cs:92: o teto de páginas só é provado com playlist; MaxPages = 20 ainda passaria | teste:tests/Juker.IntegrationTests/Catalog/SheetFromChannelTests.cs | MaxPages = 20 faz 2 testes falharem, com 20 chamadas (5c75f2f) (manual) | 2027-06-23 |
| ACH-04 | 2026-12-26T01:31:42Z | review | minor | teste-nao-prova | SheetUnstableTests.cs:39: o SocketsHttpHandler pode repetir sozinho a chamada cuja conexão caiu, e o teste passaria sem a nossa nova tentativa | teste:tests/Juker.IntegrationTests/Catalog/SheetUnstableTests.cs | sem 'Status is null or' em CanRetry o teste falha 8 de 8 vezes: a nova tentativa provada é a nossa (manual) | 2027-06-23 |
| ACH-05 | 2026-12-26T01:31:43Z | review | minor | spec-lacuna | YouTubeVideoLists.cs:73: se o teto de 10 páginas chega antes do --limit, a planilha sai mais curta sem avisar. A spec pede o limite de itens e no máximo 21 chamadas, sem texto para o caso. Conferir na SPEC-0044, com o YouTube de verdade |  |  |  |
| ACH-06 | 2026-12-26T01:54:24Z | review | minor | teste-limite-frouxo | SheetFromChannelTests.cs:95 confere que não passa de 10 páginas, mas não que chega a 10: com MaxPages = 3 nada falharia. Esperado: igual a 10 |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Dá para montar o catálogo do bar a partir de uma playlist ou de um canal do YouTube. O comando `juker admin youtube-csv` lê os vídeos e escreve uma planilha com título, artista, tipo, link e duração, pronta para a pessoa corrigir e importar. Ficam de fora, com a conta de cada motivo, os vídeos que não funcionariam na TV: privados, sem permissão de tocar fora do YouTube, com restrição de idade, bloqueados no Brasil, feitos para crianças, ao vivo ou com mais de 10 minutos.

### Como foi feito
Testes em `e0ba38d` (esqueleto), `130e9f0`, `01541ec`, `5b4ff03`, `1262451`, `dc5bcae` e `5c75f2f`; código em `a7d79dc`, `39dd367`, `7f6e10b` e `6ec541c`.

- Só `Infrastructure` conhece o YouTube; o que fica de fora e a conta são funções puras.
- A planilha só sai quando tudo deu certo: com erro no meio, o stdout fica vazio.
- Resposta sem título, canal, código ou duração reconhecível vale como resposta inválida, e a planilha inteira é recusada.
- O `touches` ganhou `docs/testing.md`, para o guia citar as gravações novas. O contrato não mudou.
- Tudo foi testado contra um servidor falso, sem chave e sem internet.
- A primeira verificação travou: cada servidor falso trocava a saída de texto do processo e entrava em impasse com o log dos hosts. Corrigido em `dc5bcae`, só nos testes, e reproduzido pela revisão sem a correção. Por isso o `touches` ganhou a prova em `Harness`.
- Sonda da revisão: a chave não vazou em 12 casos raros, inclusive redirecionamento e traces.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Os três primeiros grupos dão a playlist `PLjukerTESTE01`, o canal `UCjukerTESTE02` e o nome `@jukerteste`, e o último grupo não dá nada | PASS | `VideoListLinkTests.cs`; CI 51880992583 do PR 35 |
| UT-02 | Cada um cai no motivo da tabela, o último só em "sem permissão de tocar fora do YouTube", e passam o não listado, o de `allowed` com BR e o de `PT10M`, que sai… | PASS | `LeftOutTests.cs`; CI 51880992583 do PR 35 |
| UT-03 | Sai "Escritas 187 músicas. Ficaram de fora 13: 8 sem permissão de tocar fora do YouTube, 3 acima de 10 min, 2 privadas.", "Escritas 45 músicas. Ficaram de fora 7: 3… | PASS | `SheetSummaryTests.cs`; CI 51880992583 do PR 35 |
| UT-04 | INV-01 vale e o número de linhas é o de vídeos mais o cabeçalho | PASS | `SheetWriterTests.cs`; CI 51880992583 do PR 35 |
| UT-05 | O endereço é `https://www.googleapis.com/youtube/v3/` e não há chave | PASS | `YouTubeOptionsTests.cs`; CI 51880992583 do PR 35 |
| IT-01 | Saem o BOM, o cabeçalho e 45 linhas na ordem da playlist, com `karaoke` e `casa` vazia, o título da fórmula com `'` na frente, e o stderr do segundo caso do UT-03;… | PASS | `SheetFromPlaylistTests.cs`; CI 51880992583 do PR 35 |
| IT-02 | As três saídas são iguais: A e B, com `karaoke` e `sim`, e "Escritas 2 músicas." | PASS | `SheetFromChannelTests.cs`; CI 51880992583 do PR 35 |
| IT-03 | Cada uma dá o texto da tabela, saída 1 e stdout vazio, e o 404 não é repetido. Com `YouTube:BaseUrl` numa porta fechada (`http://127.0.0.1:1/`), cada `--source`… | PASS | `SheetRefusedTests.cs`; CI 51880992583 do PR 35 |
| IT-04 | A primeira funciona, a segunda dá "O YouTube não respondeu. Tente de novo.", e a terceira também, assim que o relógio falso passa de 5 s | PASS | `SheetUnstableTests.cs`, `FakeHttpServerTests.cs`; CI 51880992583 do PR 35 |
| IT-05 | Os dois primeiros dizem "Falta a chave do YouTube (YouTube:ApiKey)."; no terceiro sai o CSV, "A cota de hoje do YouTube acabou. Tente amanhã." e "O YouTube recusou a… | PASS | `SheetKeyTests.cs`; CI 51880992583 do PR 35 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — cada chamada termina em até 5 s (IT-04); a chave não aparece na saída, no erro nem no log (IT-05); 52 vídeos pedem 4 chamadas, e nenhum comando passa de 21 (IT-02 e IT-05)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. O uso com chave de verdade é a SPEC-0044, que depende da chave do YouTube. Conferir lá também: se o teto de 10 páginas chega antes do `--limit`, a planilha sai mais curta sem avisar.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 35, com merge commit.

### Pendências
Nenhuma spec nova. O uso com chave de verdade é a SPEC-0044, que depende da chave do YouTube. Conferir lá também: se o teto de 10 páginas chega antes do `--limit`, a planilha sai mais curta sem avisar.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Saem a semeadura por busca, a nota de qualidade e a atualização de 30 dias (vai para a SPEC-0038); entra o comando youtube-csv, que lê playlist ou canal e escreve a planilha do import-catalog, com os motivos do que ficou de fora | Semear por busca gastaria a cota de 100 buscas por dia; ler playlist ou canal custa 2 unidades a cada 50 vídeos e deixa a escolha com uma pessoa | SPEC-0014, SPEC-0036, SPEC-0044 | thomas, 2026-12-24 |
