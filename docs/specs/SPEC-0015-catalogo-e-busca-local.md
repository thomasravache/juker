---
id: SPEC-0015
title: Catálogo: importar e buscar
tier: full
type: feature
user_facing: false
security: [upload]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0011, SPEC-0032, SPEC-0034]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Catalog/Juker.Modules.Catalog/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**"]
adrs: [ADR-0004, ADR-0007, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:6555fd27057534c7f4022b156a5cd7d22b7233cf6795086d20542fcffba4e92f;emendas=1
---

# SPEC-0015 — Catálogo: importar e buscar

## 1. Visão Geral
As músicas do bar vêm de uma planilha: título, artista, tipo e link do vídeo. Se uma linha estiver errada, nada entra e o Juker diz qual é. A mesma planilha monta a playlist da casa, que toca quando ninguém pede. No celular, o cliente acha a música sem acento, pelo nome do artista ou com uma letra trocada.

## 2. Motivação & Escopo
**Motivação:** sem catálogo não há o que pedir nem o que tocar. Quem instala monta a lista de uma vez, numa planilha; cadastrar música por música numa tela levaria dias. E quem procura no celular, de pé e com pressa, erra letra e não põe acento.

**Objetivos (dentro do escopo):**
- Comando `import-catalog`: põe e atualiza músicas a partir de um arquivo CSV, tudo ou nada.
- Playlist da casa de cada bar, na ordem do arquivo.
- Busca por título e artista que ignora acento, maiúscula e pontuação e perdoa um erro de digitação.
- Vídeo que não toca mais, para todos os bares, e música vetada num bar só.
- No log, a lista do que procuraram e não acharam.

**Não-objetivos (fora do escopo):**
- Fazer o CSV a partir de uma playlist do YouTube (SPEC-0016) e conferir se os vídeos ainda existem (SPEC-0038).
- Telas: a busca é da SPEC-0024 e o botão "Não tocar mais aqui" é da SPEC-0023.
- Escolher qual música da casa toca agora: SPEC-0018.
- Apagar música do catálogo: no piloto, o bar veta a que não quer.

## 3. Dependências
- **Implementações necessárias:** SPEC-0011 (`IVenuesModule` de verdade: o `import-catalog` o recebe no construtor, e sem ele nenhum comando do Juker roda), SPEC-0032 (tipos de `ICatalogModule` e pacotes) e SPEC-0034 (comandos, `RunAdminAsync` e banco atualizado na subida). Por elas chega o kit da SPEC-0033.
- **Contratos consumidos:** N/A — tudo o que esta spec usa já está implementado.
- **Pré-requisitos externos:** N/A — sem conta, chave ou serviço de fora.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O módulo Catalog é uma casca: `CatalogModule.cs` não registra nada e o `.csproj` só referencia o próprio `.Contracts`. Valem o ADR-0004 (um schema e um `DbContext` por módulo) e o ADR-0007 (fonte de vídeo trocável).

**Decisão:** `CatalogDbContext` com três tabelas: `media`, `house_playlist` e `media_bans`. `media` é um catálogo só para todos os bares (não é `ITenantScoped`); as outras duas têm `VenueId`. Ler o CSV e decidir a busca são funções C# puras, em `Domain/`. O banco entrega as músicas que tocam no bar, e a função escolhe e ordena.

**Justificativa:** com alguns milhares de músicas, ler todas custa poucos milissegundos, e a regra da busca fica provada por tabela e por entradas geradas, sem banco.

**Desvio do padrão existente:** o ADR-0004 prevê `pg_trgm` para a busca. Aqui ele não é usado: semelhança por trigrama não garante a regra da seção 6 ("rcok" e "rock" têm 1 trigrama em comum entre 9). Nenhuma migration precisa criar a extensão.

**Alternativas descartadas:** busca só no banco, com `pg_trgm` (motivo acima); um catálogo por bar (o mesmo vídeo teria várias cópias, e o veto já resolve a diferença entre bares); importar as linhas boas e pular as ruins (ninguém percebe o que ficou de fora).

**ADRs:** ADR-0004, ADR-0007 e ADR-0024 (catálogo do bar antes da busca no YouTube; tipo escolhido por uma pessoa).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** até 5.000 músicas por arquivo; com 5.000 no catálogo, uma busca responde em menos de 1 s, fora a primeira depois da subida — IT-07.
- **Segurança:** o arquivo é conferido pelo conteúdo, e o texto buscado nunca vira comando do banco — IT-03 e IT-04.
- **Privacidade e dados pessoais:** a linha de log da busca leva o bar e o texto; comanda e aparelho nem chegam ao módulo — IT-05.
- **Disponibilidade e resiliência:** arquivo recusado não muda nada, e importar o mesmo arquivo duas vezes dá o mesmo catálogo — IT-02 e IT-03.
- **Acessibilidade (UI):** N/A — sem tela nesta spec.
- **Custo:** N/A — sem serviço pago e sem chamada à internet.

## 6. Artefato A — Contrato
**Interface:** o comando `import-catalog` e a implementação de `ICatalogModule`, com os tipos da SPEC-0032.
O catálogo é um só para todos os bares; a playlist da casa e o veto são de cada bar.
Importar é tudo ou nada: com um erro, nada muda e a saída diz a linha e o motivo.
A busca ignora acento, maiúscula e pontuação, perdoa um erro de digitação e só mostra o que toca naquele bar.
O que o comando grava vale na leitura seguinte, com o Juker no ar e sem reiniciar.

```text
juker admin import-catalog --file musicas.csv|- [--venue rock]        (- lê da entrada)

titulo;artista;tipo;youtube;duracao;casa
Evidências;Chitãozinho & Xororó;clipe;https://www.youtube.com/watch?v=abcDEF123_-;4:38;sim
Evidências (Karaokê);Canal do Karaokê;karaoke;kar4OKEvid0;4:41;
"Doce Menina; ao vivo";"Trio ""Boa Praça""";ao-vivo;https://youtu.be/doceMenina1;5:56;sim
Back In Black;AC/DC;clipe;backINblack;4:15;
Tempo Perdido;Legião Urbana;letra;https://www.youtube.com/shorts/tempoPerd1d;5:02;sim
```

**O arquivo**
- UTF-8, com ou sem BOM; separador `;`; aspas opcionais, e aspas dentro de aspas são dobradas. Aspas no meio de um campo que não começa com elas valem como texto.
- Cada linha do arquivo é uma música: quebra de linha dentro de aspas não vale. Linha em branco, ou só com `;`, é pulada, mas conta na numeração. A linha 1 é o cabeçalho.
- Espaço nas pontas de cada campo sai. Cabeçalho, `tipo` e `casa` não diferenciam maiúscula nem acento ("Karaokê" e "SIM" valem).
- `tipo`: `clipe` (`Clip`), `karaoke` (`Karaoke`), `letra` (`Lyric`), `ao-vivo` (`Live`) ou `outro` (`Other`).
- `duracao`: `m:ss` ou `h:mm:ss`, com ou sem zero na frente, acima de zero; minutos e segundos até 59.
- `youtube`: o código do vídeo (11 letras, números, `_` ou `-`) ou um link de `youtube.com`, `www.youtube.com`, `m.youtube.com` ou `music.youtube.com` com `/watch?v=` ou `/shorts/`, ou de `youtu.be/`. Vale com `http://` ou sem nada na frente, e o que vem depois do código é ignorado.
- Um `'` no começo do título ou do artista, antes de `=`, `+`, `-`, `@` ou outro `'`, é proteção contra fórmula de planilha e sai.

**O que a importação faz**
- Vídeo novo entra. Vídeo que já existe continua com o mesmo `MediaId`, recebe os dados do arquivo e volta a tocar se estava fora do ar. O veto de cada bar continua. Cada música guarda a hora da última importação, lida do `TimeProvider`; é dela que a SPEC-0038 parte. Música que não está no arquivo fica como estava.
- Com `--venue` e pelo menos uma linha `sim`, a playlist da casa daquele bar vira exatamente a do arquivo, na ordem dele. Sem nenhuma linha `sim`, ela não muda.
- Deu certo: saída 0 e, no stdout, "Importadas 312 músicas (45 novas, 267 atualizadas). Playlist da casa: 40." O último número é o tamanho da playlist depois da importação, contando a música vetada; sem `--venue`, essa frase não aparece. Só o número 1 pede singular: "Importada 1 música (1 nova, 0 atualizadas)." Número sem ponto de milhar.
- Deu errado: saída 1, stdout vazio, o motivo no stderr e nada gravado.

Erro do arquivo: vale só o primeiro, nesta ordem, e as linhas não são listadas.

| Erro do arquivo | Texto |
|---|---|
| não existe ou não abre (aparece o caminho como foi digitado) | "Não consegui ler o arquivo musicas.csv." |
| mais de 5.000 músicas, ou mais de 5 milhões de caracteres (a leitura para ali) | "O arquivo passa do limite de 5.000 músicas ou 5 MB." |
| conteúdo que não é UTF-8; na entrada `-`, o caractere trocado `U+FFFD` | "O arquivo não está em UTF-8. Salve a planilha como CSV UTF-8." |
| vazio, ou com a primeira linha diferente do cabeçalho | "A primeira linha precisa ser esta: titulo;artista;tipo;youtube;duracao;casa" |
| nenhuma música depois do cabeçalho | "O arquivo não tem nenhuma música." |
| linha `sim` sem `--venue` | "A coluna casa precisa de --venue." |
| `--venue` de um bar que não existe | "Não achei esse bar." |

Erro de linha: cada linha mostra só o primeiro, nesta ordem. Saem as 20 primeiras linhas com erro e, no fim, "Nada foi importado: 27 linhas com erro." (com uma, "1 linha com erro").

| A linha 5 tem | Texto |
|---|---|
| aspas abertas que não fecham | "Linha 5: aspas sem fechar." |
| 5 colunas | "Linha 5: são 6 colunas, e esta tem 5." |
| título vazio | "Linha 5: falta o título." |
| título com 201 letras | "Linha 5: título com mais de 200 letras." |
| artista vazio | "Linha 5: falta o artista." |
| artista com 201 letras | "Linha 5: artista com mais de 200 letras." |
| tipo `show` | "Linha 5: tipo inválido. Use clipe, karaoke, letra, ao-vivo ou outro." |
| código ou link que não serve, ou vazio | "Linha 5: vídeo do YouTube inválido." |
| duração `4:75` | "Linha 5: duração inválida." |
| casa `x` | "Linha 5: a coluna casa aceita só sim ou vazio." |
| o mesmo vídeo da linha 3 | "Linha 5: vídeo repetido, já está na linha 3." |

**Busca (`SearchAsync`)**
1. O texto perde os espaços das pontas. Com menos de 2 caracteres, volta vazio; acima de 80, valem os 80 primeiros.
2. Palavra é uma sequência de letras e números, sem acento e em minúsculas; todo o resto separa palavras, e número conta como letra. Na música, pedaços sem espaço entre eles também valem juntos: "AC/DC" tem `ac`, `dc` e `acdc`. Texto sem nenhuma palavra volta vazio.
3. A palavra digitada acha a música se o título ou o artista tem a mesma palavra; uma palavra que começa com ela, a partir de 3 letras; ou, a partir de 4 letras, uma palavra com um erro só: letra trocada, a mais, a menos, ou duas vizinhas invertidas.
4. Entram as músicas com todas as palavras digitadas e, depois delas, as que têm pelo menos metade das palavras, sendo uma delas de 4 letras ou mais. Palavra digitada duas vezes conta uma.
5. Ordem: mais palavras achadas; mais palavras iguais, sem erro nem pedaço; título; artista; tipo, na ordem de `MediaKind`; código do vídeo. Título e artista em ordem alfabética, sem acento nem maiúscula. Saem até 20.
6. Só entra o que toca neste bar (`Playable`) e tem até `MaxVideoDuration` (com 10 min, 10:00 passa e 10:01 não). `karaokeOnly` deixa só o tipo `Karaoke`.
7. Nada achado com um texto que tem palavras: uma linha de log de informação, "busca sem resultado", com o bar, o texto e se era só karaokê. É a lista do que falta no catálogo.

Catálogo dos exemplos: "Evidências" (Chitãozinho & Xororó), "Evidências (Karaokê)" (Canal do Karaokê, tipo `karaoke`), "Fio de Cabelo" (Chitãozinho & Xororó), "Boate Azul" (Bruno & Marrone), "Grenade" (Bruno Mars), "Back In Black" (AC/DC), "We Will Rock You" (Queen), "Tempo Perdido" (Legião Urbana), "Só Hoje" (Jota Quest) e "Don't Stop Believin'" (Journey).

| Texto digitado | Acha, nesta ordem | Não acha |
|---|---|---|
| `evidencias` · `EVIDÊNCIAS!` | "Evidências", "Evidências (Karaokê)" | as outras oito |
| `evidensias` · `eviencias` · `evidenncias` · `evidnecias` (um erro) | as mesmas duas | as outras oito |
| `evidensia` (dois erros: `s` no lugar de `c` e falta o `s` final) | nada | "Evidências" |
| `evi` | as mesmas duas | com `ev`, nada: começo de palavra só a partir de 3 letras |
| `evidencias` só em karaokê | "Evidências (Karaokê)" | "Evidências" |
| `evidencias xororo` | "Evidências", "Evidências (Karaokê)", "Fio de Cabelo" | as que não têm nenhuma das duas palavras |
| `evidencias ze neto` | nada | "Evidências": tem 1 das 3 palavras, menos da metade |
| `bruno marrone` | "Boate Azul", "Grenade" | — |
| `acdc` · `ac dc` · `AC/DC` | "Back In Black" | — |
| `rcok` · `roc` | "We Will Rock You" | com `rok`, nada: erro só é perdoado a partir de 4 letras |
| `so hoje` · `dont stop` · `tempo perdido legiao` | "Só Hoje" · "Don't Stop Believin'" · "Tempo Perdido" | — |
| `legiaourbana` | nada | "Tempo Perdido": palavras coladas não são um erro só |
| `a` · `!!` · `%` · `_` | nada, sem linha de log | — |

**O resto de `ICatalogModule`**
- Toda música sai com `Provider` "youtube" e `Thumbnail` `https://i.ytimg.com/vi_webp/{ExternalId}/mqdefault.webp`.
- `FindAsync`: acha também a que não toca, com `Playable` falso (fora do ar ou vetada neste bar). A duração não conta. ID desconhecido devolve nulo.
- `GetHousePlaylistAsync`: na ordem do arquivo, só o que toca neste bar. O limite de duração não vale aqui: a playlist é escolha do bar.
- `MarkUnplayableAsync`: a música sai do ar em todos os bares até ser importada de novo. `SetBannedAsync`: veta ou libera só naquele bar; liberada, volta ao mesmo lugar da playlist. Nas duas, repetir ou mandar um ID desconhecido não muda nada e não é erro.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. `CatalogModule.cs` registra o `DbContext`, o comando e `ICatalogModule`. O `.csproj` do módulo ganha `Juker.Infrastructure`, `Juker.Modules.Venues.Contracts`, `CsvHelper` e `Microsoft.EntityFrameworkCore.Design` (`PrivateAssets="all"`). O `DbContext` precisa de uma `IDesignTimeDbContextFactory`: é por ela que o `dotnet ef` e o banco modelo dos testes acham a migration. `Juker.Modules.Catalog.UnitTests` ganha `CsCheck` e perde `JukerAllowZeroTests`. O `CsvHelper` 34 mudou de API, e os padrões dele contrariam esta seção: leia com `CsvReader.Create(TextReader, new CsvReaderOptions { Separator = ';', HasHeader = false, SkipEmptyLines = false, AllowLineBreaksInQuotes = false, TrackLineNumbers = true, OnMalformedRecord = … }, leaveOpen)`. `LineNumber` é a linha do arquivo; `LineBreakInQuotes` e `UnterminatedQuote` são "aspas sem fechar", e os outros motivos não são erro.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Importar para um bar | arquivo de exemplo com `--venue rock` | 5 músicas novas e playlist da casa com 3, na ordem do arquivo | UT-01, IT-01 |
| Jeitos de escrever o arquivo | BOM, `\r\n`, cabeçalho em maiúsculas, linha em branco, `;` e aspas dentro de aspas, `'` de proteção | lido igual | UT-01 |
| Ler da entrada | `--file -` | igual ao arquivo | IT-02 |
| Vídeo que já existe | outro título, e a música estava fora do ar | mesmo `MediaId`, dados e hora da importação novos, e volta a tocar | IT-02 |
| Reimportar música vetada | veto no Bar do Rock | continua vetada lá | IT-02 |
| Trocar a playlist da casa | duas linhas `sim`, em outra ordem | vira exatamente as duas | IT-02 |
| Arquivo sem linha `sim` | com e sem `--venue` | a playlist não muda; com `--venue`, a saída mostra o tamanho atual | IT-02 |
| Linha com erro | cada caso da tabela de linhas | o texto daquela linha, saída 1 e nada gravado | UT-02, IT-03 |
| Muitas linhas com erro | 27 linhas erradas | as 20 primeiras e "Nada foi importado: 27 linhas com erro." | UT-02 |
| Arquivo recusado | cada caso da tabela do arquivo | o texto do caso, saída 1 e nada gravado | UT-03, IT-03, IT-07 |
| Código e link do vídeo | tabela do UT-04 | o código de 11 caracteres, ou vídeo inválido | UT-04 |
| Buscar | tabela de buscas | as músicas e a ordem da tabela | UT-05 |
| Só o que toca neste bar | fora do ar, vetada, longa demais, só karaokê, mais de 20 | fica de fora; só karaokê; 20 | IT-04 |
| Nada achado | `wando` | vazio e uma linha no log | IT-05 |
| Texto sem o que buscar | `a`, `!!` | vazio, sem linha no log | UT-05, IT-05 |
| Achar pelo ID | música fora do ar; ID desconhecido | `Playable` falso; nulo | IT-06 |
| Vetar e liberar | no Bar do Rock, duas vezes seguidas | some só no Rock; liberada, volta ao mesmo lugar | IT-06 |
| Vídeo que não toca mais | `MarkUnplayableAsync` | some da busca e da playlist nos dois bares | IT-06 |
| Música longa na playlist da casa | 12 min, num bar com limite de 10 | continua na playlist | IT-06 |
| Catálogo cheio | 5.000 músicas | importa, e a segunda busca responde em menos de 1 s | IT-07 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | upload | planilha `.xlsx` com o nome trocado para `musicas.csv` | recusada pelo conteúdo, com o texto do UTF-8 e nada gravado; o CSV de verdade entra | v5.0.0-5.2.2 | IT-03 |
| AB-02 | upload | arquivo com 5.001 músicas, ou com uma linha sem fim | recusado, com nada gravado; com 5.000, entra | v5.0.0-5.2.1 | UT-03, IT-07 |
| AB-03 | upload | link que imita o YouTube, como `https://www.youtube.com@evil.com/watch?v=abcDEF123_-` | "vídeo do YouTube inválido." e nada gravado; o link verdadeiro entra | v5.0.0-2.2.1 | UT-04, IT-03 |
| AB-04 | upload | título `<script>alert(1)</script>`, e busca por `%`, `_` ou `' or 1=1 --` para listar tudo | o título é guardado e devolvido como texto, e essas buscas não acham nada; `alert` acha a música | regra do produto | IT-04 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | a música é achada pelo próprio título com um erro numa palavra, se ela continua com 4 letras ou mais | regra de negócio: um dedo torto não esconde a música | títulos de 1 a 6 palavras de 1 a 12 letras, com acento, número, maiúscula e pontuação; os quatro tipos de erro, em qualquer posição | UT-06 |
| INV-02 | trocar maiúsculas, tirar acentos ou trocar uma pontuação por outra no texto digitado não muda o resultado | regra de negócio | os mesmos títulos; pontuação entre `-/.,!?'` | UT-07 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — o módulo está vazio; não há comportamento entregue para prender.

### 7.2 Testes Unitários
- **UT-01** — Dado o CSV de exemplo com BOM, `\r\n`, cabeçalho em maiúsculas, "Karaokê" e "SIM" no lugar de `karaoke` e `sim`, `04:38` no lugar de `4:38`, uma linha em branco e uma só com `;`, quando é lido, então saem as 5 músicas na ordem, com os códigos `abcDEF123_-`, `kar4OKEvid0`, `doceMenina1`, `backINblack` e `tempoPerd1d`, a terceira com título "Doce Menina; ao vivo" e artista `Trio "Boa Praça"`; os títulos `'=Soma`, `'Til I Collapse` e `Bolero "Ao Vivo"`, sem aspas em volta, saem `=Soma`, `'Til I Collapse` e `Bolero "Ao Vivo"`.
- **UT-02** — Dado um arquivo com um erro por linha, cobrindo a tabela de linhas, as durações `4:75`, `0:00`, `60:00`, `4:5`, `4`, `-1:00` e vazia, e uma linha com tipo e duração errados, quando é lido, então cada linha traz o texto da tabela com o próprio número, a de dois erros traz só o do tipo, e `0:01`, `59:59` e `1:02:03` passam; com 27 linhas erradas, saem 20 e "Nada foi importado: 27 linhas com erro.", e com uma, "Nada foi importado: 1 linha com erro."
- **UT-03** — Dado um texto vazio, um com a primeira linha `titulo,artista`, um só com o cabeçalho, um com `U+FFFD` no lugar de `ê` e um com 5.000.001 caracteres sem quebra de linha, quando são lidos, então cada um devolve só o texto da tabela do arquivo.
- **UT-04** — Dado o código `abcDEF123_-` sozinho e os links `https://www.youtube.com/watch?v=abcDEF123_-`, `youtube.com/watch?list=PL1&v=abcDEF123_-&t=42s`, `http://m.youtube.com/watch?v=abcDEF123_-`, `https://music.youtube.com/watch?v=abcDEF123_-&si=x`, `https://youtu.be/abcDEF123_-?si=x` e `https://www.youtube.com/shorts/abcDEF123_-`, quando são lidos, então todos dão `abcDEF123_-`; e código com 10 ou 12 caracteres, `/playlist?list=PL1`, `/embed/abcDEF123_-`, `/watch` sem `v`, `https://youtube.com.evil.com/watch?v=abcDEF123_-`, `https://www.youtube.com@evil.com/watch?v=abcDEF123_-`, `https://vimeo.com/1`, `javascript:alert(1)` e vazio são inválidos.
- **UT-05** — Dado o catálogo dos exemplos, quando cada texto da tabela de buscas é procurado, então acha as músicas da tabela, na ordem dela; `queen queen` acha o mesmo que `queen`; e `evidencias` seguido de 70 espaços e de `zzzzz yyyyy` acha o mesmo que `evidencias`, porque só os 80 primeiros caracteres valem.
- **UT-06** — Dado músicas e erros gerados pelo CsCheck, quando o título com um erro é procurado, então INV-01 vale.
- **UT-07** — Dado títulos gerados pelo CsCheck e a versão deles com maiúsculas, acentos e pontuação trocados, quando os dois são procurados no mesmo catálogo, então INV-02 vale.

### 7.3 Testes de Integração
- **IT-01** — Dado o Bar do Rock e o CSV de exemplo num arquivo temporário, quando `import-catalog --file {caminho} --venue rock` roda, então sai com 0 e "Importadas 5 músicas (5 novas, 0 atualizadas). Playlist da casa: 3."; `GetHousePlaylistAsync` traz "Evidências", "Doce Menina; ao vivo" e "Tempo Perdido", nessa ordem; `SearchAsync` com `evidencias` acha duas; e `FindAsync` da primeira traz `Provider` "youtube", `ExternalId` `abcDEF123_-`, tipo `Clip`, 4:38, `Playable` verdadeiro e a miniatura `https://i.ytimg.com/vi_webp/abcDEF123_-/mqdefault.webp`.
- **IT-02** — Dado o catálogo do exemplo no Bar do Rock, com "Evidências" fora do ar e "Tempo Perdido" vetada, quando, 1 hora depois da importação, chegam por `--file -`, um depois do outro, quatro CSV, então:
  1. sem `sim` e sem `--venue`, com `abcDEF123_-` chamado "Evidências (Ao Vivo)" e `tempoPerd1d`: sai "Importadas 2 músicas (0 novas, 2 atualizadas)."; a primeira tem o mesmo `MediaId`, o título novo e toca, a segunda continua vetada, e a playlist traz "Evidências (Ao Vivo)" e "Doce Menina; ao vivo"; no banco, as duas ficam com a hora nova da importação, e as outras três, com a antiga;
  2. sem `sim` e com `--venue rock`, só com um vídeo novo: sai "Importada 1 música (1 nova, 0 atualizadas). Playlist da casa: 3." e a playlist não muda;
  3. com `sim` em `backINblack` e `abcDEF123_-`, nessa ordem, e `--venue rock`: sai "Importadas 2 músicas (0 novas, 2 atualizadas). Playlist da casa: 2." e a playlist vira essas duas;
  4. o terceiro de novo: a mesma saída, a mesma playlist e os mesmos `MediaId`.
- **IT-03** — Dado o catálogo do exemplo no Bar do Rock, quando o comando recebe, um por vez, um CSV com duração `4:75` na linha 5, um com o link `https://www.youtube.com@evil.com/watch?v=abcDEF123_-`, um com `sim` e sem `--venue`, um com `--venue samba`, um caminho que não existe, uma planilha `.xlsx` chamada `musicas.csv` e o exemplo salvo em Windows-1252, então todos saem com 1, stdout vazio e o texto da seção 6 no stderr; a música nova e válida que os quatro primeiros também trazem não entra, e catálogo e playlist continuam iguais.
- **IT-04** — Dado o Bar do Rock (10 min), o Bar do Samba (12 min) e as músicas "Prova Dez" (10:00), "Prova Onze" (10:01), "Prova Fora" (fora do ar), "Prova Vetada" (vetada no Rock), "Prova Cantada" (karaokê), `<script>alert(1)</script>` e de "Lote 01" a "Lote 25", quando os bares buscam, então `prova` traz ao Rock "Prova Cantada" e "Prova Dez", e ao Samba também "Prova Onze" e "Prova Vetada"; só karaokê traz "Prova Cantada"; `lote` traz de "Lote 01" a "Lote 20"; `alert` traz o título com `<script>` igual ao do arquivo; e `%`, `_` e `' or 1=1 --` não trazem nada.
- **IT-05** — Dado o Bar do Rock com "Evidências" em clipe e um registrador de log do teste, quando busca `wando`, `evidencias` só em karaokê, `evidencias`, `a` e `!!`, então há duas linhas "busca sem resultado", as duas com o bar, uma com `wando` e a outra com `evidencias` e a marca de só karaokê.
- **IT-06** — Dado os bares do Rock e do Samba com as mesmas três músicas na playlist da casa, uma de 12 min, quando o Rock veta a do meio duas vezes, então no Rock ela some da playlist e da busca e `FindAsync` devolve `Playable` falso, e no Samba nada muda; liberada, volta ao meio. `MarkUnplayableAsync` da primeira a tira dos dois bares, e `FindAsync` ainda a acha com `Playable` falso. A de 12 min continua na playlist do Rock, que tem limite de 10. Um ID desconhecido dá nulo em `FindAsync` e nenhum erro nas outras duas.
- **IT-07** — Dado 5.000 músicas na entrada, quando são importadas e a última é buscada pelo título duas vezes, a primeira só para aquecer, então sai "Importadas 5000 músicas (5000 novas, 0 atualizadas)." e a segunda busca a traz em menos de 1 s; com mais uma linha, sai "O arquivo passa do limite de 5.000 músicas ou 5 MB." e a música nova não entra.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — a jornada é provada na SPEC-0024, em que o cliente busca e pede num catálogo criado por este comando.

### 7.6 Outros
- N/A — a única meta de tempo está no IT-07.

**Dublês e dados de teste:** nenhum módulo falso; os bares vêm do comando `venue` (SPEC-0011), por `RunAdminAsync`, o do Samba com `--max-minutes 12`. Cada teste de integração fica numa classe própria: o banco é um por classe, e o catálogo é um só no banco. Cada bar é lido num escopo de DI próprio, porque um escopo atende um bar só. O registrador do IT-05 é um `ILoggerProvider` escrito em `tests/Juker.IntegrationTests/Catalog/`. Os códigos de vídeo são inventados; nenhum teste sai para a internet.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** primeira migration do módulo, com três tabelas novas: `dotnet ef migrations add Initial --project src/Modules/Catalog/Juker.Modules.Catalog --output-dir Infrastructure/Persistence/Migrations`.
- **Compatibilidade:** N/A — nenhuma versão anterior do módulo está em uso.
- **Observabilidade:** a linha "busca sem resultado" no log diz o que falta no catálogo.
- **Rollback:** reverter o merge; a migration aditiva pode ficar.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: ler o arquivo**
- [x] Red: UT-01 a UT-04 com a tag `SPEC-0015:<ID>`, falhando porque o leitor do CSV não existe
- [x] Green: leitor do CSV com os textos da seção 6 e leitor de código e link
- [x] Refactor e validação (G2/G3)

**Fase 2: regra da busca**
- [x] Red: UT-05 a UT-07 falhando porque a regra da busca não existe
- [x] Green: a função pura que escolhe e ordena as músicas
- [x] Refactor e validação (G2/G3)

**Fase 3: importar, buscar e vetar**
- [x] Red: IT-01 a IT-07 falhando porque o comando e `ICatalogModule` não existem
- [x] Green: `CatalogDbContext`, migration, comando `import-catalog`, as operações do contrato e a linha de log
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 2s 216ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — aec5f0b | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:04.99); suítes afetadas 4/14: unit_catalog exit 0 (duration: 689ms); it_produto exit 0 (duration: 7s 032ms); arquitetura exit 0 (duration: 2s 405ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — 83cafee | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 2s 343ms) — 83cafee | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 83cafee (0 blocker, 0 major, 1 minor); testes acrescentados pelo Implementer provados com 9 defeitos plantados — 83cafee | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:37.40); test exit 0 (duration: 2m 17s 661ms); test_integration exit 0 (duration: 3m 34s 404ms); test_e2e exit 0 (duration: 32s 444ms); arch_test exit 0 (duration: 2s 366ms); security_scan exit 0 ([90m4:12PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — df9d7d6 | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — e3bb9a6 (árvore suja) | 2026-12-25 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T18:40:47Z | review | minor | spec-diverge-do-adr | a seção 4 põe a leitura do CSV em Domain/, mas o ADR-0024 só deixa Infrastructure conhecer o YouTube, e o leitor traz os endereços dele. Valeu o ADR: SongSheet, SheetSong e VideoLink ficam em Infrastructure/Sheet; a seção 6 deixa livre o arranjo de pastas e o contrato não muda |  |  |  |
| ACH-02 | 2026-12-25T19:04:24Z | review | minor | ordem-sem-teste | nenhum teste junta --venue inexistente com linha errada (ImportCatalogCommand.cs:71-80), nem mais de 5.000 músicas com texto fora de UTF-8 (SongSheet.cs:52-53). A ordem está certa pela leitura |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O bar já pode montar o catálogo com uma planilha: `juker admin import-catalog` lê o CSV, diz a linha e o motivo de cada erro e só grava se tudo estiver certo. A busca ignora acento e maiúscula, perdoa um erro de digitação e só mostra o que toca naquele bar. Também dá para vetar uma música num bar, tirar do ar um vídeo que não toca e ter a playlist da casa.

### Como foi feito
Testes em `17626e6` e `aec5f0b` (esqueleto), `62ad8e3`, `53f451f`, `11d0b85` e `fdb423e`; código em `81addb5`, `5d25ae7` e `83cafee`.

- A importação é uma transação só, uma por vez, com gravação em lote.
- A busca é uma função em C# sobre as músicas que tocam no bar, lidas do banco a cada vez, sem cache: o que o comando grava vale na busca seguinte.
- **Diferença do texto da seção 4:** ela põe a leitura do CSV em `Domain/`, mas o ADR-0024 só deixa `Infrastructure` conhecer o YouTube. Valeu o ADR (ACH-01); o contrato não mudou.
- Os testes de `11d0b85` e `fdb423e` foram acrescentados por quem escreveu o código, depois dele. O revisor independente provou que eles falham quando o comportamento quebra.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Saem as 5 músicas na ordem, com os códigos `abcDEF123_-`, `kar4OKEvid0`, `doceMenina1`, `backINblack` e `tempoPerd1d`, a terceira com título "Doce Menina; ao vivo" e… | PASS | `SongSheetTests.cs`; CI 51834618082 do PR 32 |
| UT-02 | Cada linha traz o texto da tabela com o próprio número, a de dois erros traz só o do tipo, e `0:01`, `59:59` e `1:02:03` passam; com 27 linhas erradas, saem 20 e… | PASS | `SongSheetTests.cs`; CI 51834618082 do PR 32 |
| UT-03 | Cada um devolve só o texto da tabela do arquivo | PASS | `SongSheetTests.cs`; CI 51834618082 do PR 32 |
| UT-04 | Todos dão `abcDEF123_-`; e código com 10 ou 12 caracteres, `/playlist?list=PL1`, `/embed/abcDEF123_-`, `/watch` sem `v`,… | PASS | `VideoLinkTests.cs`; CI 51834618082 do PR 32 |
| UT-05 | Acha as músicas da tabela, na ordem dela; `queen queen` acha o mesmo que `queen`; e `evidencias` seguido de 70 espaços e de `zzzzz yyyyy` acha o mesmo que… | PASS | `SongSearchTests.cs`; CI 51834618082 do PR 32 |
| UT-06 | INV-01 vale | PASS | `SongSearchPropertyTests.cs`; CI 51834618082 do PR 32 |
| UT-07 | INV-02 vale | PASS | `SongSearchPropertyTests.cs`; CI 51834618082 do PR 32 |
| IT-01 | Sai com 0 e "Importadas 5 músicas (5 novas, 0 atualizadas). Playlist da casa: 3."; `GetHousePlaylistAsync` traz "Evidências", "Doce Menina; ao vivo" e "Tempo… | PASS | `ImportFileTests.cs`; CI 51834618082 do PR 32 |
| IT-02 | Dado o catálogo do exemplo no Bar do Rock, com "Evidências" fora do ar e "Tempo Perdido" vetada, quando, 1 hora depois da importação, chegam por `--file -`, um depois… | PASS | `ImportAgainTests.cs`, `TogetherTests.cs`; CI 51834618082 do PR 32 |
| IT-03 | Todos saem com 1, stdout vazio e o texto da seção 6 no stderr; a música nova e válida que os quatro primeiros também trazem não entra, e catálogo e playlist continuam… | PASS | `ImportRefusedTests.cs`; CI 51834618082 do PR 32 |
| IT-04 | `prova` traz ao Rock "Prova Cantada" e "Prova Dez", e ao Samba também "Prova Onze" e "Prova Vetada"; só karaokê traz "Prova Cantada"; `lote` traz de "Lote 01" a "Lote… | PASS | `SearchTests.cs`; CI 51834618082 do PR 32 |
| IT-05 | Há duas linhas "busca sem resultado", as duas com o bar, uma com `wando` e a outra com `evidencias` e a marca de só karaokê | PASS | `SearchLogTests.cs`; CI 51834618082 do PR 32 |
| IT-06 | No Rock ela some da playlist e da busca e `FindAsync` devolve `Playable` falso, e no Samba nada muda; liberada, volta ao meio. `MarkUnplayableAsync` da primeira a… | PASS | `AvailabilityTests.cs`, `TogetherTests.cs`; CI 51834618082 do PR 32 |
| IT-07 | Sai "Importadas 5000 músicas (5000 novas, 0 atualizadas)." e a segunda busca a traz em menos de 1 s; com mais uma linha, sai "O arquivo passa do limite de 5.000… | PASS | `FullCatalogTests.cs`; CI 51834618082 do PR 32 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — com 5.000 músicas, a segunda busca sai em menos de 1 s (IT-07)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 32, com merge commit.

### Pendências
Nenhuma spec nova.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Saem a rota de busca, as listas de mais pedidas e a tela; entram o comando import-catalog (CSV, tudo ou nada), a playlist da casa, o veto por bar e a busca por ICatalogModule com regra fixa para um erro de digitação | As telas viraram páginas do servidor e o catálogo passa a nascer de planilha escolhida por pessoas | SPEC-0016, SPEC-0021, SPEC-0023, SPEC-0024 | thomas, 2026-12-24 |
