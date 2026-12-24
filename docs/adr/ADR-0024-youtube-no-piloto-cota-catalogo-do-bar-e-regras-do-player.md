---
id: ADR-0024
title: YouTube no piloto: cota, catálogo do bar e regras do player
status: proposed
origin: decision
date: 2026-12-24
pillars: []
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes:
superseded_by:
enforced_by: ARQ-07, regra de texto da SPEC-0007 e testes das SPEC-0014, SPEC-0016, SPEC-0020, SPEC-0045 e SPEC-0046
---

# ADR-0024 — YouTube no piloto: cota, catálogo do bar e regras do player

## Contexto e Problema
O ADR-0007 escolheu o YouTube, com risco aceito pelo fundador, e a busca dele como porta de entrada do catálogo. Desde 2026-06-01 a busca da API tem balde próprio de 100 chamadas por dia para o produto inteiro. Com 5 buscas por comanda, 20 comandas esgotam a noite. Os testes de 2026-12-24 também mostraram falhas que derrubariam a fila: página aberta por número de IP tem quase todo vídeo recusado. Como usar o YouTube sem depender da cota nem perder a noite por um erro de configuração?

## Direcionadores da Decisão
- A noite não pode parar por cota, vídeo removido ou erro de endereço.
- Catálogo pequeno e testado vale mais que catálogo infinito com vídeo quebrado.
- Cumprir as regras da API que dependem só do nosso código.
- Testar tudo sem chave e sem internet.

## Opções Consideradas
- Catálogo do bar, montado a partir de canais e playlists, com busca no YouTube só como complemento limitado
- Busca no YouTube como caminho principal, guardando no catálogo o que for achado (ADR-0007)
- Trocar de fonte: KaraFun Pro, serviço licenciado para bares ou arquivos próprios

## Resultado da Decisão
**Opção escolhida:** "catálogo do bar", porque uma playlist de 200 vídeos custa cerca de 10 unidades das 10.000 diárias e nenhuma busca, e porque cada música foi conferida antes da noite.

Regras do catálogo e da API:
- O catálogo entra por planilha. Um comando transforma canal ou playlist nessa planilha com `channels.list`, `playlistItems.list` e `videos.list`, sem `search.list`.
- A busca do cliente procura só no catálogo. A busca no YouTube vem depois da primeira noite: 5 por comanda, 25 por hora e 95 por dia para o servidor.
- Título e canal aparecem como vieram, menos o que uma pessoa corrigiu na planilha; o Juker nunca os muda sozinho. O tipo (clipe, karaokê) é escolha de uma pessoa: a regra da API proíbe deduzir.
- Dado da API não passa de 30 dias sem nova consulta: depois da primeira noite, o catálogo é conferido todo dia (SPEC-0038). Vídeo feito para crianças, com restrição de idade ou sem permissão de incorporar não entra.
- Chave só no servidor, fora do repositório e dos logs. Nunca se cobra do cliente para ver, pedir ou furar a fila.
- Crédito "Vídeos do YouTube", link para os Termos do YouTube e para a política do Google, e aceite na entrada.

Regras do player:
- Player oficial visível, de `www.youtube.com`, sem nada por cima. Um só, a noite toda.
- A TV abre pelo nome do site, nunca por número de IP.
- Erro do vídeo pula a música; erro do endereço, do som ou do player para a fila e avisa o painel. O vídeo que falhou só sai do catálogo quando a música seguinte toca 5 s; assim um defeito geral não apaga o catálogo.
- Três falhas seguidas ligam um freio: a TV espera 30 s antes de cada tentativa e os pedidos ficam guardados.
- Só `wwwroot/js/tv/youtube.js` e `Juker.Modules.Catalog.Infrastructure` conhecem o YouTube. Trocar de fonte mexe nesses dois lugares.

**Gatilho para rever:** o teste na TV do bar (SPEC-0043) reprovar, o YouTube cortar a chave, ou o piloto passar de 3 bares na mesma noite.

### Consequências
- **Boa**, porque a noite não depende da cota e o catálogo do piloto cabe em minutos de comando.
- **Boa**, porque um erro de configuração não apaga mais os pedidos nem marca o catálogo inteiro como quebrado.
- **Ruim**, porque na primeira noite o cliente só acha o que o bar cadastrou; a lista "Procuraram e não acharam" mostra o que falta.
- **Ruim**, porque o pedido guarda uma cópia do título por até 30 dias depois da noite, para "Minhas músicas" e para o resumo; somada à idade do dado no catálogo, ela pode passar do prazo da API. Aceito no piloto.
- **Ruim**, porque o risco legal continua: o uso em bar está fora dos termos do YouTube e do Premium, e a conta ou a chave podem ser cortadas. Não achamos caso de bar punido. O ECAD é do bar.

### Confirmação (G3)
ARQ-07 (tipos com "YouTube" só no `Catalog.Infrastructure`), regra de texto da SPEC-0007 para o JavaScript, testes da SPEC-0016, da SPEC-0014 e da SPEC-0046 contra o servidor falso, e do freio na SPEC-0020 e na SPEC-0045.

## Prós e Contras das Opções
| Critério (peso) | Catálogo do bar | Busca como principal | Trocar de fonte |
|---|---|---|---|
| A noite não para (5) | 5 | 2 | 4 |
| Funciona no Brasil com clipe e karaokê (5) | 5 | 5 | 2 |
| Cumpre as regras da API (4) | 4 | 3 | 5 |
| Custo e trabalho antes do piloto (4) | 4 | 3 | 1 |
| Escolha do cliente na primeira noite (3) | 3 | 5 | 2 |
| **Total ponderado (de 105)** | **91** | **74** | **60** |

## Mais Informações
- Cota: 100 `search.list` por dia em balde próprio e 10.000 unidades para os outros métodos — https://developers.google.com/youtube/data/determine_quota_cost (página de 2026-12-03).
- Regras de 30 dias, crédito, aceite, cobrança e conteúdo infantil — https://developers.google.com/youtube/terms/developer-policies (página de 2026-11-06).
- Não deduzir o tipo do vídeo nem mudar título e miniatura — https://developers.google.com/youtube/terms/developer-policies-guide (página de 2026-09-14).
- Tamanho mínimo, nada por cima e um player por tela — https://developers.google.com/youtube/terms/required-minimum-functionality (página de 2026-12-03).
- Uso pessoal e não comercial — https://www.youtube.com/t/terms?gl=BR&hl=pt-BR (vigente desde 2022-01-05).
- Vídeo com restrição de idade não toca na maioria dos sites de fora — https://support.google.com/youtube/answer/2802167 (lida em 2026-12-24).
- Erros do player — https://developers.google.com/youtube/iframe_api_reference (página de 2026-12-03).
- Medição própria em 2026-12-24: por número de IP, 11 de 12 vídeos recusados com erro 150; por nome, nenhum.
- Relacionados: refina o ADR-0007, que segue valendo para a fonte plugável; ADR-0018, ADR-0020.
