---
id: SPEC-0021
title: Tela da TV
tier: full
type: feature
user_facing: true
security: [acesso, integracao]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0007, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020, SPEC-0045]
consumes_contract: []
contract_version: 2
touches: ["src/Web/Juker.Web/Tv/**", "src/Web/Juker.Web/wwwroot/js/tv/**", "src/Web/Juker.Web/wwwroot/css/tv.css", "tests/Juker.Web.UnitTests/Tv/**", "tests/Juker.IntegrationTests/Web/Tv/**", "tests/Juker.E2ETests/Tv/**", "tests/Juker.E2ETests/Pages/Tv/**", "tests/Juker.TestKit.E2E/FakePlayer/**", "docs/testing.md"]
adrs: [ADR-0007, ADR-0020, ADR-0021, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:e5c13a79ad8fb6bb5b427ecc5df75505728d08a2f2572bf0ed31f57b8aedfd1f;emendas=1
---

# SPEC-0021 — Tela da TV

## 1. Visão Geral
A TV do bar mostra o clipe que toca, de que comanda ele é, o que vem depois e o QR Code para pedir. A equipe conecta uma vez, com o usuário e a senha do painel, e não mexe mais. Vídeo que trava é trocado sozinho. Se o Juker cair, a TV termina a música e segue com as da casa. Se a internet do bar cair, a música para e volta sozinha com ela. Se faltar som, a TV diz o que apertar.

## 2. Motivação & Escopo
**Motivação:** a TV é o Juker para quem está na mesa. Ela passa a noite ligada sem ninguém no computador, com um player que não é nosso e que às vezes recusa, trava ou fica mudo. Silêncio numa sexta-feira é a pior falha que o Juker pode ter.

**Objetivos (dentro do escopo):**
- Conectar a TV do bar com o usuário e a senha do painel.
- Tocar o que o servidor manda, com quem pediu, as próximas, o código e o QR Code sempre à vista.
- Obedecer à decisão da SPEC-0045 no navegador e avisar som bloqueado, pausa, queda e janela repetida.
- Player falso, para os testes desta e das próximas specs.

**Não-objetivos (fora do escopo):**
- O que toca, freio, vídeo que sai do catálogo e desenho do QR Code: SPEC-0020. Vídeo parado, reserva sem o Juker e escolha do aviso: SPEC-0045. Avisos no painel: SPEC-0023. Teste com o YouTube de verdade: SPEC-0043. Mais de uma TV por bar: usa-se divisor HDMI.

## 3. Dependências
- **Implementações necessárias:** SPEC-0007 (base das telas), SPEC-0011 (senha da equipe), SPEC-0013 (código da TV), SPEC-0015 (catálogo), SPEC-0018 (fila), SPEC-0020 (batida, conexão da TV e rotas de teste) e SPEC-0045 (`core.js`, `statusOf` e `errorOf`).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — nenhuma conta ou chave; nenhum teste sai para a internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. A SPEC-0007 deixou `Tv/TvLayout.razor` pronto e `css/tv.css` vazio; a SPEC-0009 já libera o YouTube na política de segurança de `/tv`; a SPEC-0045 deixou a decisão pronta em `js/tv/core.js`.

**Decisão:** uma página Razor com todo o HTML e cinco módulos em `wwwroot/js/tv/`. O `core.js` decide; os outros quatro só contam o que houve e executam o que ele manda. Há um player só, a noite toda.
- Todo texto fixo nasce no HTML, escondido. O `screen.js` mostra o bloco certo e preenche os espaços com `textContent`.
- A palavra "youtube" só pode aparecer no `youtube.js` (SPEC-0007). Por isso o `main.js` importa o player pelo endereço que está no atributo `data-player` da página.

**Justificativa:** o que é difícil de testar no navegador já foi provado fora dele. Trocar de fonte de vídeo mexe num arquivo só.

**Desvio do padrão existente:** Nenhum. A TV continua perguntando com a aba escondida, como manda o ADR-0021.

**Alternativas descartadas:** um player novo por música (perde a permissão de som); código de pareamento na TV (mais um código para a equipe).

**ADRs:** ADR-0007 (só um arquivo conhece o fornecedor), ADR-0020 (página estática com JavaScript pequeno), ADR-0021 (batida de 2 s) e ADR-0024 (regras do player).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** cada chamada tem limite de 5 s — E2E-02.
- **Segurança:** ver 6.2. O computador da TV fica só com o cookie da TV — IT-02.
- **Privacidade e dados pessoais:** N/A — a tela mostra o número da comanda e nada de quem pediu; o navegador não guarda nada além do cookie da TV.
- **Disponibilidade e resiliência:** vídeo que trava volta sozinho e, sem o Juker, toca a reserva — E2E-02.
- **Acessibilidade (UI):** WCAG 2.2 AA na conexão e na tela conectada; o botão de ligar o som recebe o foco e funciona pelo teclado — E2E-01 e E2E-03.
- **Custo:** N/A — o player não gasta cota nem pede chave.

## 6. Artefato A — Contrato
**Interface:** a equipe abre `/tv` no computador da TV, entra uma vez com o usuário e a senha do painel, e a página toca sozinha a noite toda.
`GET /tv` mostra a conexão ou a tela; `POST /tv/entrar` conecta. As duas rotas são anônimas (SPEC-0009).
Conectada, a página só fala com `/api/v1/tv/**` (SPEC-0020) e com o player do YouTube.
O `core.js` da SPEC-0045 decide tudo: entram eventos, saem comandos, e os outros módulos executam.
Nos testes, um player falso entra no lugar do YouTube. Os textos entre aspas são finais.

| Rota | Situação | Resposta |
|---|---|---|
| `GET /tv` | aberta por número de IP | 200, só "Abra {endereço}/tv. Pelo número, o YouTube não toca.", sem formulário nem script |
| `GET /tv` | sem TV conectada neste navegador, ou com código que não vale mais | 200, a página "Conectar esta TV" |
| `GET /tv` | com o cookie de uma TV válida | 200, a tela conectada |
| `POST /tv/entrar` (`usuario`, `senha`) | deu certo | 303 `/tv`, com o cookie da TV |
| `POST /tv/entrar` | senha errada; tentativas demais | 422, "Usuário ou senha inválidos."; 429, "Muitas tentativas. Espere 15 minutos e tente de novo." (texto da TV, que não tem dados móveis; o do painel não muda) |
| `POST /tv/entrar` | por número de IP | 422, o mesmo texto do `GET`, sem conferir a senha |

- **Número de IP** é o host da requisição escrito como IPv4 ou IPv6, `127.0.0.1` também; `localhost` vale. O YouTube recusa quase todo vídeo de página aberta assim. `{endereço}` é `Juker:PublicUrl` sem o `https://`; sem a chave, o texto é "Abra esta página pelo endereço do Juker, não pelo número."
- **"Conectar esta TV":** "Entre com o usuário e a senha do painel.", campos "Usuário" e "Senha", botão "Conectar", "Esta TV vai continuar conectada. A anterior será desligada." e "Se o navegador oferecer para salvar a senha, escolha Nunca." Depois de um erro, o texto vem em `Notice` de erro, o usuário continua no campo e a senha volta vazia.
- **`POST /tv/entrar`,** nesta ordem: confere o IP; `SignInAsync`, com `NetworkKey.Of` do endereço da conexão; `ConnectTvAsync` do bar da pessoa; `SignOutAsync` da sessão que acabou de abrir, mesmo que conectar falhe; grava só o cookie da TV, até o `ExpiresAt`. Se este navegador tem uma sessão do painel, ela também é encerrada e o cookie dela some; como a rota é anônima, ela é lida por `AuthenticateAsync(AccessPolicies.Staff)`, e o código vem de `TokenOf` (SPEC-0009).

**Tela conectada.** No alto, o nome do bar. O vídeo ocupa 70% ou mais da largura; ao lado ficam "A seguir" e o convite; embaixo, a faixa. Nada aparece por cima do vídeo. "Vídeos do YouTube" fica sempre à vista. Quem escolhe o bloco é a `view` da SPEC-0045; os textos são daqui.

| Quando | Onde | O que aparece |
|---|---|---|
| `screen` é `song` | faixa | "Tocando agora", título, artista, selo ("Clipe", "Karaokê", "Letra" ou "Ao vivo"; outro tipo, sem selo) e "Pedido da comanda 12" ou "Playlist da casa" |
| `next` tem itens | ao lado | "A seguir", até 3, com título, artista e "Comanda 7" |
| `invite` é `open` | ao lado | "Peça sua música", o QR Code, "Código 4821" e o endereço por extenso |
| `invite` é `closed` | ao lado | "Pedidos pausados", no lugar do convite inteiro |
| `screen` é `empty` | no lugar do vídeo e do lado | "A fila está vazia", "Aponte a câmera e peça a primeira música" e o QR Code grande, com código e endereço; com pedidos pausados, só "A fila está vazia" |
| `invite` é `askStaff` | no convite | "Peça o código à equipe do bar", no lugar do QR Code e do código; o endereço fica |
| `screen` é `waiting` | no lugar do vídeo | nada: fica escuro |
| `notice` é `playerNotReady` | faixa | "O YouTube não abriu. Tentando de novo…" |
| `notice` é `soundBlocked` | faixa | botão "Aperte Enter para ligar o som", com o foco |
| `notice` é `offline` | faixa | "Sem conexão com o Juker. Tentando de novo…" |
| `notice` é `paused` | faixa | "Pausado pelo bar" |
| `notice` é `retry` | faixa | "O vídeo não tocou. Tentando de novo em {n} s…", com os segundos de `retryIn` |
| outra janela assumiu | tela toda | "O Juker está aberto em outra janela." |

**Os outros módulos**
- `main.js`: a cada 0,5 s, a cada aviso do player e na hora em que a aba volta a aparecer, manda ao `core.js` o que o player diz e um `tick`. O `at` é `performance.now()` em segundos, que não pula quando o relógio do computador é acertado. Pede a trava `juker-tv` do `navigator.locks` com `steal`: a janela mais nova toca; a antiga para o vídeo e a batida, avisa e espera a trava. Quando a recebe, segura por 5 s: se outra janela a tomar nesse tempo (era só uma recarga), volta a esperar; senão, abre `/tv` de novo assim que o Juker responder. Mantém a tela acesa com `navigator.wakeLock`, quando existir, pedido de novo quando a aba volta.
- `api.js`: faz a chamada, com limite de 5 s, e devolve `answer` ou `silence`. 401: abre `/tv` de novo, que pede para conectar. `screen.js`: escreve a `view`. O clique em "Aperte Enter para ligar o som" manda tocar ali mesmo, sem esperar a batida: o navegador só libera o som dentro do clique.
- `youtube.js`: o único que conhece o YouTube. Importá-lo não toca na página nem na rede. Usa `https://www.youtube.com/iframe_api`, `loadVideoById` para trocar de música e `getVideoUrl` para saber de que vídeo é o estado. Posição que não é número vira 0: a SPEC-0020 a recusaria. Guarda o último `load` até o player abrir e, ao abrir, tira o mudo e põe o volume em 100. Abre o player com `controls: 0`, `disablekb: 1`, `fs: 0`, `rel: 0`, `playsinline: 1` e o `origin` da página.
  - Os estados e erros do player viram eventos por `statusOf` e `errorOf`. `onAutoplayBlocked` é o problema `soundBlocked`. Player que não abre em 15 s é `playerNotReady`; se abrir depois, o problema vira `null`. `retryPlayer` tenta abrir de novo ou, se já abriu, tocar.

**Player falso** em `tests/Juker.TestKit.E2E/FakePlayer`. O script falso é um texto dentro do C#, com só o que o `youtube.js` usa. O teste escolhe o comportamento de cada vídeo pelo código que põe no catálogo.

```csharp
public enum FakePlayerMode { Ready, SoundBlocked, NeverOpens }
public enum FakeVideo { Normal, Refused, Stalls, RepeatsEnd }
// membros públicos de FakePlayer
public static Task<FakePlayer> InstallAsync(IPage page, FakePlayerMode mode = FakePlayerMode.Ready);
public static string VideoId(FakeVideo video = FakeVideo.Normal, int seconds = 180);
public Task<IReadOnlyList<string>> GetLoadsAsync();
public Task EndVideoAsync();
```

- `InstallAsync`, antes de abrir `/tv`, troca o `iframe_api` naquela página e barra todo outro endereço de fora. `SoundBlocked`: só toca depois do primeiro clique ou tecla na tela conectada; dali em diante toca sempre, também depois de recarregar a página. `NeverOpens`: o player nunca abre.
- `VideoId` devolve 11 letras: modo, segundos, hífen e 4 letras sorteadas, porque o catálogo é um só para todos os testes. `nor012-k3f9` toca 12 s; `blq` dá erro 150; `trv` para na metade e, recarregado, vai até o fim; `rep` diz "acabou" por 1 s depois do `load`, já com o próprio endereço, e então toca. Outro código é normal, com 180 s.
- `GetLoadsAsync`: os vídeos que a página mandou carregar, em ordem, contando os de antes de uma recarga da página. `EndVideoAsync`: o vídeo que toca acaba agora.

**Design:** tokens e fontes da SPEC-0007, sem cor nova. Medidas relativas à tela, para 1920×1080 e 1280×720. Em 1920×1080: títulos com 40 px ou mais, em até 2 linhas com reticências; outros textos com 28 px ou mais; QR Code com 320 px ou mais ao lado do vídeo e 480 px ou mais na tela vazia. Sem letreiro correndo, relógio ou anúncio. Na tela vazia o player fica escondido, sem ser destruído.

**Arquivos/módulos afetados:** ver `touches`. O `core.js` não muda aqui; defeito achado nele volta como teste novo na SPEC-0045, por emenda. O `docs/testing.md` ganha o player falso e os modos dele.

**Liberdade de implementação:** nomes internos, componentes Razor, classes de CSS, funções privadas do JavaScript, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Abrir `/tv` | sem cookie; TV trocada por outra; TV válida; por número de IP, com e sem `Juker:PublicUrl` | "Conectar esta TV" nas duas primeiras; a tela conectada; só o texto do número de IP | IT-01, UT-01 |
| Conectar | usuário e senha da Ana; painel já aberto no mesmo navegador | 303 `/tv`, só o cookie da TV, nenhuma sessão da equipe de pé, TV anterior desligada | IT-02, E2E-01 |
| Conexão recusada | senha errada; 6ª tentativa; por número de IP | 422; 429; 422, cada um com o seu texto | IT-03 |
| Música normal e vídeo recusado | A de 12 s, B recusado e C na fila | toca A, passa por B e segue com C, sem ninguém mexer | E2E-01 |
| Vídeo que trava; fim repetido | para na metade; o player repete o fim do anterior | volta do mesmo ponto; a música nova não é pulada | E2E-02 |
| Juker fora do ar | chamadas presas, sem resposta nem erro | aviso, a música vai até o fim, toca uma da casa e, na volta, obedece | E2E-02 |
| Som bloqueado | o navegador não deixa tocar | botão com o foco; Enter liga o som | E2E-03 |
| Player que não abre | 15 s | "O YouTube não abriu. Tentando de novo…" | E2E-03 |
| O que a tela mostra | as linhas da tabela da tela conectada | o texto de cada linha, que nasce no HTML; aviso só quando vale | UT-01, E2E-01, E2E-02 |
| Segunda janela | outra aba de `/tv` no mesmo navegador; ela recarrega; ela fecha | a nova toca e a antiga avisa; continua assim; a antiga volta a tocar | E2E-03 |
| TV desligada por outra | outra TV conecta | a página volta para "Conectar esta TV" | E2E-03 |
| Leitura de longe | 1920×1080 e 1280×720 | vídeo com 70% ou mais, nada por cima, tamanhos do Design, tela que não apaga | E2E-01 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | chutar a senha pela página da TV | 422 e, da 6ª em diante, 429 mesmo com a senha certa; sem erros antes, a senha certa conecta | v5.0.0-6.3.1 | IT-03, IT-02 |
| AB-02 | acesso | usar no computador da TV a sessão da equipe que conectou, ou a do painel que já estava aberta ali | as duas acabaram e nenhum cookie da equipe fica; o cookie da TV abre a batida | v5.0.0-7.4.1 | IT-02 |
| AB-03 | acesso | outro site envia o formulário para trocar a TV do bar | 403 e a TV do bar continua tocando; pelo próprio site, conecta | v5.0.0-3.5.1 | IT-03, IT-02 |
| AB-04 | acesso | continuar tocando na TV antiga depois que outra conectou | 401 na batida e volta para a conexão; a nova toca | v5.0.0-7.4.1 | IT-02, E2E-03 |
| AB-05 | integracao | título de vídeo com `<b>` e `<script>` | aparece escrito, letra por letra; título comum aparece igual | v5.0.0-1.2.1 | E2E-01 |
| AB-06 | integracao | abrir a TV por número de IP, com que o YouTube recusa quase tudo | não conecta nem abre o player; por `localhost`, conecta | regra do produto | IT-01, IT-02, IT-03 |

### 6.3 Propriedades
Nenhuma — as regras que valem para qualquer noite são da decisão e estão na SPEC-0045 (INV-01 a INV-03).

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — nenhuma página ou script da TV existe ainda.

### 7.2 Testes Unitários
- **UT-01** — Dado as três páginas de `/tv` desenhadas pelo bUnit, quando o HTML é lido, então todo texto fixo da seção 6 está nele, letra por letra; na tela conectada os avisos nascem escondidos, e a página do número de IP não tem formulário nem script.

### 7.3 Testes de Integração
- **IT-01** — Dado uma TV conectada e depois trocada por outra, quando `GET /tv` é pedido sem cookie, com o da TV antiga e com o da nova, então vêm "Conectar esta TV", "Conectar esta TV" e a tela conectada. Com os hosts `192.168.0.10`, `127.0.0.1` e `[::1]`, vem só o texto do número de IP, mesmo com o cookie válido: com `Juker:PublicUrl` `https://juker.exemplo`, "Abra juker.exemplo/tv. Pelo número, o YouTube não toca."; sem a chave, o outro. Com `localhost`, vem o formulário.
- **IT-02** — Dado a Ana criada pelo comando `staff` e uma TV já conectada, quando `POST /tv/entrar`, em `localhost`, recebe o usuário e a senha dela, então responde 303 `/tv` e grava só o cookie da TV, que abre a batida do bar dela; a TV anterior recebe 401; e a sessão que `SignInAsync` abriu, guardada por um registrador em volta de `IStaffAccounts`, não vale mais. Com uma sessão do painel já aberta no mesmo navegador, ela deixa de valer e o cookie dela some.
- **IT-03** — Dado uma TV conectada, quando `POST /tv/entrar` recebe senha errada, então responde 422 com o texto, o usuário no campo, a senha vazia e nenhum cookie; a 6ª tentativa seguida, com a senha certa, responde 429 com o texto da TV, sem falar em dados móveis. Pelo host `192.168.0.10`, responde 422 com o texto do número de IP e `SignInAsync` não é chamado. De outro site, responde 403. No fim, a TV conectada ainda recebe 200 na batida.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado A de 12 s (comanda 12), B recusado (comanda 7) e C (comanda 30) com o título `<b>Evidências</b><script>`, quando a equipe conecta a TV pelo formulário, então a tela mostra A com "Pedido da comanda 12", passa sozinha para C, com o título escrito letra por letra, e o player recebeu A, B e C, nessa ordem. Em 1920×1080 e em 1280×720 o vídeo tem 70% ou mais da largura, nenhum ponto dele está coberto (`elementFromPoint`) e os textos têm o tamanho do Design. A página pediu `navigator.wakeLock` (o teste observa a chamada). A conexão e a tela passam no axe.
- **E2E-02** — Dado A no modo `trv`, de 40 s, B no modo `rep` e uma playlist da casa, quando A trava, então ela volta do mesmo ponto sem ninguém mexer. Quando as chamadas a `/api/v1/tv/sync` ficam presas, sem resposta nem erro, então aparece "Sem conexão com o Juker. Tentando de novo…" (é o limite de 5 s que a faz aparecer), A vai até o fim e depois toca uma da casa, com "Playlist da casa". Quando as chamadas voltam a passar, então B toca, sem ser pulado.
- **E2E-03** — Dado o player no modo `SoundBlocked`, quando a TV conecta, então o botão "Aperte Enter para ligar o som" tem o foco e Enter faz a música tocar. Quando outra aba, no modo `Ready`, abre `/tv`, então ela toca e a primeira mostra "O Juker está aberto em outra janela."; a segunda recarrega e continua sendo a que toca; quando ela fecha, a primeira volta a tocar. Quando outra TV conecta, então a página volta para "Conectar esta TV". Em outro navegador, no modo `NeverOpens`, aparece "O YouTube não abriu. Tentando de novo…".

### 7.6 Outros
- N/A — o YouTube de verdade, com conta e propaganda, é conferido por uma pessoa na SPEC-0043.

**Dublês e dados de teste:** módulos reais; bar, equipe e catálogo por `RunAdminAsync` (a senha gerada sai na saída do comando `staff`), pedidos por `AddRequestAsync` da SPEC-0020. Cada caso cria o próprio bar e importa músicas com títulos só dele, com 4 letras sorteadas no fim: a rota de teste acha a música pelo título, e o catálogo é um só. O UT-01 fica em `tests/Juker.Web.UnitTests/Tv`. Nos E2E o tempo é o real, porque adiantar o relógio do navegador faria toda chamada passar de 5 s; vídeo de teste tem 8 s ou mais, porque o servidor ignora fim antes de 5 s. Page object em `tests/Juker.E2ETests/Pages/Tv`.

**Ambiente de execução:** local com Docker (Testcontainers) e Chromium; no CI, os E2E rodam no job `e2e`.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** N/A — páginas novas.
- **Observabilidade:** N/A — o que a TV faz já vira log na SPEC-0020.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: página e conexão**
- [x] Red: UT-01 e IT-01 a IT-03 com a tag `SPEC-0021:<ID>`, falhando porque `/tv` responde 404
- [x] Green: as três páginas, `POST /tv/entrar` e `css/tv.css`
- [x] Refactor e validação (G2/G3)

**Fase 2: no navegador**
- [x] Red: player falso e E2E-01 a E2E-03 com a tag `SPEC-0021:<ID>`, falhando porque a tela conectada não toca nada
- [x] Green: `main.js`, `api.js`, `screen.js`, o resto do `youtube.js` e `docs/testing.md`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 35s 392ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 373ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 13 aviso(s)) — ebaed46 | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:18.46); suítes afetadas 6/14: web exit 0 (duration: 12s 269ms); it_produto exit 0 (duration: 4s 571ms); harness exit 0 (duration: 1m 37s 322ms); e2e exit 0 (duration: 4m 29s 206ms); arquitetura exit 0 (duration: 3s 289ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 13 aviso(s)); lint exit 0 () — db023ba | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 765ms) — db023ba | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em db023ba (ACH-01, 02 e 03 resolvidos; 4 minors novos) — db023ba | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:42.13); test exit 0 (duration: 5m 06s 123ms); test_integration exit 0 (duration: 5m 10s 500ms); test_e2e exit 0 (duration: 4m 27s 760ms); arch_test exit 0 (duration: 3s 293ms); security_scan exit 0 ([90m8:12AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — e27ae27 | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — f61b438 (árvore suja) | 2026-12-26 |

### Histórico de reprovações
- G4 FAIL 2026-12-26 — 2 major: o load que chega antes do youtube.js se perde (até 60 s de silêncio) e a página morre se um import falhar; 1 minor — ccc4c7a
- G2 FAIL 2026-12-26 — build exit 0 (Time Elapsed 00:00:04.53); suítes afetadas 6/14: web exit 0 (duration: 10s 480ms); it_produto exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (duration: 1m 35s 533ms); e2e exit 0 (duration: 4m 31s 980ms); arquitetura exit 0 (duration: 3s 182ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 13 aviso(s)); lint exit 0 () — 59f6c38
- G2 FAIL 2026-12-26 — build exit 0 (Time Elapsed 00:00:43.26); suítes afetadas 6/14: web exit 0 (duration: 13s 759ms); it_produto exit 0 (duration: 4s 506ms); harness exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 0 (duration: 4m 33s 199ms); arquitetura exit 0 (duration: 3s 438ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 13 aviso(s)); lint exit 0 () — db023ba
- G2 PASS 2026-12-26 — depois de 2 reprovação(ões)
- G4 PASS 2026-12-26 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T09:39:44Z | review | major | comando-perdido | main.js: load que chega antes de o youtube.js terminar de importar some; a música só vem pelo vigia de 60 s, sem som e sem aviso; seção 6 manda guardar o último load | teste:tests/Juker.E2ETests/Tv/LateFileTests.cs | vermelho em 6b38377 (a música ficava em loading), verde em 59f6c38; revisor: 0 de 120 aberturas perdem o load (manual) | 2027-06-24 |
| ACH-02 | 2026-12-26T09:39:44Z | review | major | pagina-morta | main.js importa api.js, core.js e screen.js de forma estática: se um não chega, não há batida, aviso nem nova tentativa até alguém recarregar | teste:tests/Juker.E2ETests/Tv/LateFileTests.cs | vermelho em 6b38377 (o arquivo não era pedido de novo), verde em 59f6c38; revisor repetiu s2 e s8 (manual) | 2027-06-24 |
| ACH-03 | 2026-12-26T09:39:45Z | review | minor | sessao-aberta | TvEndpoints.cs: a leitura da sessão antiga do painel usa RequestAborted e vem depois de conectar; pedido cancelado ali deixa a sessão valendo (AB-02) | teste:tests/Juker.IntegrationTests/Web/Tv/ConnectTvTests.cs | vermelho em 6b38377 e a412926 (a sessão do painel seguia valendo), verde em b37c9dd (manual) | 2027-06-24 |
| ACH-04 | 2026-12-26T10:55:41Z | review | minor | ordem-de-encerrar | TvEndpoints.cs:89-93: a sessão recém-aberta é encerrada antes da do painel; se o banco cair entre as duas, sobra a que está no cookie do navegador |  |  |  |
| ACH-05 | 2026-12-26T10:55:42Z | review | minor | comportamento-sem-teste | main.js:220: o prazo de 15 s dos três arquivos da página não tem teste permanente; vai no PR de fechamento |  |  |  |
| ACH-06 | 2026-12-26T10:55:43Z | review | minor | comportamento-sem-teste | LateFileTests.cs:95-160: nenhum teste confere o aviso Sem conexão com o Juker quando um arquivo da página não chega; vai no PR de fechamento |  |  |  |
| ACH-07 | 2026-12-26T10:55:43Z | review | minor | doc-contradiz-teste | docs/testing.md, Player falso: manda não adiantar o relógio da página, e ProblemTests adianta; dizer quando pode; vai no PR de fechamento |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
A TV do bar funciona: a equipe abre `/tv` no computador da TV, entra com o usuário e a senha do painel e a tela passa a tocar sozinha o que o servidor decide. Ela mostra a música atual, as três seguintes, o QR Code e o código, e tudo se lê de longe. Vídeo que trava volta sozinho, vídeo recusado é trocado, e sem o Juker a TV toca a reserva até ele voltar. Só uma janela toca por vez, e nenhuma sessão da equipe fica aberta naquele computador.

### Como foi feito
Testes em `1b52659`, `bcbf153` (esqueleto), `3036b6a`, `bd08197`, `c5e52c0`, `6b38377`, `4057b05`, `30c5dd3` e `a412926`; código em `679e728`, `102506d`, `b37c9dd`, `59f6c38` e `db023ba`; documentação em `9295a1e`.

- `TvEndpoints` cuida da conexão; `main.js` executa o que o `core.js` da SPEC-0045 decide, `youtube.js` é o único que conhece o player e `screen.js` desenha a tela.
- O player falso dos testes imita vídeo recusado, travado, som bloqueado e player que não abre, e tem prova própria.
- A primeira revisão achou a música perdida quando o player chega tarde, a página que não voltava se um arquivo faltasse e a sessão do painel que podia ficar aberta; os três foram corrigidos com testes que falhavam antes. O G2 reprovou duas vezes: uma porque a rota de conexão não marcava os serviços (corrigido) e outra por uma falha intermitente do teste que lista os testes do projeto, sem causa provada; 16 repetições da listagem vieram certas. A segunda revisão aprovou.
- Decisões tomadas aqui: com a senha certa, o painel aberto naquele computador é encerrado mesmo se a conexão falhar; corpo vazio em `POST /tv/entrar` responde 400; `askStaff` com a fila vazia não mostra QR Code nem código.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Todo texto fixo da seção 6 está nele, letra por letra; na tela conectada os avisos nascem escondidos, e a página do número de IP não tem formulário nem script | PASS | `TvPagesTests.cs`; CI 51939511660 do PR 39 |
| IT-01 | Vêm "Conectar esta TV", "Conectar esta TV" e a tela conectada. Com os hosts `192.168.0.10`, `127.0.0.1` e `[::1]`, vem só o texto do número de IP, mesmo com o cookie… | PASS | `OpenTvTests.cs`, `TvLayoutTests.cs`; CI 51939511660 do PR 39 |
| IT-02 | Responde 303 `/tv` e grava só o cookie da TV, que abre a batida do bar dela; a TV anterior recebe 401; e a sessão que `SignInAsync` abriu, guardada por um registrador… | PASS | `ConnectTvTests.cs`; CI 51939511660 do PR 39 |
| IT-03 | Responde 422 com o texto, o usuário no campo, a senha vazia e nenhum cookie; a 6ª tentativa seguida, com a senha certa, responde 429 com o texto da TV, sem falar em… | PASS | `RefusedConnectionTests.cs`; CI 51939511660 do PR 39 |
| E2E-01 | A tela mostra A com "Pedido da comanda 12", passa sozinha para C, com o título escrito letra por letra, e o player recebeu A, B e C, nessa ordem. Em 1920×1080 e em… | PASS | `FakePlayerTests.cs`, `LateFileTests.cs`, `NormalNightTests.cs`, `ScreenTextTests.cs`; CI 51939511660 do PR 39 |
| E2E-02 | Ela volta do mesmo ponto sem ninguém mexer. Quando as chamadas a `/api/v1/tv/sync` ficam presas, sem resposta nem erro, então aparece "Sem conexão com o Juker.… | PASS | `FakePlayerTests.cs`, `LateFileTests.cs`, `OutageTests.cs`; CI 51939511660 do PR 39 |
| E2E-03 | O botão "Aperte Enter para ligar o som" tem o foco e Enter faz a música tocar. Quando outra aba, no modo `Ready`, abre `/tv`, então ela toca e a primeira mostra "O… | PASS | `FakePlayerTests.cs`, `LateFileTests.cs`, `ProblemTests.cs`, `WindowTests.cs`, `PlayerRecoveryTests.cs`; CI 51939511660 do PR 39 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — cada chamada da TV tem limite de 5 s (E2E-02); o computador da TV fica só com o cookie da TV (IT-02); sem violação de acessibilidade no axe na conexão e na tela, e o botão do som funciona pelo teclado (E2E-01, E2E-03)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. O YouTube de verdade, a noite inteira ligada e o som depois de recarregar são conferidos na TV do bar, na SPEC-0043. Se o próprio `main.js` não chegar, é preciso recarregar a página. Ficam para o PR de fechamento: teste do prazo de 15 s dos arquivos da página, teste do aviso nesse caso e o texto do relógio em `docs/testing.md`.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 39, com merge commit.

### Pendências
Nenhuma spec nova. O YouTube de verdade, a noite inteira ligada e o som depois de recarregar são conferidos na TV do bar, na SPEC-0043. Se o próprio `main.js` não chegar, é preciso recarregar a página. Ficam para o PR de fechamento: teste do prazo de 15 s dos arquivos da página, teste do aviso nesse caso e o texto do relógio em `docs/testing.md`.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Saem o pareamento por código, o link curto, os avisos em rodízio e a contagem de mesas. Entram GET /tv, POST /tv/entrar, aviso de som, trava de uma janela e player falso para os testes. O que a TV decide em cada falha fica no core.js, da SPEC-0045. | A TV passa a ser página do servidor com JavaScript pequeno (ADR-0020) e a conectar com o usuário do painel, sem código de pareamento. | SPEC-0045, SPEC-0036 | thomas, 2026-12-24 |
