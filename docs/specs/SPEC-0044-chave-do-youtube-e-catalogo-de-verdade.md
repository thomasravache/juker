---
id: SPEC-0044
title: Chave do YouTube e catálogo de verdade
tier: lite
type: feature
user_facing: false
security: [integracao]
status: approved
created: 2026-12-24
parent: SPEC-0042
depends_on: [SPEC-0036, SPEC-0043]
consumes_contract: []
touches: ["docs/piloto/catalogo.md", "tests/Juker.CiTests/Pilot/**"]
adrs: [ADR-0024]
external: []
size: S
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:b8b2ee1595fbdbbcda3b4e84230ab419275820569cc16cbe540fa4ff0055131a;emendas=0
---

# SPEC-0044 — Chave do YouTube e catálogo de verdade

## 1. Problema
O Juker só toca o que está no catálogo, e o de hoje é inventado, feito para os testes. Para abrir um bar de verdade faltam músicas reais: pelo menos 300 para o cliente achar o que procura, 60 da casa para tocar 3 h sem repetir quando ninguém pede, e 50 de karaokê. Os comandos que montam esse catálogo já existem (SPEC-0015 e SPEC-0016), mas precisam de uma chave do YouTube, e ninguém a criou.

## 2. Causa Raiz
- A chave nasce numa conta Google e identifica quem a usa. Só a pessoa pode criá-la, e o agente não pode vê-la (ADR-0016 e ADR-0024).
- Escolher as músicas é gosto do bar, e dizer se um vídeo é clipe ou karaokê é, pelas regras do YouTube, escolha de uma pessoa.
- Vídeo que toca no site do YouTube pode ser recusado no Juker. Só vendo na TV se sabe.

## 3. Mudança Proposta

| Arquivo | O que é |
|---|---|
| `docs/piloto/catalogo.md` | o passo a passo da chave, as fontes escolhidas e os números finais, com a conferência na TV |
| `tests/Juker.CiTests/Pilot/` | o leitor desse documento e a procura por chave esquecida no repositório |

**Não muda:** nada em `src/`, nos comandos nem no pacote.

**Precisa existir antes:** o pacote no ar neste computador (SPEC-0035), com a página da TV (SPEC-0021), o painel (SPEC-0023) e o bar criado por comando, e a decisão "Seguir com o YouTube" em `docs/piloto/teste-da-tv.md` (SPEC-0043). Sem o pacote no ar: em `deploy/`, `./preparar.sh`, com `localhost` como endereço, e `./atualizar.sh`; o Chrome avisa que não conhece o certificado, e basta continuar. O servidor não é preciso: depois da SPEC-0006, os mesmos comandos rodam nele.

**Quem faz o quê**

| Passo | Pessoa | Agente |
|---|---|---|
| 1. Chave | cria, guarda no `deploy/.env` e roda `docker compose up -d` em `deploy/` | escreve o passo a passo |
| 2. Fontes | escolhe playlists e canais e diz o tipo de cada um | sugere e anota no documento |
| 3. Catálogo | — | roda `youtube-csv` e `import-catalog`, conta as músicas e anota |
| 4. Conferência | vê 20 músicas na TV e diz quais tocaram com imagem e som | sorteia as 20 e anota só o que a pessoa disse |

Enquanto a pessoa não faz os passos 1, 2 e 4, a spec fica parada, com um impedimento do tipo `externo`.

**Regras da chave**
- Ela só existe no `deploy/.env`. Nunca no chat, em foto de tela, numa linha de comando ou em arquivo do repositório.
- O agente não abre o `deploy/.env` nem roda, nessa pasta, comando que mostra as variáveis: `docker compose config`, `docker inspect` ou `env` dentro do contêiner. Para saber se a chave vale, ele roda `youtube-csv` com `--limit 1` e lê o texto da resposta.
- Se ela aparecer onde não devia: apagar a chave na tela Credenciais, criar outra, trocar no `.env` e rodar `docker compose up -d`.
- A mesma chave liga também a busca no YouTube (SPEC-0014) e o link colado (SPEC-0046), quando o épico 2 (SPEC-0037) estiver pronto.

**Passo a passo da chave**, no `docs/piloto/catalogo.md`. É grátis e não pede cartão. O Google muda nomes de botões: vale o sentido.
1. Abrir `https://console.cloud.google.com` com uma conta Google só do Juker: nem a pessoal, nem a que fica na TV. Aceitar os termos.
2. Fechar o convite de avaliação grátis: ele pede cartão, e a chave não precisa dele.
3. No alto da página, "Novo projeto", com o nome `juker`; criar e deixar esse projeto selecionado.
4. "APIs e serviços" > "Biblioteca": procurar "YouTube Data API v3" e escolher "Ativar".
5. "APIs e serviços" > "Credenciais" > "Criar credenciais" > "Chave de API".
6. Dar o nome `juker-piloto` e, em "Restrições de API", deixar só "YouTube Data API v3". Assim, quem achar a chave não usa mais nada da conta.
7. Copiar a chave e colar no `deploy/.env`, na linha `YOUTUBE_API_KEY=`, com um editor de texto. Salvar.
8. Em `deploy/`, rodar `docker compose up -d`.

**Fontes.** Poucas, só as que o bar vai usar: as regras do YouTube não aceitam copiar vídeos em massa.
- **Da casa:** uma playlist só, montada pela pessoa no YouTube, pública ou não listada, com 60 músicas ou mais. Só ela leva `--house`: um segundo arquivo com `--house` trocaria a playlist da casa inteira.
- **Karaokê:** canais que deixavam tocar fora do YouTube em 2026-12-24: Singer! Karaokê, KARAOKÊ TV, Karaokê Playback Original, Let's Sing Karaoke, EA KARAOKÉ PLAY, JJ Karaokê, Karaoke Brasil, Clubinho do Karaokê, JBR Alianças Karaokês, Karaokê no Tom, Viguiba Karaokê e CMF PRODUÇÕES. Não servem Sing King, KaraFun e Pegeplay: bloqueiam.
- **Clipes:** playlists dos estilos do bar, até passar de 300 músicas no total.

**Comandos**, rodados em `deploy/`, com o endereço curto do bar no lugar de `rock`:

```bash
mkdir -p ~/juker-catalogo
docker compose exec -T juker dotnet Juker.Host.dll admin youtube-csv --source "<playlist da casa>" --kind clipe --house > ~/juker-catalogo/casa.csv
docker compose exec -T juker dotnet Juker.Host.dll admin import-catalog --file - --venue rock < ~/juker-catalogo/casa.csv
docker compose exec -T juker dotnet Juker.Host.dll admin youtube-csv --source "<canal ou playlist>" --kind karaoke --limit 50 > ~/juker-catalogo/karaoke-1.csv
docker compose exec -T juker dotnet Juker.Host.dll admin import-catalog --file - < ~/juker-catalogo/karaoke-1.csv
```

Um par de comandos por fonte, com o `--kind` que a pessoa disse. As planilhas ficam fora do repositório: dado do YouTube não passa de 30 dias sem nova consulta. O que o repositório guarda é a lista de fontes.

**Prazo:** a SPEC-0038 precisa estar pronta e no ar em até 30 dias da primeira importação de verdade, porque é ela que renova os dados do YouTube. Esta spec não espera por ela.

**Conferência na TV**
1. O agente sorteia 20 linhas das planilhas, com pelo menos uma de cada fonte, põe `sim` na coluna `casa` de todas e grava `~/juker-catalogo/conferencia.csv`.
2. Cria um bar só para isso, `admin venue --slug conferencia --name "Conferência" --comandas 1-9`, e importa a planilha nele. Sem pedidos, a TV toca as 20 na ordem do arquivo.
3. A pessoa roda `admin staff --venue conferencia --user conferencia --name "Conferência"`, que mostra a senha só para ela. Com o pacote em `localhost`, `/tv` e `/admin` só abrem no computador em que ele roda, e por número de IP a TV não conecta: ligue esse computador na TV por HDMI.
4. Nele, ela abre `/tv` na tela da TV e conecta. Só depois entra em `/admin`, em outra janela, na tela do computador: conectar a TV encerra a sessão da equipe daquele navegador (SPEC-0021). Deixa cada música tocar 15 s e toca em "Pular".
5. Alguma recusada ou sem som: trocar a fonte dela, importar de novo e conferir 20 novas. O documento guarda só os números da última conferência.

**Formato do documento**, depois do passo a passo:

```markdown
## Fontes
| Fonte | Endereço | Tipo | Casa | Músicas |
|---|---|---|---|---|
| Playlist da casa | https://www.youtube.com/playlist?list=PLjukerTESTE01 | clipe | sim | 75 |
| Canal do Karaokê | https://www.youtube.com/@jukerteste | karaoke | | 50 |
| Rock nacional | https://www.youtube.com/playlist?list=PLjukerTESTE02 | clipe | | 220 |

## Números
- Data: 2027-01-20
- Músicas diferentes: 312
- Da casa: 75
- Karaokê: 50
- Conferidas na TV: 20
- Recusadas: 0
```

"Músicas", em cada fonte, é o número de linhas da planilha dela. "Músicas diferentes" e "Karaokê" contam vídeos sem repetição, somando as planilhas. O documento está pronto quando:
- toda fonte tem nome, link de playlist ou de canal do YouTube (ou `@nome`), um dos tipos `clipe`, `karaoke`, `letra`, `ao-vivo` ou `outro`, e pelo menos 1 música;
- exatamente uma fonte tem `sim` em Casa, e "Da casa" é o número dela;
- a data está preenchida, "Músicas diferentes" é 300 ou mais, "Da casa" 60 ou mais e "Karaokê" 50 ou mais;
- "Músicas diferentes" não passa da soma das fontes, nem "Karaokê" da soma das fontes de karaokê;
- "Conferidas na TV" é 20 ou mais, e "Recusadas" é 0.

**Padrão seguido:** o leitor de `docs/piloto/teste-da-tv.md`, da SPEC-0043, e `tests/Juker.CiTests/Tooling`, que acha a raiz do repositório e roda o `git`.

**Rollback:** reverter o merge. Apagar a chave na tela Credenciais desliga as consultas ao YouTube; o catálogo já importado continua tocando.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | integracao | usar uma chave do YouTube esquecida num documento, script ou exemplo do repositório | o CI para, com o arquivo e a linha e sem mostrar a chave; `YOUTUBE_API_KEY=` vazia passa | v5.0.0-13.3.1 | UT-02 |

### Propriedades
Nenhuma — são um documento com números mínimos e uma procura de texto, conferidos por casos escritos.

## 4. Plano de Testes (TDD)
- Caracterização: N/A — documento novo; nenhum comportamento que já existe muda.
- **UT-01** — Dado o documento do exemplo, quando o leitor o confere, então não há problema nenhum. Dado o mesmo documento com uma mudança por vez, então o leitor aponta a parte errada: "Músicas diferentes" 299; "Músicas diferentes" 346, acima da soma; "Da casa" 74; fonte da casa e "Da casa" com 59; "Karaokê" 49; "Karaokê" 51; nenhuma fonte da casa; duas fontes da casa; tipo `show`; endereço `https://vimeo.com/1`; fonte com 0 músicas; data vazia; "Conferidas na TV" 19; "Recusadas" 1; "Recusadas" vazia.
- **UT-02** — Dado uma pasta temporária com três arquivos montados pelo teste na hora: `YOUTUBE_API_KEY=` seguido de um texto no formato de chave do Google (`AIza` e mais 35 letras, números, `-` ou `_`), o mesmo texto solto numa linha de documento e `YOUTUBE_API_KEY=` vazio, quando a procura roda, então aponta o arquivo e a linha dos dois primeiros sem repetir a chave, e nada no terceiro. Dado todos os arquivos que o `git ls-files` lista no repositório, então não aponta nada.
- **IT-01** — Dado `docs/piloto/catalogo.md` como está no repositório, quando o leitor do UT-01 o confere, então não há problema nenhum: 300 músicas ou mais, 60 da casa, 50 de karaokê, 20 conferidas na TV e nenhuma recusada.
- E2E: N/A — nenhuma tela muda; a conferência na TV é feita pela pessoa.

Os três levam `Category=Unit`: só leem arquivos e chamam o `git`.

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
**Fase 1: passo a passo e leitor (agente)**
- [ ] Red: UT-01, UT-02 e IT-01 com a tag `SPEC-0044:<ID>`, falhando pelo motivo certo
- [ ] Green: UT-01 e UT-02; o IT-01 continua vermelho, listando o que falta no documento
- [ ] PR aberto e impedimento `externo` registrado: faltam a chave e as fontes

**Fase 2: chave, catálogo e conferência (pessoa e agente)**
- [ ] Pessoa: chave criada, restrita e guardada no `deploy/.env`; fontes escolhidas
- [ ] Agente: planilhas, importação, contagem e bar da conferência
- [ ] Pessoa: 20 músicas vistas na TV; IT-01 verde e impedimento resolvido

**Fase final: integração, entrega e documentação**
- [ ] Review independente (G4)
- [ ] Integração + CI verde (G5) e H2
- [ ] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [ ] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 8. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência. -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PENDING | | |
| G2 Green | PENDING | | |
| G3 Arquitetura | PENDING | | |
| G4 Review | PENDING | | |
| G5 Integração & CI | PENDING | | |
| H2 Integração aprovada | PENDING | | |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## 10. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Para status implemented o validate exige tudo preenchido, todo teste do plano com PASS + evidência e a Definição de Pronto marcada. -->

### O que foi entregue

### Como foi feito

### Prova de Correção
<!-- type fix: teste de regressão falhou antes (commit red + saída) e passa depois (commit green + execução). Outros tipos: "N/A". -->

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|

### Definição de Pronto
- [ ] Teste de regressão falhou antes e passa depois da correção
- [ ] Suíte completa, arquitetura e CI verdes (G2, G3, G5)
- [ ] Review independente sem achados blocker/major (G4)
- [ ] Padrão existente mantido
- [ ] Disponível no ambiente-alvo via pipeline (G6)
- [ ] Documentação/CHANGELOG atualizados quando aplicável (G7)
- [ ] Outras ocorrências registradas como novas specs (ou nenhuma)
- [ ] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy

### Pendências

## 11. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
