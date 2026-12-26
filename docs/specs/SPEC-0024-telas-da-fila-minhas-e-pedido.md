---
id: SPEC-0024
title: Telas do cliente
tier: full
type: feature
user_facing: true
security: [acesso, dados-usuario]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020]
consumes_contract: []
contract_version: 2
touches: ["src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/wwwroot/js/guest/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "tests/Juker.Web.UnitTests/Guest/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "src/Web/Juker.Web/wwwroot/js/first-second.js", "src/Web/Juker.Web/wwwroot/js/admin/first-second.js", "src/Web/Juker.Web/Admin/AdminLayout.razor", "src/Web/Juker.Web/Shared/Redirects.cs", "src/Web/Juker.Web/Admin/Redirects.cs", "src/Web/Juker.Web/Admin/SignInEndpoints.cs", "src/Web/Juker.Web/Admin/NowEndpoints.cs"]
adrs: [ADR-0020, ADR-0021, ADR-0022, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:7ae842df7cd65f3500bd3f459d35e76b8ce2ffed4fd07aea0d11d097c1221eea;emendas=1
---

# SPEC-0024 — Telas do cliente

## 1. Visão Geral
No celular, o cliente lê o QR Code da TV, digita o número da comanda e já pode pedir música, sem cadastro e sem aplicativo. Ele vê a posição de cada pedido, quando a próxima dele deve tocar e o que houve com as que já saíram da fila. Se o bar pausar a música, parar os pedidos ou bloquear a comanda, a tela diz.

## 2. Motivação & Escopo
**Motivação:** o cliente abre a página no 4G, de pé, no meio da conversa. Se demorar ou se a música dele sumir sem explicação, ele não pede outra.

**Objetivos (dentro do escopo):**
- Entrar com a comanda e o código da TV, ou só com a comanda quando veio pelo QR Code.
- Buscar no catálogo do bar, pedir, acompanhar a posição e tirar o próprio pedido.
- Mostrar por que a fila parou e o que houve com cada pedido da noite.
- Comanda bloqueada só assiste: não pede, não sai e não troca de número no mesmo aparelho.
- Aviso de privacidade e a configuração `Juker:Contact`.

**Não-objetivos (fora do escopo):**
- Votos (SPEC-0019), busca no YouTube (SPEC-0014), modo karaokê (SPEC-0017) e "Minhas músicas" (SPEC-0041).
- Regras de limite, ordem, código e bloqueio: são dos módulos; a tela só mostra a resposta deles.
- Tela da TV (SPEC-0021), painel (SPEC-0023) e o registro de acesso que o aviso de privacidade cita: ele é do servidor (SPEC-0006).

## 3. Dependências
- **Implementações necessárias:** SPEC-0048 (trecho ao vivo, toque único e confirmação; por ela, os layouts, componentes e páginas de erro da SPEC-0007 e os acessos da SPEC-0009), SPEC-0011 (bar e regras), SPEC-0013 (entrada), SPEC-0015 (catálogo), SPEC-0018 (fila e bloqueio) e SPEC-0020 (situação da TV).
- **Contratos consumidos:** N/A — tudo o que a tela chama já está implementado pelas specs acima.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. A tela é uma rota de minimal API que devolve `RazorComponentResult` (ADR-0020), a fila se atualiza por consulta (ADR-0021) e a entrada é um código de sessão em cookie (ADR-0022).

**Decisão:** o endpoint chama os módulos, um depois do outro, monta um modelo pronto e escolhe a página e o status. Componente só recebe parâmetro. Formatação (previsão, horário, posição) fica em funções C# puras. O único JavaScript novo lê o passe do QR; o trecho ao vivo, o toque único e o diálogo de remover são os scripts da SPEC-0048.

**Justificativa:** regra num lugar só (o módulo) e tela que funciona por formulário comum, mesmo sem JavaScript.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** conferir o bloqueio dentro da entrada (o módulo Sessions passaria a depender da fila; a página já conhece os dois); esconder "Pedir" com os pedidos pausados (a busca não se atualiza sozinha e o botão não voltaria quando o bar liberasse); renovar o cookie do aparelho a cada visita (o aviso promete até 30 dias).

**ADRs:** ADR-0020 (telas), ADR-0021 (atualização por consulta), ADR-0022 (sessões e cookies) e ADR-0024 (crédito e aceite do YouTube).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** página de entrada com até 130 KB no total e JavaScript do cliente com até 35 KB, comprimidos; a medição é da SPEC-0036. O trecho da fila mostra no máximo 30 próximas e 5 que já passaram, seja qual for o tamanho da fila — UT-02.
- **Segurança:** o bar, a comanda e o aparelho vêm sempre da sessão, nunca do formulário — IT-05, IT-08 e IT-10.
- **Privacidade e dados pessoais:** guarda o número da comanda, um código aleatório do aparelho e as músicas pedidas, por até 30 dias; o aviso está em `/privacidade` — IT-01 e IT-03.
- **Disponibilidade e resiliência:** toque repetido em "Pedir" não cria dois pedidos — IT-05. Sem resposta do servidor, a fila mantém a última versão na tela e avisa (SPEC-0048).
- **Acessibilidade (UI):** WCAG 2.2 AA; cada campo com rótulo, erro ligado ao campo e foco visível — UT-05, E2E-01.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** nove rotas de página, um cookie de aparelho e a configuração `Juker:Contact`.
Toda ação é um formulário: deu certo, 303; regra recusou, 422 com a mesma tela e o texto do módulo (`Error.Message`), ou 429 quando é limite de tentativas.
Só a fila se atualiza sozinha, a cada 4 s; as outras telas mostram a situação do momento em que abriram.
Sem entrada válida neste bar e nesta noite, toda rota `Guest` responde 303 `/b/{slug}` (SPEC-0009).
Os textos entre aspas são finais e aparecem na tela letra por letra.

| Método | Rota | Acesso | Deu certo | Recusou |
|---|---|---|---|---|
| GET | `/b/{slug}` | anônimo | 200, tela Entrar; quem já entrou nesta noite neste bar: 303 `/b/{slug}/fila` | 404 "Bar não encontrado. Confira o link ou o QR Code." |
| POST | `/b/{slug}` (`comanda`, `codigo`) | anônimo | 303 `/b/{slug}/buscar` | 422 ou 429, Entrar com o erro; 404 como acima |
| GET | `/b/{slug}/buscar` (`q`) | `Guest` | 200, tela Buscar | — |
| POST | `/b/{slug}/pedidos` (`mediaId`, `q`) | `Guest` | 303 `/b/{slug}/fila?novo={id}` | 422, a mesma busca com o erro no alto |
| GET | `/b/{slug}/fila` (`novo`) | `Guest` | 200, tela Fila | — |
| GET | `/b/{slug}/fila/trecho` (`novo`) | `Guest` | 200, só o trecho ao vivo, sem layout | — |
| POST | `/b/{slug}/pedidos/{id}/remover` | `Guest` | 303 `/b/{slug}/fila` | 422, a Fila com o erro no alto |
| POST | `/b/{slug}/sair` | `Guest` | encerra a sessão, apaga o cookie, 303 `/b/{slug}` | 422, a Fila, se a comanda está bloqueada |
| GET | `/privacidade` | anônimo | 200, aviso | — |

**Tela Entrar.** Coluna única: "Juker", nome do bar, título "Você escolhe o som da noite", campos "Número da comanda" (até 5 números) e "Código da TV" (4 números), botão "Entrar" na largura toda e rodapé.
- Teclado numérico e letra de 16 px ou mais nos campos (abaixo disso o iPhone aproxima a tela sozinho).
- Rodapé: "Sem cadastro e sem app. Guardamos o número da comanda, um código deste aparelho e as músicas pedidas, por até 30 dias, e o registro de acesso, por 6 meses. Ao entrar, você concorda com o aviso de privacidade e com os Termos do YouTube." "aviso de privacidade" leva a `/privacidade`; "Termos do YouTube", a `https://www.youtube.com/t/terms`.
- QR Code: o endereço chega como `/b/{slug}#k={passe}`, com 22 caracteres entre letras, números, `-` e `_`. O script põe o passe no campo `codigo`, troca o campo visível por "Código lido do QR Code" com o botão "Digitar o código" e tira o `#k=` do endereço. O botão devolve o campo vazio. Passe em outro formato é ignorado.
- O POST faz, nesta ordem: acha o bar; se este aparelho já tem sessão neste bar e a comanda dela está bloqueada, responde 422 com o texto de bloqueio e não chama `EnterAsync`; comanda que não é número inteiro responde como comanda inválida, também sem chamar; chama `EnterAsync` com `NetworkKey.Of` do endereço da conexão (SPEC-0009); tira da fila o que este aparelho pediu com outro número; grava o cookie de sessão com a validade que o módulo devolveu.
- Troca de número: para cada item de `GetAsync().Next` com este aparelho e outra comanda, o POST chama `RemoveOwnAsync` com um `GuestIdentity` daquele número. `NOT_WAITING` e `REQUEST_NOT_FOUND` são ignorados. A que toca continua, e os pedidos dos outros aparelhos também.
- As duas rotas anônimas leem a sessão atual com `AuthenticateAsync(AccessPolicies.Guest)`; sessão de outro bar vale como nenhuma. No GET, `Failure` quer dizer que o navegador guardava uma entrada que não vale mais, como depois de "Recomeçar a fila" no painel: a tela abre com o `Notice` "Sua entrada acabou e os pedidos saíram da fila. Digite a comanda e o código da TV para entrar de novo." Sem cookie, como depois de "Sair", o aviso não aparece.

| Recusa ao entrar | Status | Onde aparece | Texto |
|---|---|---|---|
| `COMANDA_OUT_OF_RANGE`, comanda vazia ou com letra | 422 | campo da comanda | "Comanda inválida. Confira o número na sua comanda." |
| `DEVICE_COMANDA_LIMIT` | 422 | campo da comanda | "Este aparelho já trocou de comanda hoje. Entre com a comanda {n} ou peça pelo celular de outra pessoa." |
| `PIN_INVALID` | 422 | campo do código | "Código inválido ou vencido. Confira o código na TV ou peça à equipe do bar." |
| `TOO_MANY_ATTEMPTS` | 429 | campo do código | "Muitas tentativas. Tente de novo em alguns minutos ou leia o QR Code da TV." |
| comanda da sessão atual bloqueada | 422 | aviso no alto | o texto de bloqueio da tabela de faixas |

Depois do erro, a comanda digitada continua no campo e o código volta vazio. Se o erro é da comanda e o código era um passe de QR, o passe continua valendo e a tela volta como "Código lido do QR Code".

**Cookie `__Host-juker-aparelho`:** um `Guid` aleatório, criado no primeiro POST de entrada do aparelho, mesmo que a entrada seja recusada. Vale 30 dias a partir da criação e não é renovado; valor malformado é trocado por um novo. HttpOnly, Secure, SameSite=Lax, Path=/; em HTTP (só `localhost`) perde o `__Host-` e o Secure, como os da SPEC-0009. Ele vai em `EntryAttempt.DeviceId` e não abre sessão.

**Dentro (Buscar e Fila).** No alto, nome do bar, "Comanda 12" e "Sair"; embaixo, fixa, a navegação com "Buscar" e "Fila". As faixas abaixo ficam no topo do conteúdo, nesta ordem, e podem aparecer juntas. Na Fila elas fazem parte do trecho ao vivo; o "Sair" do alto só muda quando outra página abre, e a recusa do servidor vale sempre.

| Faixa | Quando | Texto |
|---|---|---|
| Bloqueio | `IsBlockedAsync`, também para outro aparelho que entre com essa comanda | "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar." Some todo "Pedir" e o "Sair" |
| Pedidos pausados | `AcceptingRequests` falso | "O bar pausou os pedidos por enquanto." "Pedir" continua: o servidor recusa ou aceita na hora |
| Música pausada | `Paused` | "A música está pausada pelo bar." |
| TV fora | `Online` falso | "A TV está sem conexão. A fila continua guardada." |

**Tela Buscar.** Campo "Buscar música ou artista" (até 80 letras) e botão "Buscar". `SearchAsync` recebe `karaokeOnly` falso: quem filtra é a SPEC-0017.
- `q` com menos de 2 letras vale como sem texto: "Sugestões da casa", as 20 primeiras da playlist da casa com até `MaxVideoDuration`, porque a lista traz também as mais longas e o pedido delas seria recusado. Sem nenhuma, a seção não aparece.
- Item em linha: miniatura (sem ela, um ícone do mesmo tamanho), título, artista, duração (`4:38`), selo "Clipe", "Karaokê", "Letra" ou "Ao vivo" (`Other` não tem selo) e o botão "Pedir". Se a música espera na fila, "Na fila" no lugar do botão; se toca, "Tocando agora".
- Nada achado: "Não achamos “{q}” no catálogo do bar. Tente só o nome da música ou do artista."
- `mediaId` ausente ou malformado responde como `MEDIA_NOT_FOUND`: "Não achamos essa música."

**Tela Fila,** de cima para baixo:
1. Com `novo` de um pedido desta comanda que ainda espera: "Pedido feito! É a {n}ª da fila." Fica no trecho ao vivo, acompanha a posição e some quando a música começa. Outro valor em `novo` é ignorado.
2. "Tocando agora": título, artista e "Comanda 3" ou "Playlist da casa". Nada tocando: a seção não aparece.
3. "Suas músicas", com "{n} de {limite} esperando" (`MaxPendingPerComanda`, 3 no padrão). Com 0 esperando, só isso: o título e "0 de 3 esperando". Cada uma com a posição ("2ª"), título e artista. A primeira mostra a previsão; as outras, "Toca depois que as outras comandas tiverem a vez." Abaixo da lista: "A posição pode mudar: quem ainda não ouviu nenhuma música passa na frente." Comanda bloqueada: a seção não aparece.
4. "Remover" só no pedido feito por este aparelho. Abre o diálogo "Tirar “{título}” da fila?" com "Remover" e "Cancelar"; sem JavaScript, o botão envia direto.
5. "Já passaram": os 5 últimos pedidos da comanda que acabaram nesta noite, o mais novo primeiro. `Played` "Tocou às 22h14." · `Skipped` "O bar pulou." · `Removed` "O bar tirou." · `Failed` "O vídeo não tocou. Pode pedir outra." Horário no fuso do bar. Sem nenhum, a seção não aparece.
6. "Próximas": até 30, com posição, título, artista e comanda, e a frase "Uma música de cada comanda por rodada. Ninguém paga para passar na frente." Fila vazia: o título, a frase e "A fila está vazia. Peça a primeira!"; se os pedidos também estão pausados ou a comanda está bloqueada, a seção não aparece.

**Previsão** = duração que falta da música que toca (`Now.Media.Duration` menos `Position` da TV, nunca abaixo de zero; nada tocando, zero) + `WaitAhead`. Até 90 min: "Deve tocar em cerca de {t}." Acima: "A fila está longa: mais de 1 h 30 de espera." Com a música pausada ou a TV sem conexão, nenhum dos dois textos. {t} arredonda para cima: até 1 min, "1 min"; até 59 min, em minutos ("8 min"); daí em diante de 10 em 10 ("1 h", "1 h 10", "1 h 20", "1 h 30").

**Aviso `/privacidade`,** com o título "Aviso de privacidade":

| Seção | Texto |
|---|---|
| "O que guardamos" | "O número da sua comanda, um código aleatório deste aparelho e as músicas pedidas. Não pedimos nome, telefone nem e-mail. Por causa do Marco Civil da Internet (art. 15), guardamos também a data, a hora, o endereço de internet e a porta de cada acesso, separados do resto." |
| "Por quanto tempo" | "Por até 30 dias, e até mais 30 dias nas cópias de segurança. Os registros de acesso ficam 6 meses. Depois tudo é apagado sozinho." |
| "Quem vê" | "Na TV, no painel da equipe e no celular de quem entrou neste bar, cada música aparece com o número da comanda. A equipe vê também a hora do pedido e quantos aparelhos pediram pela comanda. O código do aparelho não aparece para ninguém. Os registros de acesso só são entregues com ordem da Justiça." |
| "Como pedir para apagar" | "Diga o nome do bar, a data e o número da comanda. Respondemos em até 15 dias. Contato: {Juker:Contact}." |
| "YouTube" | "Os vídeos e as imagens são do YouTube, que recebe o endereço de internet do seu celular quando as imagens abrem. Valem os Termos do YouTube e a Política de Privacidade do Google." |

"Política de Privacidade do Google" leva a `https://policies.google.com/privacy`. Outras specs só acrescentam frases no fim de uma seção.

**`Juker:Contact`:** texto livre (e-mail ou telefone de quem instalou). Em `Production`, ausente ou em branco, o host não sobe: "Falta a configuração Juker:Contact." Nos outros ambientes aparece "não configurado" no lugar.

**Design:** tema escuro, tokens e componentes da SPEC-0007 (`Field`, `Button`, `Notice`, `Badge`, `SongRow`, `Dialog`) e `LiveRegion`, da SPEC-0048. Um cartão de destaque para "Tocando agora"; os pedidos da comanda com borda na cor primária também em "Próximas". "Entrar", "Pedir" e "Remover" usam `data-once`, contra toque duplo; o diálogo de "Remover" é o `data-confirm`. Crédito "Vídeos do YouTube" no fim de Buscar e de Fila. O conteúdo tem folga embaixo para a navegação fixa não cobrir o último item. De 320 a 430 px sem rolagem lateral.

**Arquivos/módulos afetados:** ver `touches`. A checagem de `Juker:Contact` roda ao mapear as rotas de `Guest/`. Os testes antigos que sobem o host em `Production` já informam a chave desde a SPEC-0033.

**Liberdade de implementação:** nomes internos, componentes e arquivos JavaScript da pasta `guest`, classes de CSS, modelos passados às páginas e arranjo de pastas dentro de `touches`.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Entrar digitando | bar `rock`, comanda 12, código da TV | 303 `/b/rock/buscar`, sessão e cookie do aparelho gravados | IT-01, E2E-01 |
| Entrar pelo QR Code | comanda 12 e o passe em vigor | 303 `/b/rock/buscar` | IT-01 |
| Ler o passe do endereço | `#k=` com 22 caracteres; com 21; com `!`; sem `#k=` | passe no formulário e endereço limpo; nos outros três, campo normal | UT-06, E2E-02 |
| Já entrou | GET `/b/rock` com sessão desta noite | 303 `/b/rock/fila` | IT-01 |
| Entrada que acabou | GET `/b/rock` com um cookie de antes de "Recomeçar a fila"; sem cookie | a tela com "Sua entrada acabou e os pedidos saíram da fila. Digite a comanda e o código da TV para entrar de novo."; a tela sem aviso | IT-10 |
| Bar não existe | GET e POST `/b/nao-existe` | 404 com o texto | IT-02 |
| Comanda inválida | 301 (faixa 1–300), vazia, `12a` | 422, texto no campo da comanda, sem gastar tentativa | UT-05, IT-02 |
| Comanda inválida com passe do QR | comanda 301 e passe em vigor | 422 e a tela mantém "Código lido do QR Code" | UT-05, IT-02 |
| Código errado | `xxxx` | 422, texto no campo do código, comanda mantida | UT-05, IT-02 |
| Muitas tentativas | 6º código errado do mesmo aparelho em 10 min | 429 com o texto | IT-02 |
| Trocar de número | o aparelho A sai da 12 e entra como 13 | o que A pediu como 12 e ainda espera sai da fila; a que toca e os pedidos do aparelho B continuam | IT-08 |
| Terceiro número no aparelho | 12, depois 13, depois 14 | 422 com "Entre com a comanda 13" | IT-02 |
| Aviso de privacidade | `Juker:Contact` = `juker@exemplo.com` | 200, as cinco seções, o contato e os dois links | IT-03, E2E-01 |
| Sem contato em produção | `Production` sem `Juker:Contact` | o host não sobe e diz a chave que falta | IT-03 |
| Sugestões da casa | sem `q` ou com 1 letra; playlist de 25, a primeira de 11 min | as 20 primeiras sem ela | IT-04 |
| Busca com resultado | `q=evidencias` | "Evidências" com miniatura, duração, selo e "Pedir"; no fim, "Vídeos do YouTube" | UT-04, IT-04, E2E-01 |
| Música que já está na fila ou tocando | item que espera; item que toca | "Na fila"; "Tocando agora"; sem botão | UT-04, IT-04 |
| Nada achado | `q=zzzz` | texto com “zzzz” | IT-04 |
| Pedido aceito | "Pedir" em "Evidências" | 303 `/b/rock/fila?novo={id}` e "Pedido feito! É a 1ª da fila." | IT-05, E2E-01 |
| Toque repetido | o mesmo POST duas vezes | dois 303 com o mesmo `{id}`, um pedido na fila | IT-05 |
| Pedido recusado | cada código de erro de `AddAsync` e `mediaId` malformado | 422, a mesma busca e o texto do módulo; fila igual | IT-06 |
| Previsão | tabela do UT-01 | texto de {t} ou "A fila está longa: mais de 1 h 30 de espera." | UT-01, IT-07 |
| Faixas e seções da fila | tabela do UT-02 | só os textos daquela situação, na ordem da tela | UT-02 |
| O que já passou | os quatro motivos; fim às 01:14 UTC | os quatro textos; "Tocou às 22h14." | UT-03 |
| Dois aparelhos na comanda | A e B na 12, um pedido de cada | os dois em "Suas músicas"; "Remover" só no próprio | IT-07 |
| Trecho ao vivo | GET `/b/rock/fila/trecho` | o conteúdo da fila sem cabeçalho nem navegação; muda no celular em até 4 s | IT-07, E2E-01 |
| Remover o próprio pedido | pedido que espera, feito por este aparelho | 303; o pedido some e não entra em "Já passaram" | IT-08, E2E-02 |
| Remover recusado | pedido que já toca; id que não existe | 422 com "Essa música não está mais esperando."; com "Esse pedido não existe." | IT-08 |
| Comanda bloqueada | comanda 12 bloqueada, com sessão aberta ou num aparelho que entra depois | entra e só assiste: texto de bloqueio, sem "Pedir", "Sair" e convite | UT-02, UT-04, IT-09 |
| Sair | comanda liberada | 303 `/b/rock`; a sessão antiga não vale mais | IT-10, E2E-02 |
| Virada da noite | sessão das 05:59, relógio em 06:00 | 303 `/b/rock` | IT-10 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | abrir as rotas `Guest` sem ter entrado | 303 `/b/rock`, sem dado da fila; com entrada válida, 200 | `v5.0.0-8.2.1` | IT-10 |
| AB-02 | acesso | usar a sessão do bar `rock` em `/b/samba/fila` | 303 `/b/samba`; em `/b/rock/fila`, 200 | `v5.0.0-8.2.2` | IT-10 |
| AB-03 | acesso | aparelho B da comanda 12 e a comanda 7 enviam `remover` com o id do pedido do aparelho A | 422 "Esse pedido não existe." e o pedido fica; o aparelho A remove | `v5.0.0-8.2.2` | IT-08 |
| AB-04 | acesso | comanda 12 bloqueada tenta sair e depois entrar como 13 no mesmo aparelho | 422 nos dois e a sessão segue na 12; desbloqueada, sai | regra do produto | IT-09 |
| AB-05 | acesso | testar códigos da TV em sequência | do 6º em diante 429; o passe do QR ainda entra | `v5.0.0-6.3.1` | IT-02 |
| AB-06 | dados-usuario | mandar `comanda=7` e `deviceId` a mais no POST de pedido | campos ignorados: o pedido entra na comanda 12, do aparelho da sessão | `v5.0.0-15.3.3` | IT-05 |
| AB-07 | dados-usuario | usar o cookie guardado depois de "Sair" | 303 `/b/rock`; antes de sair, 200 | `v5.0.0-7.4.1` | IT-10 |
| AB-08 | dados-usuario | ler o código do aparelho por script ou em HTTP | cookie HttpOnly, Secure, SameSite=Lax e `__Host-` | `v5.0.0-3.3.1` | IT-01 |
| AB-09 | dados-usuario | título de música e `q` com `<script>` | aparecem como texto | `v5.0.0-1.2.1` | IT-04, IT-07 |
| AB-10 | acesso | pedir como 12, sair, entrar como 13 no mesmo aparelho e pedir mais 3 | os pedidos deste aparelho como 12 saem da fila e a 12 volta a poder pedir; o do outro aparelho da 12 continua | regra do produto | IT-08 |

### 6.3 Propriedades
Nenhuma — a previsão tem poucas faixas e a tabela do UT-01 cobre todas as bordas; ordem justa e limites são provados com entradas geradas na SPEC-0018.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — telas novas; nenhuma página do cliente existe ainda.

### 7.2 Testes Unitários
- **UT-01** — Dado o tempo até a música, quando a previsão é escrita, então: 0 s e 1 min dão "1 min"; 1 min 1 s, "2 min"; 7 min 30 s, "8 min"; 59 min, "59 min"; 59 min 1 s, "1 h"; 1 h 0 min 1 s, "1 h 10"; 1 h 20 min, "1 h 20"; 90 min, "1 h 30"; e 90 min 1 s troca a frase por "A fila está longa: mais de 1 h 30 de espera."
- **UT-02** — Dado o modelo da fila em cada situação da tabela (normal; música pausada; TV fora; pedidos pausados com fila vazia; fila vazia; comanda bloqueada, com fila e com fila vazia; nenhum pedido da comanda; nada tocando; 36 esperando), quando o componente é desenhado, então aparecem só as faixas, seções e textos que a seção 6 dá para aquela situação, com no máximo 30 em "Próximas" e nenhuma previsão com pausa ou TV fora.
- **UT-03** — Dado quatro pedidos encerrados, um por motivo, o tocado com fim em 01:14 UTC, quando "Já passaram" é desenhado para um bar em `America/Sao_Paulo`, então mostra "Tocou às 22h14.", "O bar pulou.", "O bar tirou." e "O vídeo não tocou. Pode pedir outra."
- **UT-04** — Dado um item de cada `MediaKind`, quando desenhado como livre, na fila, tocando e com a comanda bloqueada, então o selo é o do tipo (nenhum em `Other`) e a ação é "Pedir", "Na fila", "Tocando agora" e nenhuma.
- **UT-05** — Dado cada recusa da entrada, quando a tela é desenhada, então o texto está ligado por `aria-describedby` ao campo da tabela (o de bloqueio, em `role="alert"`), a comanda digitada continua, o código volta vazio e o passe só é mantido em erro de comanda.
- **UT-06** — Dado o módulo JavaScript que lê o passe, executado pelo Jint, quando recebe `#k=` com 22 caracteres válidos, com 21, com um `!` no meio, `#x=…` e texto vazio, então devolve o passe no primeiro caso e nulo nos outros.

### 7.3 Testes de Integração
- **IT-01** — Dado o bar `rock` com comandas 1–300 e um cliente HTTP em `https://localhost`, quando um aparelho envia comanda 12 com o código de `GetPinAsync` e outro envia comanda 7 com o passe, então os dois recebem 303 `/b/rock/buscar`, a sessão e `__Host-juker-aparelho` com HttpOnly, Secure, SameSite=Lax, Path=/ e 30 dias; GET `/b/rock` responde 303 `/b/rock/fila`; e uma segunda entrada do mesmo aparelho não regrava o cookie dele.
- **IT-02** — Dado o bar `rock` e um aparelho novo por caso, quando cada recusa é provocada (bar inexistente; comanda 301, vazia e `12a`; comanda 301 com o passe; código `xxxx`; 6 códigos errados seguidos; comandas 12, 13 e 14 no mesmo aparelho), então o status e o texto são os da seção 6, comanda inválida não conta como tentativa e, depois do 429, o passe ainda entra.
- **IT-03** — Dado `Juker:Contact` com `juker@exemplo.com`, quando `/privacidade` abre, então responde 200 com as cinco seções, cada uma começando pelo texto da seção 6, o contato e os dois links; e o host em `Production` com `Juker:PublicUrl` e sem `Juker:Contact` falha ao subir com "Falta a configuração Juker:Contact."
- **IT-04** — Dado um catálogo com "Evidências" (clipe) e "Evidências" (karaokê), uma playlist da casa de 25 músicas, a primeira de 11 min, uma música esperando e outra tocando, quando `/buscar` abre sem `q`, com `q=e`, com `q=evidencias`, com `q=zzzz` e com `q=<script>alert(1)</script>`, então mostra 20 sugestões sem a de 11 min, as mesmas 20, os dois resultados com o selo certo e o crédito "Vídeos do YouTube", o texto de nada achado e o texto com o `<script>` escapado; a que espera traz "Na fila" e a que toca, "Tocando agora".
- **IT-05** — Dado a comanda 12 dentro do bar, quando envia duas vezes o mesmo pedido, a segunda com `comanda=7` e `deviceId` a mais, então recebe dois 303 para `/b/rock/fila?novo={id}` com o mesmo id, a página mostra "Pedido feito! É a 1ª da fila." e a fila tem um pedido, da comanda 12 e do aparelho da sessão.
- **IT-06** — Dado a busca `evidencias` na tela, quando o pedido é recusado por cada motivo (pedidos pausados, comanda bloqueada, música inexistente, `mediaId=abc`, vetada, de 11 min, esperando por outra comanda, tocando agora, tocada há pouco, 4ª da comanda), então a resposta é 422 com a mesma busca, o campo com "evidencias", o texto do módulo em `role="alert"` e a fila igual.
- **IT-07** — Dado a comanda 7 tocando uma música de 4 min com a TV em 1 min, a comanda 30 esperando com uma de 5 min e, depois, um pedido de cada aparelho da comanda 12, um deles com `<b>Oi</b>` no título, quando o aparelho A abre a fila e o trecho, então vê "2 de 3 esperando", "Deve tocar em cerca de 8 min." na primeira, "Toca depois que as outras comandas tiverem a vez." na segunda, "Remover" só no próprio pedido, o título como texto, e o trecho não tem cabeçalho nem navegação.
- **IT-08** — Dado um pedido do aparelho A da comanda 12, quando o aparelho B da 12, a comanda 7 e um id inexistente tentam remover, então recebem 422 "Esse pedido não existe." e o pedido fica; A remove com 303 e ele não aparece em "Já passaram"; e remover o que já toca dá 422 "Essa música não está mais esperando." Dado, na 12, uma música do A tocando e, esperando, duas do A e uma do B, quando o A sai e entra como 13, então as duas do A saem da fila, a que toca e a do B continuam, o B consegue pedir mais duas pela 12, e o A, três pela 13.
- **IT-09** — Dado a comanda 12 com sessão aberta e bloqueada por `BlockAsync`, quando abre Buscar e Fila, tenta sair e tenta entrar como 13, então as telas trazem o texto de bloqueio sem "Pedir" e sem "Sair", os dois POST dão 422 e a sessão segue na 12; outro aparelho entra com a 12 e vê o mesmo texto; depois de `UnblockAsync`, "Sair" responde 303.
- **IT-10** — Dado os bares `rock` e `samba` e uma sessão da comanda 12 em `rock`, quando cada rota `Guest` é chamada sem sessão, com a sessão em `/b/samba/**`, com o relógio passando de 05:59 para 06:00 e com o cookie guardado depois de "Sair", então todas respondem 303 para `/b/{slug}` daquele endereço; com a sessão válida em `/b/rock/**`, as de GET respondem 200. GET `/b/rock` com um cookie de antes de `ResetAsync` traz "Sua entrada acabou e os pedidos saíram da fila. Digite a comanda e o código da TV para entrar de novo."; sem cookie, não.

### 7.4 Testes de Contrato
- N/A — as specs que usam estas telas dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado, num caso em Chromium e em outro em WebKit, um bar criado por comando com catálogo importado e a TV de mentira tocando uma música da casa, quando o cliente abre `/b/{slug}`, passa pelo aviso de privacidade, entra com a comanda 12 e o código que a TV recebeu, busca "evidencias" e toca em "Pedir", então vê "Pedido feito! É a 1ª da fila.", "1 de 3 esperando" e, depois de a TV falar, "Deve tocar em cerca de"; quando a TV avisa o fim da música da casa, "Evidências" passa a "Tocando agora" com "Comanda 12" sem recarregar; o axe não acha violação em Entrar, Privacidade, Buscar e Fila; e, em 320 px, nenhuma das quatro telas tem rolagem lateral.
- **E2E-02** — Dado um bar igual, também com um caso por navegador, quando o cliente abre `/b/{slug}#k=` com 22 letras "A", então vê "Código lido do QR Code" e o endereço sem `#`; toca em "Digitar o código", entra com a comanda 12 e o código da TV, pede uma música, abre "Remover", cancela, abre de novo e confirma; então "0 de 3 esperando" aparece, e "Sair" volta para a tela Entrar.

### 7.6 Outros
- N/A — peso e tempo de abertura são medidos no pacote pela SPEC-0036.

**Dublês e dados de teste:** nenhum módulo falso; bar e catálogo por `RunAdminAsync` (`venue` e `import-catalog --file -`). Na integração, cada chamada direta a um módulo roda num escopo de DI próprio, como numa requisição; a TV fala por `POST /api/v1/tv/sync` com `UseSession(AccessPolicies.Tv, token)`, e os textos são comparados depois de `WebUtility.HtmlDecode`, com `AllowAutoRedirect` desligado para ver o 303. No E2E, cada caso cria um bar com slug próprio e importa as músicas com um artista que só este caso usa, e toca em "Pedir" no item desse artista, porque o catálogo é um só para todos os bares; a TV é o `TestTv`; `AdvanceClockAsync` de 5 s antes de avisar o fim, porque o servidor ignora fim antes disso; e o Playwright responde às miniaturas de `i.ytimg.com` com uma imagem local, porque nenhum teste sai para a internet.

**Ambiente de execução:** local com Docker e CI; o WebKit é obrigatório só no CI (SPEC-0031).

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela nova.
- **Compatibilidade:** quem sobe o host em `Production` passa a precisar de `Juker:Contact`; o pacote da SPEC-0035 pergunta por ele na instalação.
- **Observabilidade:** N/A — o host já registra requisição e erro, e a SPEC-0015 registra a busca sem resultado.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: entrada e privacidade**
- [x] Red: UT-05, UT-06, IT-01, IT-02 e IT-03 com a tag `SPEC-0024:<ID>`, falhando porque as rotas não existem
- [x] Green: tela Entrar, leitura do passe, cookie do aparelho, `/privacidade` e checagem de `Juker:Contact`
- [x] Refactor e validação (G2/G3)

**Fase 2: buscar e pedir**
- [x] Red: UT-04, IT-04, IT-05 e IT-06 falhando pelo motivo certo
- [x] Green: tela Buscar e o POST de pedido
- [x] Refactor e validação (G2/G3)

**Fase 3: fila, bloqueio e saída**
- [x] Red: UT-01, UT-02, UT-03, IT-07, IT-08, IT-09 e IT-10 falhando pelo motivo certo
- [x] Green: tela Fila com o trecho ao vivo, remover, sair, o modo bloqueado, a troca de número e o aviso de entrada que acabou
- [x] Refactor e validação (G2/G3)

**Fase 4: jornada**
- [x] Red: E2E-01 e E2E-02 com os page objects de Entrar, Buscar e Fila, falhando no primeiro passo que falta
- [x] Green: ajustes de script, foco e contraste até as duas passarem em Chromium e WebKit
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 5/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 588ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 15 aviso(s)) — 4466818 | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:24.18); suítes afetadas 5/14: web exit 0 (duration: 11s 759ms); it_produto exit 0 (duration: 4s 624ms); e2e exit 0 (duration: 4m 57s 763ms); arquitetura exit 0 (duration: 3s 451ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 15 aviso(s)); lint exit 0 () — 9a940ee | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 447ms) — 9a940ee | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 9a940ee (ACH-01, ACH-03 e ACH-04 resolvidos; demais minors registrados) — 9a940ee | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:53.36); test exit 0 (duration: 5m 35s 441ms); test_integration exit 0 (duration: 5m 17s 466ms); test_e2e exit 0 (duration: 4m 59s 048ms); arch_test exit 0 (duration: 3s 884ms); security_scan exit 0 ([90m1:36PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 1f201bc | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — b8f6e27 (árvore suja) | 2026-12-26 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T15:59:51Z | review | minor | formulario-malformado-500 | Guest/GuestForm.cs:10-18: corpo de formulário malformado responde 500 e suja o log, também na rota anônima; o certo é 400. Admin/NowForm.cs tem o mesmo código, só para a equipe | teste:tests/Juker.IntegrationTests/Web/Guest/MalformedFormTests.cs | 5 casos vermelhos em bd522b7 (500), verdes em 9a940ee (400) (manual) | 2027-06-24 |
| ACH-02 | 2026-12-26T15:59:52Z | review | minor | corrida-troca-de-numero | EntryEndpoints.cs:86-92 com InsideEndpoints.cs:46: um Pedir da comanda antiga que grava depois da troca de número fica na fila sem dono; exige dois envios simultâneos de propósito e rende no máximo 3 músicas; aceito |  |  |  |
| ACH-03 | 2026-12-26T15:59:52Z | review | minor | entrada-interrompida-sem-teste | EntryEndpoints.cs:83-92: o código não para no meio quando a conexão cai, mas nenhum teste provava | teste:tests/Juker.IntegrationTests/Web/Guest/InterruptedActionTests.cs | em e4c848d; falha com o token da requisição plantado na retirada dos pedidos (manual) | 2027-06-24 |
| ACH-04 | 2026-12-26T15:59:52Z | review | minor | passe-restaurado-no-firefox | Guest/EntryPage.razor:26: campo escondido do passe sem autocomplete=off; ao recarregar, o Firefox pode devolver o valor antigo e o envio levar dois códigos | teste:tests/Juker.Web.UnitTests/Guest/EntryPageTests.cs | vermelho em bd522b7, verde em 9a940ee (manual) | 2027-06-24 |
| ACH-05 | 2026-12-26T15:59:52Z | review | minor | endereco-do-422-sem-get | InsideEndpoints.cs:29,32,33: depois de uma recusa, abrir de novo o endereço responde 405 sem caminho de volta; segue a tabela da spec; propor emenda (GET responde 303) |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O cliente lê o QR Code da TV ou digita o código, informa a comanda e entra, sem cadastro. Ele busca no catálogo do bar, pede, vê a posição e a previsão de cada música, acompanha a fila ao vivo, tira o próprio pedido e sai. A comanda bloqueada só assiste. O aviso de privacidade diz o que é guardado e como pedir para apagar.

### Como foi feito
Testes em `4cbd276` (esqueleto), `740e031`, `e4c848d` e `bd522b7`; código em `1898260`, `98164ce`, `6937b4b`, `a7c3708`, `e68588e`, `15c5c21` e `9a940ee`.

- `EntryEndpoints` cuida da entrada, do passe e do aviso; `InsideEndpoints`, de buscar, pedir, fila, remover e sair. Bar, comanda e aparelho vêm sempre da sessão ou da rota.
- `pass.js` tira o passe do QR do endereço antes de qualquer outra coisa.
- A trava do toque duplo e o redirecionamento do painel passaram a servir às duas áreas; por isso o `touches` foi ampliado, sem mudar o contrato. A trava segura só envios, nunca a busca, e fica em `GuestScreenLayout`.
- A revisão aprovou na primeira leitura. Dois achados foram corrigidos: formulário malformado respondia 500 e agora responde 400 (ACH-01); o campo do passe não é mais guardado pelo navegador (ACH-04).
- Decisões tomadas aqui: `novo` malformado é ignorado; campo que falta responde 422; id malformado em remover responde 404; hora sem zero à esquerda.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Dado o tempo até a música, quando a previsão é escrita, então: 0 s e 1 min dão "1 min"; 1 min 1 s, "2 min"; 7 min 30 s, "8 min"; 59 min, "59 min"; 59 min 1 s, "1 h";… | PASS | `ForecastTests.cs`; CI 51976339191 do PR 41 |
| UT-02 | Aparecem só as faixas, seções e textos que a seção 6 dá para aquela situação, com no máximo 30 em "Próximas" e nenhuma previsão com pausa ou TV fora | PASS | `FragmentRulesTests.cs`, `QueueSituationsTests.cs`; CI 51976339191 do PR 41 |
| UT-03 | Mostra "Tocou às 22h14.", "O bar pulou.", "O bar tirou." e "O vídeo não tocou. Pode pedir outra." | PASS | `FinishedTests.cs`; CI 51976339191 do PR 41 |
| UT-04 | O selo é o do tipo (nenhum em `Other`) e a ação é "Pedir", "Na fila", "Tocando agora" e nenhuma | PASS | `SearchPageTests.cs`; CI 51976339191 do PR 41 |
| UT-05 | O texto está ligado por `aria-describedby` ao campo da tabela (o de bloqueio, em `role="alert"`), a comanda digitada continua, o código volta vazio e o passe só é… | PASS | `EntryPageTests.cs`; CI 51976339191 do PR 41 |
| UT-06 | Devolve o passe no primeiro caso e nulo nos outros | PASS | `PassTests.cs`; CI 51976339191 do PR 41 |
| IT-01 | Os dois recebem 303 `/b/rock/buscar`, a sessão e `__Host-juker-aparelho` com HttpOnly, Secure, SameSite=Lax, Path=/ e 30 dias; GET `/b/rock` responde 303… | PASS | `EntryTests.cs`, `PrivacyTests.cs`; CI 51976339191 do PR 41 |
| IT-02 | O status e o texto são os da seção 6, comanda inválida não conta como tentativa e, depois do 429, o passe ainda entra | PASS | `EntryTests.cs`, `MalformedFormTests.cs`; CI 51976339191 do PR 41 |
| IT-03 | Responde 200 com as cinco seções, cada uma começando pelo texto da seção 6, o contato e os dois links; e o host em `Production` com `Juker:PublicUrl` e sem… | PASS | `PrivacyPageTests.cs`; CI 51976339191 do PR 41 |
| IT-04 | Mostra 20 sugestões sem a de 11 min, as mesmas 20, os dois resultados com o selo certo e o crédito "Vídeos do YouTube", o texto de nada achado e o texto com o… | PASS | `SearchTests.cs`; CI 51976339191 do PR 41 |
| IT-05 | Recebe dois 303 para `/b/rock/fila?novo={id}` com o mesmo id, a página mostra "Pedido feito! É a 1ª da fila." e a fila tem um pedido, da comanda 12 e do aparelho da… | PASS | `RequestTests.cs`; CI 51976339191 do PR 41 |
| IT-06 | A resposta é 422 com a mesma busca, o campo com "evidencias", o texto do módulo em `role="alert"` e a fila igual | PASS | `RequestTests.cs`; CI 51976339191 do PR 41 |
| IT-07 | Vê "2 de 3 esperando", "Deve tocar em cerca de 8 min." na primeira, "Toca depois que as outras comandas tiverem a vez." na segunda, "Remover" só no próprio pedido, o… | PASS | `FragmentCostTests.cs`, `QueueTests.cs`; CI 51976339191 do PR 41 |
| IT-08 | Recebem 422 "Esse pedido não existe." e o pedido fica; A remove com 303 e ele não aparece em "Já passaram"; e remover o que já toca dá 422 "Essa música não está mais… | PASS | `InterruptedActionTests.cs`, `QueueTests.cs`; CI 51976339191 do PR 41 |
| IT-09 | As telas trazem o texto de bloqueio sem "Pedir" e sem "Sair", os dois POST dão 422 e a sessão segue na 12; outro aparelho entra com a 12 e vê o mesmo texto; depois de… | PASS | `EntryTests.cs`, `QueueTests.cs`; CI 51976339191 do PR 41 |
| IT-10 | Todas respondem 303 para `/b/{slug}` daquele endereço; com a sessão válida em `/b/rock/**`, as de GET respondem 200. GET `/b/rock` com um cookie de antes de… | PASS | `AccessTests.cs`, `EntryTests.cs`, `InterruptedActionTests.cs`; CI 51976339191 do PR 41 |
| E2E-01 | Vê "Pedido feito! É a 1ª da fila.", "1 de 3 esperando" e, depois de a TV falar, "Deve tocar em cerca de"; quando a TV avisa o fim da música da casa, "Evidências"… | PASS | `DoubleTapTests.cs`, `GuestNightTests.cs`; CI 51976339191 do PR 41 |
| E2E-02 | Vê "Código lido do QR Code" e o endereço sem `#`; toca em "Digitar o código", entra com a comanda 12 e o código da TV, pede uma música, abre "Remover", cancela, abre… | PASS | `GuestNightTests.cs`; CI 51976339191 do PR 41 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — entrada com 86,5 KB, para um limite de 130 KB; JavaScript das três telas com 5,3 KB, para 35 KB; trecho da fila com 1,2 KB comprimido e 21 consultas com 30 músicas esperando, o mesmo número da fila vazia (IT-07); sem violação de acessibilidade no axe e sem rolagem lateral em 320 px (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Propostas de emenda para a pessoa decidir: com os pedidos pausados, quem tenta pedir vê a mesma frase duas vezes; abrir de novo o endereço de uma recusa responde 405, e poderia voltar para Buscar ou Fila (ACH-05). Risco aceito: um pedido enviado de propósito junto com a troca de número pode ficar na fila com a comanda antiga (ACH-02). Conserto à parte: `Admin/NowForm.cs` ainda responde 500 a formulário malformado, só para a equipe. Para depois: o trecho da fila faz 21 consultas, em número constante. Falta conferir num iPhone de verdade e no Firefox.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 41, com merge commit.

### Pendências
Propostas de emenda para a pessoa decidir: com os pedidos pausados, quem tenta pedir vê a mesma frase duas vezes; abrir de novo o endereço de uma recusa responde 405, e poderia voltar para Buscar ou Fila (ACH-05). Risco aceito: um pedido enviado de propósito junto com a troca de número pode ficar na fila com a comanda antiga (ACH-02). Conserto à parte: `Admin/NowForm.cs` ainda responde 500 a formulário malformado, só para a equipe. Para depois: o trecho da fila faz 21 consultas, em número constante. Falta conferir num iPhone de verdade e no Firefox.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Telas viram páginas prontas do servidor: entrada, busca, fila e privacidade; a fila diz a vez e o que houve com cada pedido; comanda bloqueada só assiste; saem votos, aba Minhas, app instalável e SignalR | ADR-0020, ADR-0021 e ADR-0022: páginas leves, consulta periódica e sessão por código | SPEC-0014, SPEC-0036, SPEC-0041 | thomas, 2026-12-24 |
