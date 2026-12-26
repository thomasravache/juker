---
id: SPEC-0023
title: Painel do gerente
tier: full
type: feature
user_facing: true
security: [acesso]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020]
consumes_contract: []
contract_version: 2
touches: ["src/Web/Juker.Web/Admin/**", "src/Web/Juker.Web/wwwroot/js/admin/**", "src/Web/Juker.Web/wwwroot/css/admin.css", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Admin/**", "tests/Juker.E2ETests/Pages/Admin/**"]
adrs: [ADR-0020, ADR-0021, ADR-0022]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:28502beae0eecf93db905fd9ca01ac0f3a59cdf8dce624376ff0d5b605751e7d;emendas=1
---

# SPEC-0023 — Painel do gerente

## 1. Visão Geral
No celular ou no tablet, o gerente vê o que toca, a fila e a situação da TV numa página só. Com um toque ele pula, pausa, tira uma música, proíbe um vídeo no bar, bloqueia uma comanda ou recomeça a fila. Quando a TV cai ou fica sem som, o painel diz o que fazer.

## 2. Motivação & Escopo
**Motivação:** numa sexta cheia o gerente tem uma mão livre e poucos segundos. Precisa de botões grandes, que só mexam na música que ele viu, e de avisos que digam como tirar a casa do silêncio.

**Objetivos (dentro do escopo):**
- Entrar com usuário e senha e continuar conectado naquele aparelho.
- Página "Agora", que se atualiza sozinha: TV, música atual, fila e comandas bloqueadas.
- Pular, pausar, continuar, remover, parar e voltar a receber pedidos, "Não tocar mais aqui", bloquear, desbloquear e recomeçar a fila.
- Avisos da TV com a instrução para resolver.

**Não-objetivos (fora do escopo):**
- Ajustes do bar, troca de senha e lista de músicas vetadas (SPEC-0040); termos de uso (SPEC-0047); resumo da noite (SPEC-0039).
- Criar bar, equipe e catálogo: por comando (SPEC-0011 e SPEC-0015).
- Conectar a TV: é feito na própria página da TV (SPEC-0021).

## 3. Dependências
- **Implementações necessárias:** SPEC-0048 (trecho ao vivo, toque único e confirmação; por ela, os layouts e componentes da SPEC-0007 e os acessos da SPEC-0009), SPEC-0011 (contas e bar), SPEC-0013 (código da TV e fim das entradas), SPEC-0015 (veto e playlist da casa), SPEC-0018 (fila e bloqueio) e SPEC-0020 (situação e controles da TV).
- **Contratos consumidos:** N/A — tudo o que a tela chama já está implementado pelas specs acima.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Segue as páginas do servidor (ADR-0020), a atualização por consulta (ADR-0021) e a sessão por código aleatório (ADR-0022).

**Decisão:** uma página, `/admin`, com quase tudo dentro de um trecho ao vivo. Cada ação é um formulário próprio, que leva o pedido (`requestId`) ou a música (`mediaId`) que a pessoa viu. O endpoint chama os módulos, um depois do outro, e passa um modelo pronto aos componentes. O único JavaScript novo mostra a senha e escreve na pergunta do bloqueio a comanda digitada; o trecho ao vivo, o toque único e os diálogos são os scripts da SPEC-0048.

**Justificativa:** cada toque é uma requisição comum, que volta a funcionar assim que a rede volta, e um toque atrasado não atinge a música seguinte.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** confirmar antes de pular e de remover (atrasa a ação mais urgente); página separada de comandas (mais um toque na pressa); botão de arrastar para o lado (ninguém descobre sozinho e não funciona no teclado).

**ADRs:** ADR-0020 (telas), ADR-0021 (atualização por consulta) e ADR-0022 (sessão da equipe e origem das requisições).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** o resultado do próprio toque vem na resposta, sem esperar a consulta de 3 s — IT-04. A fila mostra os até 200 pedidos que o módulo devolve.
- **Segurança:** toda rota exige a equipe, menos a de entrar, e o bar vem sempre da sessão — IT-02 e IT-09.
- **Privacidade e dados pessoais:** o painel mostra o número da comanda e quantos aparelhos pediram por ela, nunca o código do aparelho — UT-04.
- **Disponibilidade e resiliência:** repetir o toque em "Pular" não pula a música seguinte — IT-04. Sem resposta do servidor, a página mantém a última versão e avisa (SPEC-0048).
- **Acessibilidade (UI):** WCAG 2.2 AA em 390×844 e 1280×800, tudo pelo teclado, botões com 44×44 px ou mais e 8 px entre eles — E2E-01 e E2E-02.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** quinze rotas em `/admin`; depois de entrar existe uma tela só, "Agora".
O bar é o da sessão da equipe: nenhuma rota recebe o bar, e campo a mais no formulário é ignorado.
Toda ação é um formulário: deu certo, 303; regra recusou, 422 com a mesma página e o texto do módulo (`Error.Message`) no alto, em `role="alert"`.
O trecho ao vivo se atualiza a cada 3 s, e quem tocou vê o resultado na própria resposta.
Sem sessão da equipe, `/admin` e as outras rotas `Staff` de `/admin/**` respondem 303 `/admin/entrar` (SPEC-0009). Os textos entre aspas são finais.

| Método | Rota | Acesso | Deu certo | Recusou |
|---|---|---|---|---|
| GET | `/admin/entrar` | anônimo | 200; com sessão válida, 303 `/admin` | — |
| POST | `/admin/entrar` (`usuario`, `senha`) | anônimo | 303 `/admin` | 422 "Usuário ou senha inválidos."; 429 "Muitas tentativas. Tente em 15 minutos ou use os dados móveis." |
| POST | `/admin/sair` | `Staff` | encerra a sessão, apaga o cookie, 303 `/admin/entrar` | — |
| GET | `/admin` (`vetada`) | `Staff` | 200, "Agora" | — |
| GET | `/admin/trecho` | `Staff` | 200, só o trecho ao vivo, sem layout | — |
| POST | `/admin/pular` (`requestId`) | `Staff` | `SkipAsync`, 303 `/admin` | — |
| POST | `/admin/pausar` e `/admin/continuar` | `Staff` | `SetPausedAsync`, 303 `/admin` | — |
| POST | `/admin/pedidos` (`aceitar`: `1` ou `0`) | `Staff` | `SetAcceptingRequestsAsync`, 303 `/admin` | — |
| POST | `/admin/fila/{id}/remover` | `Staff` | `RemoveAsync`, 303 `/admin` | 422 "Esse pedido não existe." ou "Essa música não está mais esperando." |
| POST | `/admin/vetar` (`mediaId`, `requestId`) | `Staff` | 303 `/admin?vetada={mediaId}` | 422 "Não achamos essa música." |
| POST | `/admin/vetar/desfazer` (`mediaId`) | `Staff` | 303 `/admin` | 422 "Não achamos essa música." |
| POST | `/admin/bloquear` (`comanda`) | `Staff` | `BlockAsync`, 303 `/admin` | 422 "Comanda inválida." |
| POST | `/admin/desbloquear` (`comanda`) | `Staff` | `UnblockAsync`, 303 `/admin` | 422 "Comanda inválida." |
| POST | `/admin/recomecar` | `Staff` | `ResetAsync` e depois `ClearAsync`, 303 `/admin` | — |

Campo malformado: `requestId` ou `aceitar` fora do formato não muda nada e responde 303; `mediaId` responde "Não achamos essa música."; `comanda` vazia ou com letra, "Comanda inválida."; `vetada` é ignorada.

**Tela de entrar.** "Juker", título "Painel do bar", campos "Usuário" e "Senha", caixa "Mostrar senha", botão "Entrar" e a linha "Esqueceu a senha? Fale com quem instalou o Juker: {Juker:Contact}." A chave é a mesma da SPEC-0024, que a exige em `Production`; sem ela aparece "não configurado". O navegador pode guardar a senha (`autocomplete` de usuário e de senha atual). Depois de recusar, o usuário continua no campo e a senha volta vazia. A rede passada a `SignInAsync` é `NetworkKey.Of` do endereço da conexão (SPEC-0009), e o cookie vale até o `ExpiresAt` que o módulo devolveu.

**Tela "Agora".** Fora do trecho ao vivo: no alto, o nome do bar e "Sair"; abaixo, o erro da última ação ou o aviso de música vetada; no fim, o formulário "Bloquear comanda nº" com o botão "Bloquear" e o crédito "Vídeos do YouTube". Dentro do trecho, de cima para baixo:

1. **TV**, sempre com "Código da TV: 4821" ao lado (`GetPinAsync`):

| Situação | Texto |
|---|---|
| `Connected` falso | "Nenhuma TV conectada. Abra {endereço}/tv no computador da TV e entre com o seu usuário e senha." |
| conectada e `Online` | "TV ligada" |
| conectada e sem `Online` | "TV sem sinal há {m} min. Confira a internet do bar e se o computador da TV está ligado." |

2. **Faixas:** "Música pausada há {m} min." com "Continuar"; "Pedidos pausados." com "Voltar a receber pedidos".
3. **Aviso da TV,** um por vez, só com a TV `Online` (sem sinal, o que resolve é a linha da TV):

| `Problem` | Texto |
|---|---|
| `SoundBlocked` | "A TV está sem som. Aperte Enter no teclado do computador da TV ou desligue e ligue esse computador." |
| `PlayerNotReady` | "O vídeo não abriu na TV. Ela vai tentar de novo sozinha. Se não voltar em 1 minuto, desligue e ligue o computador da TV." |
| `VideosFailing` | "Os últimos vídeos falharam. A TV tenta de novo a cada 30 segundos. Se a internet do bar estiver boa, desligue e ligue o computador da TV." |
| `NotAdvancing` | "A música está parada. Se for propaganda, espere. Se não voltar em 1 minuto, toque em Pular." |

4. **Playlist da casa vazia:** "Sem playlist da casa: a TV fica em silêncio quando não há pedidos. Fale com quem instalou o Juker."
5. **"Tocando agora":** título, artista e "Comanda 12" ou "Playlist da casa"; botões "Pausar" (ou "Continuar"), "Pular", "Não tocar mais aqui" e, se é de uma comanda, "Bloquear comanda 12". Nada tocando: "Nada tocando agora.", sem botões.
6. **Controles:** "Pausar pedidos" (só enquanto o bar aceita) e "Recomeçar a fila". Vêm antes da fila porque, no celular, uma fila cheia ocupa várias telas.
7. **"Fila":** posição, título, artista, comanda e hora do pedido ("21h47", no fuso do bar); botões "Remover", "Não tocar mais aqui" e "Bloquear comanda 12". Sem pedidos: "A fila está vazia".
8. **"Comandas bloqueadas":** cada número com "Desbloquear". Sem nenhuma, a seção não aparece.

{m} = minutos completos desde `LastSeenAt` ou `PausedAt`, nunca menos de 1; sem essa hora, 1. {endereço} = `Juker:PublicUrl` sem o `https://`; sem a chave, o endereço da requisição.

**Confirmação.** Pular, pausar, continuar, remover, pausar pedidos, voltar a receber, desbloquear e desfazer valem no primeiro toque. As outras abrem um diálogo (`data-confirm`, da SPEC-0048), com um botão que repete o nome da ação e "Cancelar"; sem JavaScript, o botão envia direto:

| Ação | Pergunta |
|---|---|
| "Não tocar mais aqui" | "Tirar “{título}” do Juker neste bar?" |
| "Bloquear comanda 12", numa música | "Bloquear a comanda 12 até o fim da noite? As músicas dela saem da fila. Pediram por ela {n} aparelhos." Com um só: "Pediu por ela 1 aparelho." |
| "Bloquear", no formulário | "Bloquear a comanda 12 até o fim da noite? As músicas dela saem da fila." |
| "Recomeçar a fila" | "Tirar todos os pedidos e pedir o código da TV de novo a todos?" |

{n} = aparelhos diferentes entre a música que toca e as que esperam daquela comanda.

No formulário "Bloquear comanda nº", um script pequeno copia o número para a pergunta, por `textContent`, a cada mudança do campo. O campo tem `required` e `pattern="[0-9]{1,5}"`: vazio ou com letra, o navegador avisa e o diálogo não abre. O servidor confere de novo (422).

**Regras das ações:**
- "Pular" e "Remover" levam o pedido que estava na tela: se ele já não toca ou já não espera, a música nova não muda.
- "Não tocar mais aqui" veta a música neste bar (`SetBannedAsync`), chama `RemoveAsync` com o `requestId` e, se ela recusar, `SkipAsync` com o mesmo `requestId`; recusa dessas duas não vira erro na tela. Depois aparece "“{título}” não toca mais aqui." com "Desfazer", só enquanto a música da `vetada` estiver fora deste bar (`Playable` falso).
- "Desfazer" libera a música; o pedido tirado não volta.
- "Recomeçar a fila" encerra todas as entradas, troca o código e o passe e tira os pedidos que esperam. A música que toca continua.

**Design:** tokens e componentes da SPEC-0007 (`AdminLayout`, `Button`, `Field`, `Notice`, `Badge`, `SongRow`, `Dialog`) e `LiveRegion`, da SPEC-0048. Em 390 px, uma coluna: "Tocando agora" num cartão de destaque com "Pausar" e "Pular" grandes, lado a lado, e cada pedido num cartão com os botões embaixo. Em 1280 px, duas colunas: TV, faixas, música atual, controles e bloqueadas à esquerda; fila em linhas à direita. Vermelho só em "Bloquear" e "Recomeçar a fila". Os botões que enviam usam `data-once`, contra toque duplo. Texto de 14 px ou mais.

**Arquivos/módulos afetados:** ver `touches`.

**Liberdade de implementação:** nomes internos, componentes e arquivos JavaScript da pasta `admin`, classes de CSS, modelos passados às páginas e arranjo de pastas dentro de `touches`.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Entrar | usuário `ana` e a senha gerada pelo comando | 303 `/admin` e cookie da equipe | IT-01, E2E-01 |
| Já conectado | GET `/admin/entrar` com sessão | 303 `/admin` | IT-01 |
| Senha errada | senha `errada` | 422 com o texto; usuário mantido, senha vazia | IT-01, E2E-01 |
| Muitas tentativas | 6ª senha errada da mesma rede para `ana` | 429 com o texto | IT-01 |
| Contato na tela de entrar | `Juker:Contact` = `juker@exemplo.com`; sem a chave | o contato; "não configurado" | IT-01 |
| Mostrar senha | caixa marcada | a senha digitada fica legível | E2E-02 |
| Sair | "Sair" | 303 `/admin/entrar`; a sessão antiga não vale mais | IT-01, E2E-02 |
| Situação da TV | tabela do UT-01 | o texto de cada situação, com {m} e {endereço} | UT-01, IT-03, E2E-01, E2E-02 |
| Avisos e faixas | tabela do UT-02 | um texto por situação; aviso da TV some sem sinal | UT-02, E2E-02 |
| Música atual e fila | tabela do UT-03 | botões certos para comanda, playlist da casa, pausa e nada tocando; controles antes da fila | UT-03, IT-03 |
| Atualização sozinha | muda a música ou a TV | a página muda em até 3 s, sem recarregar; o trecho não tem cabeçalho | IT-03, E2E-01 |
| Pular | `requestId` da música atual, com a TV ligada | a resposta já mostra a próxima | IT-04, E2E-01 |
| Pular atrasado | o mesmo `requestId` de novo; `requestId=abc` | 303 e a música nova continua | IT-04 |
| Pausar e continuar | os dois botões; "Pular" com a música pausada | a faixa aparece e some; pular também tira da pausa | IT-04, E2E-01 |
| Remover | pedido que espera | 303 e ele sai da fila | IT-05, E2E-01 |
| Remover recusado | pedido que já toca; id inexistente | 422 com o texto de cada caso | IT-05 |
| Parar e voltar a receber | `aceitar=0`, depois `aceitar=1`; `aceitar=x` | faixa aparece e some; `x` não muda nada | IT-05, E2E-01 |
| Vetar a que toca | música da casa ou de comanda | vetada, pulada e aviso com "Desfazer" | IT-06, E2E-01 |
| Vetar a que espera | pedido da comanda 7 | vetada e fora da fila | IT-06 |
| Vetar música inexistente | `mediaId` que não existe; `mediaId=abc` | 422 "Não achamos essa música." | IT-06 |
| Desfazer o veto | "Desfazer" | a música volta a aparecer na busca; o pedido não volta | IT-06, E2E-01 |
| Diálogo de bloqueio | pedidos de 1 e de 2 aparelhos; pelo formulário, com 12 no campo | "Pediu por ela 1 aparelho."; "Pediram por ela 2 aparelhos."; a pergunta com o 12 e sem a frase | UT-04, E2E-01 |
| Bloquear | comanda 12, uma tocando e duas esperando | as duas saem, a que toca acaba e 12 entra em "Comandas bloqueadas" | IT-07, E2E-01 |
| Bloquear comanda inválida | 301 (faixa 1–300); `12a`; vazia | 422 "Comanda inválida." | IT-07 |
| Desbloquear | comanda 12 | sai da lista e pode pedir de novo | IT-07, E2E-01 |
| Recomeçar a fila | três pedidos esperando e uma música tocando | fila vazia, entradas encerradas, código novo, a música continua | IT-08, E2E-01 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | chamar cada rota `Staff` sem sessão e com a sessão de um cliente | 303 `/admin/entrar` e nada muda; com a sessão da equipe, a rota responde | `v5.0.0-8.2.1` | IT-02 |
| AB-02 | acesso | equipe de `rock` usa pedido, música e comanda tirados da tela de `samba` | 422 "Esse pedido não existe." ou nenhum efeito, e `samba` fica igual; em `rock`, a mesma ação funciona | `v5.0.0-8.2.2` | IT-09 |
| AB-03 | acesso | mandar `venue` ou `slug` de outro bar no formulário | campo ignorado; vale o bar da sessão | `v5.0.0-15.3.3` | IT-09 |
| AB-04 | acesso | adivinhar a senha de `ana` | da 6ª tentativa em diante, 429, mesmo com a senha certa; antes do limite, a senha certa entra | `v5.0.0-6.3.1` | IT-01 |
| AB-05 | acesso | usar o cookie copiado antes de "Sair" | 303 `/admin/entrar` | `v5.0.0-7.4.1` | IT-01 |
| AB-06 | acesso | título de música com `<script>` na tela da equipe | aparece como texto, na lista e no diálogo | `v5.0.0-1.2.1` | IT-03 |

### 6.3 Propriedades
Nenhuma — a página só mostra e repassa; ordem, limites e bloqueio são provados com entradas geradas na SPEC-0018.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — tela nova; nenhuma página da equipe existe ainda.

### 7.2 Testes Unitários
- **UT-01** — Dado a situação da TV (nunca conectada; ligada; sem falar há 20 s, 1 min 59 s e 12 min; conectada que ainda não falou), quando a linha da TV é desenhada, então mostra o texto de cada situação com 1, 1, 12 e 1 min, e {endereço} é `juker.exemplo` com `Juker:PublicUrl` = `https://juker.exemplo` e `localhost:5080` sem a chave.
- **UT-02** — Dado cada `PlayerProblem` com a TV ligada e sem sinal, música pausada há 40 s e há 7 min, pedidos pausados e playlist da casa vazia, quando o trecho é desenhado, então aparece só o texto daquela situação, com o botão da faixa, e nenhum aviso da TV quando ela está sem sinal.
- **UT-03** — Dado uma música de comanda, uma da casa, a pausa, nada tocando e a fila com e sem pedidos, quando o trecho é desenhado, então os botões e textos são os da seção 6; a da casa não tem "Bloquear comanda", um pedido de 00:47 UTC mostra "21h47" e, com 60 pedidos, "Pausar pedidos" e "Recomeçar a fila" vêm antes da fila no HTML.
- **UT-04** — Dado a comanda 12 com pedidos de 1 aparelho e de 2 aparelhos (um deles com a música que toca), quando o diálogo de bloqueio é desenhado, então termina em "Pediu por ela 1 aparelho." e em "Pediram por ela 2 aparelhos.", e nenhum código de aparelho aparece no HTML; o campo de "Bloquear comanda nº" tem `required` e `pattern="[0-9]{1,5}"`.

### 7.3 Testes de Integração
- **IT-01** — Dado a usuária `ana` criada por comando e `Juker:Contact` com `juker@exemplo.com`, quando ela entra com a senha gerada em maiúsculas e sem hífens, então recebe 303 `/admin` e o cookie da equipe por 30 dias; `/admin/entrar` responde 303 `/admin`; depois de "Sair", o cookie copiado leva a `/admin/entrar`; senha errada dá 422 com o usuário no campo e sem a senha; a 6ª tentativa seguida dá 429 mesmo com a senha certa; e a tela mostra o contato, ou "não configurado" num host sem a chave.
- **IT-02** — Dado um pedido esperando no bar `rock`, quando cada rota `Staff`, GET `/admin` entre elas, é chamada sem sessão e com a sessão da comanda 12, então todas respondem 303 `/admin/entrar` e fila, pausa, bloqueios e código continuam iguais; com a sessão de `ana`, GET `/admin` responde 200.
- **IT-03** — Dado a comanda 12 tocando com a TV ligada e pedidos das comandas 7 e 30, um deles com `<script>alert(1)</script>` no título, quando `ana` abre `/admin` e `/admin/trecho`, então os dois mostram "TV ligada", o código de `GetPinAsync`, a música atual, a ordem justa com hora e comanda e o título como texto, e o trecho não tem o cabeçalho.
- **IT-04** — Dado três músicas da casa, a TV ligada e a primeira tocando, quando `ana` envia "Pular" com o pedido atual, de novo com o mesmo e com `abc`, então a segunda começa na primeira vez e continua nas outras duas; "Pausar" mostra "Música pausada há 1 min.", e "Pular" depois disso toca a terceira sem a faixa.
- **IT-05** — Dado pedidos das comandas 7 e 30 esperando e um da 12 tocando, quando `ana` remove o da 7, tenta remover o da 12 e um id inexistente, então a resposta é 303 sem o da 7, 422 "Essa música não está mais esperando." e 422 "Esse pedido não existe."; `aceitar=0`, `aceitar=x` e `aceitar=1` param, mantêm parado e voltam a receber pedidos.
- **IT-06** — Dado uma música da comanda 12 tocando com a TV ligada e outras da 7 e da 30 esperando, quando `ana` veta a da 7, depois a que toca, e desfaz a da 7, então a da 7 sai da fila, a que toca é pulada e a da 30 começa, as duas vetadas somem de `SearchAsync`, a página de `vetada` mostra o aviso com "Desfazer", a desfeita volta à busca sem voltar à fila e perde o aviso, e `mediaId` inexistente e `abc` dão 422.
- **IT-07** — Dado a comanda 12 com uma música tocando e duas esperando, quando `ana` bloqueia 12, bloqueia de novo, tenta 301, `12a` e vazio e depois desbloqueia, então as três saem, a repetição não dá erro, as inválidas dão 422 "Comanda inválida.", 12 entra e sai de "Comandas bloqueadas" e volta a poder pedir.
- **IT-08** — Dado três comandas dentro do bar, três pedidos esperando e uma música tocando, quando `ana` recomeça a fila, então nenhum pedido espera, as três sessões não valem mais, `EnterAsync` recusa o passe de antes e aceita o novo, a página mostra o código novo e a música atual é a mesma.
- **IT-09** — Dado os bares `rock` e `samba`, cada um com um pedido esperando e uma música tocando, quando `ana`, de `rock`, envia remover, pular, vetar e bloquear com os dados de `samba` e com `venue` e `slug` de `samba` a mais, então `samba` continua igual em fila, veto e bloqueio; e as mesmas ações com os dados de `rock` funcionam.

### 7.4 Testes de Contrato
- N/A — as specs que usam esta tela dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando com três músicas na playlist da casa, quatro para pedir (P1 a P4) e a usuária `ana`, em 1280×800, quando ela abre `/admin`, erra a senha uma vez e entra, então vê "Nenhuma TV conectada."; a TV de mentira conecta e fala, e a página passa sozinha a "TV ligada" com a primeira música da casa. A comanda 7 pede P1, a 12 pede P2 e P3 e a 30 pede P4, e a fila mostra P1, P2, P4 e P3. Ela toca em "Pular" (toca P1), "Pausar", "Continuar" e "Remover" em P4; confirma "Não tocar mais aqui" em P1 (toca P2 e aparece o aviso) e toca em "Desfazer"; toca em "Pausar pedidos" e "Voltar a receber pedidos"; em "Bloquear comanda 12" lê "Pediram por ela 2 aparelhos." e confirma: a fila esvazia e, quando a TV fala, toca uma da casa. Ela desbloqueia a 12, digita 12 em "Bloquear comanda nº", lê a pergunta com o 12 e sem a frase dos aparelhos e cancela. A comanda 7 pede P4 e ela confirma "Recomeçar a fila"; então a fila fica vazia, a música da casa continua e o axe não acha violação em nenhuma das duas telas.
- **E2E-02** — Dado outro bar igual, em 390×844, quando `ana` marca "Mostrar senha" e entra, a TV fala com o problema de som e depois o relógio avança 2 min sem ela falar, então a senha fica legível, o aviso "A TV está sem som." aparece sem recarregar e dá lugar a "TV sem sinal há 2 min."; nada passa da largura da tela, o axe não acha violação, e "Sair" volta para a tela de entrar.

### 7.6 Outros
- N/A — sem requisito de carga além do piloto.

**Dublês e dados de teste:** nenhum módulo falso; bar, equipe e catálogo por `RunAdminAsync` (a senha gerada sai na saída do comando `staff`). Nos testes de integração os pedidos entram por `IQueueModule.AddAsync`, cada chamada direta a um módulo roda num escopo de DI próprio, como numa requisição, a TV fala por `POST /api/v1/tv/sync` com `UseSession(AccessPolicies.Tv, token)`, e os textos são comparados depois de `WebUtility.HtmlDecode`, com `AllowAutoRedirect` desligado para ver o 303. No E2E a tela do cliente não entra: os pedidos vêm de `TestControlClient.AddRequestAsync`, cada um de um aparelho novo, e a TV é o `TestTv`, que fala de novo antes de cada passo que depende de "TV ligada". Slug, usuário e títulos ganham um final único por caso, porque o AppHost e o catálogo são de todos os testes e usuário não se repete entre bares. O Playwright responde às miniaturas de `i.ytimg.com` com uma imagem local.

**Ambiente de execução:** local com Docker e CI; os E2E rodam em Chromium.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela nova.
- **Compatibilidade:** N/A — nenhuma tela da equipe existe ainda.
- **Observabilidade:** N/A — o host já registra requisição e erro; o histórico do que o gerente fez não é guardado.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: entrar e proteger**
- [x] Red: IT-01 e IT-02 com a tag `SPEC-0023:<ID>`, falhando porque as rotas não existem
- [x] Green: tela de entrar, sair e as rotas com a política `Staff`
- [x] Refactor e validação (G2/G3)

**Fase 2: página "Agora"**
- [x] Red: UT-01, UT-02, UT-03, UT-04 e IT-03 falhando pelo motivo certo
- [x] Green: trecho ao vivo com TV, faixas, avisos, música atual, controles, fila e bloqueadas
- [x] Refactor e validação (G2/G3)

**Fase 3: ações**
- [x] Red: IT-04 a IT-09 falhando pelo motivo certo
- [x] Green: os POST da seção 6, os diálogos e o número digitado na pergunta do bloqueio
- [x] Refactor e validação (G2/G3)

**Fase 4: jornada**
- [x] Red: E2E-01 e E2E-02 com os page objects de Entrar e Agora, falhando no primeiro passo que falta
- [x] Green: ajustes de disposição, foco e contraste nos dois tamanhos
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 5/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 179ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 14 aviso(s)) — da3ff35 | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:48.73); suítes afetadas 5/14: web exit 0 (duration: 11s 190ms); it_produto exit 0 (duration: 4s 569ms); e2e exit 0 (duration: 4m 48s 157ms); arquitetura exit 0 (duration: 3s 495ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 14 aviso(s)); lint exit 0 () — 79ce85c | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 659ms) — 79ce85c | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 2058b7e (ACH-01 e ACH-07 resolvidos; minors registrados) — 2058b7e | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:44.19); test exit 0 (duration: 5m 18s 177ms); test_integration exit 0 (duration: 5m 15s 430ms); test_e2e exit 0 (duration: 4m 47s 566ms); arch_test exit 0 (duration: 3s 215ms); security_scan exit 0 ([90m11:20AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 40b26d5 | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 7252061 (árvore suja) | 2026-12-26 |

### Histórico de reprovações
- G4 FAIL 2026-12-26 — 1 major: toque duplo em Pular ou Remover atinge também a página nova e outra música; 5 minors — 1f16f67
- G4 PASS 2026-12-26 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T12:22:45Z | review | major | toque-duplo-na-pagina-nova | now.js: data-once só segura a página antiga; o segundo toque cai no mesmo ponto da página nova e pula ou remove outra música, ou pausa o bar; contraria as seções 5 e 6 | teste:tests/Juker.E2ETests/Admin/DoubleTapTests.cs | vermelho em 422a27b (pulava duas músicas), verde em 647f8d6; revisor repetiu com relógio e toque de verdade (manual) | 2027-06-24 |
| ACH-02 | 2026-12-26T12:22:45Z | review | minor | tela-muda-debaixo-do-dedo | NowFragment.razor:99-114: quando a música vira, a fila sobe um cartão e um toque logo depois da troca atinge o pedido seguinte |  |  |  |
| ACH-03 | 2026-12-26T12:22:45Z | review | minor | recusa-deixa-endereco-morto | NowEndpoints.cs:163-177: depois do 422 o endereço fica o da ação; aberto por GET dá 405 com texto genérico, e recarregar pergunta se quer reenviar |  |  |  |
| ACH-04 | 2026-12-26T12:22:45Z | review | minor | volta-ao-topo | depois do 303 a página abre no topo; tirar três músicas do fim da fila é rolar três vezes |  |  |  |
| ACH-05 | 2026-12-26T12:22:46Z | review | minor | spec-desatualizada | TV sem sinal há {m} min não tem teto: ao abrir o bar mostra algo como há 960 min; propor emenda à pessoa |  |  |  |
| ACH-06 | 2026-12-26T12:22:59Z | review | minor | repetido-com-a-tv | Redirects.cs, NowModel.cs:33 e SignInEndpoints.cs:44-48 repetem o 303, o endereço sem https e o 429 de TvEndpoints.cs; Tv/** está fora do touches |  |  |  |
| ACH-07 | 2026-12-26T13:37:30Z | review | minor | trava-no-instante-em-que-aparece | first-second.js:19: o navegador registra a primeira pintura alguns ms depois dela; nesse intervalo a conta volta para a abertura e, com resposta de mais de 1 s, o envio passa | teste:tests/Juker.E2ETests/Admin/DoubleTapTests.cs | com a reserva antiga (?? 0) o caso novo de 2058b7e falha; com a de 79ce85c passa, 5 de 5 (manual) | 2027-06-24 |
| ACH-08 | 2026-12-26T13:37:30Z | review | minor | script-que-chega-tarde | AdminLayout.razor:6: com first-second.js atrasado, o toque duplo volta a valer; risco só na primeira página depois de uma versão nova; aceito |  |  |  |
| ACH-09 | 2026-12-26T13:37:30Z | review | minor | toque-ignorado-em-silencio | quem toca de propósito no primeiro segundo não recebe aviso; olhar na noite piloto; aceito |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O gerente conduz a noite pelo celular ou pelo computador. Ele entra com usuário e senha e vê, numa tela só que se atualiza sozinha, a situação da TV, a música atual e a fila. Dali ele pausa, pula, remove, tira uma música do bar (e desfaz), para e volta a receber pedidos, bloqueia e libera comandas e recomeça a fila. O que não dá para desfazer pergunta antes, e um toque duplo não atinge a música seguinte.

### Como foi feito
Testes em `e4ca63f` (esqueleto), `d2e6d60`, `ab861d0`, `422a27b`, `efb904d` e `2058b7e`; código em `a00d4ea`, `5647b14`, `6a3f4c4`, `2b3128f`, `647f8d6` e `79ce85c`.

- `SignInEndpoints` cuida de entrar e sair; `NowEndpoints` tem as outras doze rotas, com o bar sempre vindo da sessão; `NowFragment` desenha o trecho ao vivo.
- A primeira revisão achou que um toque duplo atingia a página nova e pulava ou removia outra música. `first-second.js` segura os envios no primeiro segundo depois de a página aparecer; os testes falhavam antes. A segunda revisão aprovou.
- Decisões tomadas aqui: vetar com `requestId` malformado não muda nada; `/admin/fila/abc/remover` responde 404; hora sem zero à esquerda ("9h05"); a comanda recusada continua no campo; a pergunta de bloqueio é uma por comanda.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Mostra o texto de cada situação com 1, 1, 12 e 1 min, e {endereço} é `juker.exemplo` com `Juker:PublicUrl` = `https://juker.exemplo` e `localhost:5080` sem a chave | PASS | `TvLineTests.cs`; CI 51960299749 do PR 40 |
| UT-02 | Aparece só o texto daquela situação, com o botão da faixa, e nenhum aviso da TV quando ela está sem sinal | PASS | `WarningTests.cs`; CI 51960299749 do PR 40 |
| UT-03 | Os botões e textos são os da seção 6; a da casa não tem "Bloquear comanda", um pedido de 00:47 UTC mostra "21h47" e, com 60 pedidos, "Pausar pedidos" e "Recomeçar a… | PASS | `FragmentRulesTests.cs`, `NowPlayingTests.cs`, `QueueTests.cs`; CI 51960299749 do PR 40 |
| UT-04 | Termina em "Pediu por ela 1 aparelho." e em "Pediram por ela 2 aparelhos.", e nenhum código de aparelho aparece no HTML; o campo de "Bloquear comanda nº" tem… | PASS | `BlockQuestionTests.cs`; CI 51960299749 do PR 40 |
| IT-01 | Recebe 303 `/admin` e o cookie da equipe por 30 dias; `/admin/entrar` responde 303 `/admin`; depois de "Sair", o cookie copiado leva a `/admin/entrar`; senha errada… | PASS | `SignInTests.cs`; CI 51960299749 do PR 40 |
| IT-02 | Todas respondem 303 `/admin/entrar` e fila, pausa, bloqueios e código continuam iguais; com a sessão de `ana`, GET `/admin` responde 200 | PASS | `AccessTests.cs`; CI 51960299749 do PR 40 |
| IT-03 | Os dois mostram "TV ligada", o código de `GetPinAsync`, a música atual, a ordem justa com hora e comanda e o título como texto, e o trecho não tem o cabeçalho | PASS | `FragmentCostTests.cs`, `NowTests.cs`, `PrivacyTests.cs`; CI 51960299749 do PR 40 |
| IT-04 | A segunda começa na primeira vez e continua nas outras duas; "Pausar" mostra "Música pausada há 1 min.", e "Pular" depois disso toca a terceira sem a faixa | PASS | `PlayerControlTests.cs`; CI 51960299749 do PR 40 |
| IT-05 | A resposta é 303 sem o da 7, 422 "Essa música não está mais esperando." e 422 "Esse pedido não existe."; `aceitar=0`, `aceitar=x` e `aceitar=1` param, mantêm parado e… | PASS | `QueueControlTests.cs`; CI 51960299749 do PR 40 |
| IT-06 | A da 7 sai da fila, a que toca é pulada e a da 30 começa, as duas vetadas somem de `SearchAsync`, a página de `vetada` mostra o aviso com "Desfazer", a desfeita volta… | PASS | `BanTests.cs`, `InterruptedActionTests.cs`; CI 51960299749 do PR 40 |
| IT-07 | As três saem, a repetição não dá erro, as inválidas dão 422 "Comanda inválida.", 12 entra e sai de "Comandas bloqueadas" e volta a poder pedir | PASS | `BlockTests.cs`; CI 51960299749 do PR 40 |
| IT-08 | Nenhum pedido espera, as três sessões não valem mais, `EnterAsync` recusa o passe de antes e aceita o novo, a página mostra o código novo e a música atual é a mesma | PASS | `InterruptedActionTests.cs`, `QueueControlTests.cs`; CI 51960299749 do PR 40 |
| IT-09 | `samba` continua igual em fila, veto e bloqueio; e as mesmas ações com os dados de `rock` funcionam | PASS | `VenueSeparationTests.cs`; CI 51960299749 do PR 40 |
| E2E-01 | Vê "Nenhuma TV conectada."; a TV de mentira conecta e fala, e a página passa sozinha a "TV ligada" com a primeira música da casa. A comanda 7 pede P1, a 12 pede P2 e… | PASS | `AdminNightTests.cs`, `DoubleTapTests.cs`; CI 51960299749 do PR 40 |
| E2E-02 | A senha fica legível, o aviso "A TV está sem som." aparece sem recarregar e dá lugar a "TV sem sinal há 2 min."; nada passa da largura da tela, o axe não acha… | PASS | `AdminNightTests.cs`; CI 51960299749 do PR 40 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — o resultado do próprio toque vem na resposta (IT-04); 18 consultas por atualização, e o número não cresce com a fila (IT-03); outro bar não é visto nem mudado (IT-09); sem violação de acessibilidade no axe em 390×844 e 1280×800 (E2E-01, E2E-02)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Propostas de emenda para a pessoa decidir: "TV sem sinal" em horas depois de 60 min; voltar ao endereço `/admin` depois de um erro; manter a rolagem depois de remover. Para olhar na noite piloto: a tela que muda debaixo do dedo quando a música vira (ACH-02). Para depois: a fila é lida duas vezes por atualização, e a resposta "nada mudou" economizaria dados no celular. Falta conferir num iPhone de verdade.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 40, com merge commit.

### Pendências
Propostas de emenda para a pessoa decidir: "TV sem sinal" em horas depois de 60 min; voltar ao endereço `/admin` depois de um erro; manter a rolagem depois de remover. Para olhar na noite piloto: a tela que muda debaixo do dedo quando a música vira (ACH-02). Para depois: a fila é lida duas vezes por atualização, e a resposta "nada mudou" economizaria dados no celular. Falta conferir num iPhone de verdade.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | O painel vira uma tela só, Agora, atualizada a cada 3 s: pular, pausar, remover, não tocar mais aqui, bloquear comanda e recomeçar a fila; conta criada por comando; saem ajustes, números da noite e conexão da TV por código | Só o que o gerente usa na primeira noite; páginas do servidor e consulta periódica (ADR-0020, ADR-0021) | SPEC-0014, SPEC-0036 | thomas, 2026-12-24 |
