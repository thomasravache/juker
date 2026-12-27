# Recordings

Respostas de APIs externas servidas pelo `FakeHttpServer` (WireMock.Net), conforme o ADR-0012, regra 8.

- Cada arquivo `*.json` tem um ou mais mapeamentos estáticos do WireMock (`Request` + `Response`). Ele é copiado para a
  saída de quem referencia o `Juker.TestKit` e carregado pelo `FakeHttpServer` na construção.
- Nenhum teste chama a API real. Requisição sem gravação correspondente recebe 404.

## `youtube-csv-*`: escritas à mão (SPEC-0016)

Estas não vêm da API: os vídeos, os canais e as playlists são inventados, no formato da seção 6 da SPEC-0016. O
`refresh-youtube.sh` não mexe nelas.

| Arquivo | O que tem |
|---|---|
| `youtube-csv-playlist.json` | a playlist de 52 vídeos em duas páginas, 7 deles fora da planilha |
| `youtube-csv-canal.json` | um canal, pelo nome e pelo código, com vídeo repetido |
| `youtube-csv-erros.json` | cada recusa do YouTube e cada resposta que não é a esperada |
| `youtube-csv-instavel.json` | 5xx seguido de resposta boa, e as respostas que o teste segura |
| `youtube-csv-bordas.json` | playlist vazia, só com vídeo privado e com página que aponta para ela mesma |

## `youtube-check-*`: escritas à mão (SPEC-0038)

As respostas do `videos.list` para a conferência do catálogo, também com vídeos inventados. Cada arquivo é de um teste e tem um
caminho próprio (`/check-dias/youtube/v3/videos`…), porque vários perguntam pelos mesmos códigos e recebem respostas diferentes.

| Arquivo | O que tem |
|---|---|
| `youtube-check-dias.json` | seis músicas em três dias: iguais, depois mudadas, fora do ar e com um vídeo que ninguém pediu, e uma que volta |
| `youtube-check-tv.json` | um vídeo bom, que falha só na TV |
| `youtube-check-cota.json` | 51 músicas: 503 duas vezes, e a cota que acaba na segunda chamada |
| `youtube-check-comando.json` | cada falha do `check-catalog`, uma por vez, e no fim a resposta boa |
| `youtube-check-bares.json` | uma música mudada e quatro fora do ar, para dois bares |
| `youtube-check-painel.json` | a música do painel, no ar |

Cada uma exige a lista exata de códigos, na ordem: pedir música a mais, a menos ou fora de ordem dá 404.

## Para mexer nas duas

- Todas exigem `key=chave-de-teste`, que não é uma chave de verdade.
- O WireMock ignora parâmetro a mais: a gravação com `pageToken` tem `Priority` 1, e a da primeira página, 2.
- Valor com vírgula (`part` e `id`) só casa se a chamada mandar a vírgula codificada (`%2C`).
- Resposta que muda na segunda vez usa `Scenario`, `WhenStateIs` e `SetStateTo`.
- Resposta que demora não usa `Delay`: o teste chama `HoldAnswers` e solta cada uma com `ReleaseAnswer`.

## As outras `youtube-*`: gravadas da API

São regravadas por `tools/recordings/refresh-youtube.sh`, que exige `YOUTUBE_API_KEY`. A chave nunca é gravada. Ela só vai
na requisição real e não entra nos matchers do mapeamento, que casam só os parâmetros listados no script. O script falha,
sem gravar nada, se a chave aparecer em alguma resposta.

As primeiras chegam com a SPEC-0014 (busca no catálogo).
