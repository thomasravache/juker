---
id: SPEC-0036
title: Ensaio geral
tier: full
type: feature
user_facing: true
security: none
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: [SPEC-0016, SPEC-0021, SPEC-0023, SPEC-0024, SPEC-0035]
consumes_contract: []
contract_version: 1
touches: ["src/Juker.Host/Program.cs", "tests/Juker.E2ETests/Rehearsal/**", "tests/Juker.IntegrationTests/Host/**", "tests/Juker.IntegrationTests/Security/**", "tests/Juker.TestKit.E2E/**", "tests/Juker.IntegrationTests/Package/**", "tests/Juker.IntegrationTests/Tooling/DotnetCli.cs", "tests/Juker.IntegrationTests/Harness/NestedTestRun.cs", "tests/Juker.E2ETests/Pages/Guest/GuestClock.cs", "tests/Juker.E2ETests/Pages/Admin/PanelClock.cs", "docs/testing.md"]
adrs: [ADR-0013, ADR-0025]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:a6c3db15ddbc9cf549462725b2818720d0f793466e980f77cb31ca67410d51b3;emendas=0
---

# SPEC-0036 — Ensaio geral

## 1. Visão Geral
Antes de ir para o bar, uma sexta-feira inteira é ensaiada: quatro celulares, três comandas, a TV e o gerente. Um vídeo falha, uma música é pulada, uma comanda é bloqueada e a noite vira. Em outra noite, o Juker cai no meio da música e volta sem perder pedido. No fim, o pacote que vai para o bar toca uma música e tem o peso e a rapidez medidos.

## 2. Motivação & Escopo
**Motivação:** cada peça já foi provada sozinha. Falta o defeito que só aparece com tudo junto, e a primeira noite no bar é o pior lugar para achá-lo.

**Objetivos (dentro do escopo):**
- "Sexta-feira": uma noite inteira nas três telas, com a ordem justa conferida até o fim.
- "Noite ruim": o servidor cai duas vezes e nenhum pedido se perde.
- "Jornada curta": entrar, pedir, tocar e pular, também contra o pacote da SPEC-0035.
- Peso e tempo de abertura da página de entrada, medidos no pacote.
- Host que não sobe com registro de serviço faltando, em qualquer ambiente.

**Não-objetivos (fora do escopo):**
- Vídeo de verdade, propaganda e som da TV do bar: SPEC-0043.
- Carga com muitos celulares ao mesmo tempo.
- Consertar tela ou módulo dentro deste PR: defeito em código de outra spec é corrigido antes, num PR daquela spec, contra o contrato dela. Se o contrato precisar mudar, vira impedimento.

## 3. Dependências
- **Implementações necessárias:** SPEC-0021 (TV e player falso; por ela, a decisão da TV, da SPEC-0045), SPEC-0023 (painel), SPEC-0024 (telas do cliente), SPEC-0035 (pacote) e SPEC-0016 (última peça do catálogo). Por elas chegam todos os módulos.
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou servidor; só Docker com Compose e Chromium nesta máquina. Montar o pacote baixa as imagens públicas citadas na SPEC-0035.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Os E2E rodam no AppHost com relógio de teste, em sequência (ADR-0013). O pacote sobe com o compose e roda em `Production`, sem `/_test` e sem relógio de teste (ADR-0025). O host sobe hoje sem conferir os registros (`ValidateOnBuild = false`), porque os módulos entraram um por vez.

**Decisão:** as três jornadas ficam em `tests/Juker.E2ETests/Rehearsal` e usam os page objects que as telas já têm; o que faltar neles fica na mesma pasta. A queda é de verdade: o recurso `juker-host` é parado e iniciado pelos comandos do Aspire (`ResourceCommands`, como `tests/Juker.IntegrationTests/Tooling/AppHostTests.cs` já faz com o Postgres). Contra o pacote, um teste de integração cria o bar pelo comando do pacote e roda a mesma jornada num `dotnet test` aninhado, com o endereço em `JUKER_E2E_BASE_URL`, como o teste de smoke já faz, também com `--no-build`: a suíte `pacote` do `sdd-config.yml` e o CI compilam a solução inteira antes, e compilar de novo ali desfaria a medida de cobertura do CI.

**Justificativa:** o mesmo roteiro prova o código e o pacote, e o que é medido é o que vai para o bar.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** simular a queda só cortando a rede do navegador (não prova que a fila sobrevive ao reinício); subir o pacote no ambiente E2E para ter relógio de teste (seria outro pacote); Lighthouse para medir (pede Node, que o projeto não usa).

**ADRs:** ADR-0013 (E2E) e ADR-0025 (pacote).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** página de entrada com até 130 KB e JavaScript do cliente com até 35 KB — IT-04. O tempo até ela responder ao toque na rede lenta tem meta de 3 s, é só informado e não reprova — IT-05. Cada jornada termina em até 5 min — E2E-01 a E2E-03.
- **Segurança:** o navegador de teste só aceita certificado interno no host `localhost` — UT-02.
- **Privacidade e dados pessoais:** N/A — só dados inventados, em bancos descartados no fim.
- **Disponibilidade e resiliência:** queda e volta não perdem pedido — E2E-02. Registro faltando aparece na subida, e não no primeiro toque do cliente — IT-02.
- **Acessibilidade (UI):** N/A — nenhuma tela nova; cada tela tem a verificação na própria spec.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** no produto muda uma coisa só: o host confere todos os registros de serviço ao subir, em qualquer ambiente.
O resto é ensaio: "Sexta-feira" e "Noite ruim" no AppHost, com relógio de teste, e a jornada curta no AppHost e no pacote.
Peso e tempo são medidos só no pacote, que é o que vai para o bar.
O vídeo é sempre o player falso da SPEC-0021, e o navegador de teste não sai para a internet.
Tempo que passa é relógio adiantado ou condição esperada na tela, nunca espera fixa.

**Conferência ao subir.** `Program.cs` usa `ValidateOnBuild = true` sempre, e sai o comentário que a SPEC-0033 deixou ali; `ValidateScopes` continua só em `Development`. Falta um registro: o processo termina com o erro do .NET, que cita o serviço e o tipo que faltou. Dois testes antigos mudam por causa disso:
- em `tests/Juker.IntegrationTests/Host`, sai a parte que mostra o host de `Development` subindo com um registro faltando, que a SPEC-0033 escreveu como provisória; o IT-02 daqui prova o contrário;
- em `tests/Juker.IntegrationTests/Security`, o teste que tira um módulo do registro de propósito desliga a conferência só no host dele (`UseDefaultServiceProvider` na factory do teste).

**Kit de E2E**

| Peça | O que faz |
|---|---|
| `AspireAppFixture.StopHostAsync()` | para o `juker-host` e volta quando ele não responde mais; o Postgres continua no ar |
| `AspireAppFixture.StartHostAsync()` | sobe o host no mesmo endereço, espera `/health/ready` e adianta o relógio de novo pela soma de tudo o que a execução já adiantou, porque o relógio de teste vive na memória do processo |
| `TestControlClient.AdvanceClockToAsync(TimeOnly)` | adianta o relógio do host até a próxima vez em que forem essas horas em São Paulo. A hora do host é a da máquina de teste mais aquela soma, que fica no `SharedAppHost`, porque cada classe tem o próprio `TestControlClient` |
| `PlaywrightFixture` | aceita certificado interno (`IgnoreHTTPSErrors`) só quando `JUKER_E2E_BASE_URL` é `https` e o host é exatamente `localhost` |

| Variável da jornada curta | Uso |
|---|---|
| `JUKER_E2E_BASE_URL` | ausente: a jornada usa o AppHost e cria o próprio bar. Presente: usa o endereço dela e as três abaixo |
| `JUKER_E2E_VENUE`, `JUKER_E2E_USER` e `JUKER_E2E_PASSWORD` | bar e equipe já criados. Faltou uma: o teste falha com "Falta a variável JUKER_E2E_VENUE.", citando a primeira que faltou |

**"Sexta-feira"** (E2E-01). Bar com comandas 1–300, gerente `gil`, 8 músicas de 3:00 para pedir (P1 a P8) e 3 na playlist da casa (C1 a C3), com títulos sem palavra em comum e códigos de vídeo que nenhum outro teste usa. Celulares: Ana e Beto na comanda 12, Carla na 7, Davi na 30. O player falso recusa o vídeo de P4. Para acabar uma música, o teste adianta 5 s o relógio do servidor, que ignora fim antes disso, e manda o player falso encerrar o vídeo.

Com C1 tocando, os pedidos entram nesta ordem:

| Pedido | P1 | P2 | P3 | P4 | P5 | P6 | P7 | P8 |
|---|---|---|---|---|---|---|---|---|
| Quem | Ana (12) | Beto (12) | Ana (12) | Carla (7) | Carla (7) | Davi (30) | Davi (30) | Davi (30) |
| Posição mostrada ao pedir | 1ª | 2ª | 3ª | 2ª | 4ª | 3ª | 6ª | 8ª |

| Passo | O que acontece | Depois disso | "Próximas" no celular do Davi |
|---|---|---|---|
| 1 | `gil` conecta a TV em `/tv` e abre o painel; os quatro entram com o código que a TV mostra | a TV toca C1, com "Playlist da casa" | vazia |
| 2 | os oito pedidos; depois Beto pede C2, que não está na fila | C2 é recusada: "Sua comanda já tem 3 músicas esperando. Quando uma tocar, dá para pedir outra. Não foi você? Fale com a equipe do bar." | P1, P4, P6, P2, P5, P7, P3, P8 |
| 3 | C1 acaba | a TV toca P1, com "Pedido da comanda 12" | P4, P6, P2, P5, P7, P3, P8 |
| 4 | P1 acaba; o player recusa P4 na hora | a TV toca P5: a falha não gastou a vez da 7. Carla lê "O vídeo não tocou. Pode pedir outra." | P6, P2, P7, P3, P8 |
| 5 | P5 toca 5 s | P4 não aparece mais na busca da Carla, que volta para a Fila | igual |
| 6 | `gil` toca em "Pausar" e depois em "Continuar" | a TV mostra "Pausado pelo bar" e os celulares, "A música está pausada pelo bar."; depois P5 segue | igual |
| 7 | P5 acaba | a TV toca P6 | P2, P7, P3, P8 |
| 8 | `gil` toca em "Pular" | a TV toca P2. Davi lê "O bar pulou." | P7, P3, P8 |
| 9 | `gil` confirma "Não tocar mais aqui" em P7 | P2 continua. Davi lê "O bar tirou." | P8, P3 |
| 10 | `gil` abre "Bloquear comanda 12", lê "Pediram por ela 2 aparelhos." e confirma | P2 para e a TV toca P8. Ana e Beto leem o texto de bloqueio, não têm "Pedir" nem "Sair" em Buscar e voltam para a Fila | vazia |
| 11 | P8 acaba | a TV toca uma da casa | vazia |
| 12 | com a Fila aberta nos quatro celulares, o relógio vai a 06:01 | a TV segue na playlist da casa e os quatro voltam sozinhos para a tela Entrar | — |
| 13 | Ana entra de novo com a 12, já sem bloqueio, e pede P3 | "Pedido feito! É a 1ª da fila."; P7 continua fora da busca | — |
| 14 | `gil` remove o pedido da Ana | Ana lê "O bar tirou." | — |
| 15 | `gil` confirma "Recomeçar a fila" | Ana volta para a tela Entrar e lê "Sua entrada acabou e os pedidos saíram da fila. Digite a comanda e o código da TV para entrar de novo." A música da casa continua | — |

Resultado da noite: tocaram P1, P5 e P8; falhou P4; foram puladas P6 e P2; saíram P7 e P3. Nenhuma comanda tocou duas seguidas enquanto outra esperava.

**"Noite ruim"** (E2E-02). Outro bar, com a TV conectada pela página, 3 músicas na playlist da casa e dois celulares com a Fila aberta: Ana na 12 e Carla na 7. Enquanto toca uma da casa, Ana pede Q1, Carla pede Q2 e Ana pede Q3. A da casa acaba e Q1 começa.

| Passo | O que acontece | O que se confere |
|---|---|---|
| 1 | Q1 está em 0:08 do vídeo e o host é parado | a TV continua em Q1 e mostra "Sem conexão com o Juker. Tentando de novo…"; os celulares mantêm a fila e mostram "Sem conexão. Tentando de novo…" |
| 2 | Q1 acaba com o host parado | 10 s depois a TV toca uma da casa, com "Playlist da casa" |
| 3 | o host volta | a TV avisa o fim de Q1 e passa para Q2; Ana lê Q1 com "Tocou às" e Q3 ainda espera, na 1ª posição; ninguém precisou entrar de novo |
| 4 | Q2 está em 0:08 do vídeo; o host para e volta | a TV continua em Q2 e o player falso não recebe outra ordem de carregar vídeo |
| 5 | Q2 e Q3 acabam | em "Já passaram", com "Tocou às" e uma vez cada, estão Q1 e Q3 para Ana e Q2 para Carla; a TV volta à playlist da casa |

Enquanto o host sobe e o relógio ainda não foi acertado, o teste deixa as páginas sem rede (`SetOfflineAsync`): sem isso, uma batida chegaria com a hora errada.

**Limite e arrumação.** O limite de 5 min de cada jornada é um `CancellationTokenSource` do teste, conferido a cada passo, e nunca o `Timeout` do xUnit: ele passa para o teste seguinte sem esperar a arrumação. A arrumação fica no `DisposeAsync` da classe, com limite próprio e sem o cancelamento do teste. Passando ou falhando, a da "Sexta-feira" adianta o relógio até as 20:00 seguintes, para não deixar outra classe perto da virada, e a da "Noite ruim" sobe o host, se ele está parado, porque as outras classes usam o mesmo.

**Jornada curta** (E2E-03). O bar tem "Evidências", com o artista "Ensaio Geral", e nenhuma playlist da casa, para o pedido tocar na hora. A TV conecta pela página com usuário e senha; o celular entra com a comanda 12 e o código lido na tela da TV, busca "evidencias" e pede a desse artista (o catálogo é um só, e outros testes importam a mesma música); a TV toca com "Pedido da comanda 12"; no painel, "Pular"; a TV mostra "A fila está vazia". Não usa `/_test` quando `JUKER_E2E_BASE_URL` existe; nesse caso confere também que o cookie da sessão se chama `__Host-juker-cliente` e só anda em HTTPS.

**Medidas no pacote,** em Chromium, 390×844, com cache vazio a cada abertura:

| Medida | Como | Limite |
|---|---|---|
| Peso da entrada | bytes recebidos pela rede (`encodedDataLength` do CDP) de tudo o que `/b/{slug}` carrega, fontes incluídas | 133.120 bytes (130 KB) |
| JavaScript do cliente | o mesmo, só dos arquivos `.js` de Entrar, Buscar e Fila, cada arquivo contado uma vez | 35.840 bytes (35 KB) |
| Tempo até responder | pelo CDP, rede de 1,6 Mbps (200.000 bytes/s nos dois sentidos) com 150 ms (`Network.emulateNetworkConditions`) e processador 4 vezes mais lento (`Emulation.setCPUThrottlingRate`). Vai do início da navegação até um toque em "Número da comanda" pôr o foco no campo; o toque só é dado depois do `DOMContentLoaded`, quando os módulos da página já rodaram. Mediana de 3 aberturas | nenhum; a meta é 3 s |

Peso acima do limite: o teste falha e mostra o total, o limite e os 5 arquivos mais pesados. O tempo nunca reprova: na máquina dividida do CI, ele passa da meta sem defeito nenhum. A saída traz sempre os três números e, sem limite, o tamanho comprimido de `/b/{slug}/fila/trecho` com 3 pedidos; os quatro vão para o Relatório de Entrega.

**Design:** N/A — nenhuma tela nova.

**Arquivos/módulos afetados:** ver `touches`. O kit muda em `tests/Juker.TestKit.E2E/AspireAppFixture.cs`, `tests/Juker.TestKit.E2E/SharedAppHost.cs`, `tests/Juker.TestKit.E2E/TestControlClient.cs` e `tests/Juker.TestKit.E2E/PlaywrightFixture.cs`. `docs/testing.md` ganha a seção "Ensaio geral", com o comando de cada jornada, as quatro variáveis e como rodar contra o pacote, com a solução compilada antes.

**Liberdade de implementação:** nomes internos, page objects, títulos das músicas, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Host completo | `Development`, `Testing`, `E2E` e `Production`, cada um com a configuração que exige | sobe e `/health/live` responde 200 | IT-01 |
| Registro faltando | serviço que pede no construtor um tipo não registrado | o host não sobe; o erro cita os dois tipos | IT-02 |
| Noite inteira | os 15 passos da "Sexta-feira" | as ordens e os textos da tabela | E2E-01 |
| Noite com quedas | os 5 passos da "Noite ruim" | três pedidos tocados, uma vez cada | E2E-02 |
| Queda e volta do host no kit | parar e subir com o relógio adiantado | mesmo endereço, mesma hora de teste e sessões ainda abertas | E2E-02 |
| Hora certa no kit | `AdvanceClockToAsync` com 06:01 e, no fim, com 20:00 | a noite vira; a classe seguinte começa às 20:00 | E2E-01 |
| Jornada curta no AppHost | nenhuma variável | entra, pede, toca e pula | E2E-03 |
| Jornada curta no pacote | as quatro variáveis | a mesma jornada passa em `https://localhost`, numa porta livre | IT-03 |
| Variável faltando | só `JUKER_E2E_BASE_URL` | "Falta a variável JUKER_E2E_VENUE." | UT-02 |
| Certificado interno | `https://localhost:20443`; `https://localhost.exemplo` e `https://juker.exemplo` | aceito; recusado | UT-02 |
| Conta do peso | 133.120 e 133.121 bytes; 35.840 e 35.841 de JavaScript | passa; falha com os 5 arquivos mais pesados | UT-01 |
| Peso no pacote | página de entrada e telas do cliente | dentro dos dois limites | IT-04 |
| Tempo no pacote | rede e processador lentos | a saída traz a mediana e a meta de 3 s; não reprova | IT-05 |
| Medida fora do pacote | sem `JUKER_E2E_BASE_URL` | teste pulado: "Só roda contra o pacote (JUKER_E2E_BASE_URL)." | UT-02 |

### 6.2 Casos de Abuso
N/A — nenhuma rota, dado ou acesso novo; os abusos são provados nas specs das telas e dos módulos.

### 6.3 Propriedades
Nenhuma — a ordem justa para toda entrada é provada na SPEC-0018; aqui um exemplo inteiro é seguido passo a passo.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — a única mudança no produto é de propósito: o teste antigo que mostrava o contrário sai (seção 6), e o IT-01 mostra que os quatro ambientes continuam subindo.

### 7.2 Testes Unitários
- **UT-01** — Dado listas de arquivos recebidos que somam 133.120 e 133.121 bytes, e 35.840 e 35.841 de JavaScript, com o mesmo arquivo carregado em três telas, quando a conta do peso é feita, então o primeiro de cada par passa, o segundo falha com o total, o limite e os 5 mais pesados em ordem, e o arquivo repetido conta uma vez.
- **UT-02** — Dado as variáveis ausentes, as quatro presentes, só `JUKER_E2E_BASE_URL`, e os endereços `https://localhost:20443`, `https://localhost.exemplo` e `https://juker.exemplo`, quando a configuração da jornada é lida, então o destino é o AppHost, o pacote ou o erro "Falta a variável JUKER_E2E_VENUE.", as medidas só rodam com endereço definido e o certificado interno só é aceito no primeiro endereço.

### 7.3 Testes de Integração
- **IT-01** — Dado o host real em `Development`, `Testing`, `E2E` e `Production` (este com `Juker:PublicUrl` e `Juker:Contact`), quando sobe, então `/health/live` responde 200 nos quatro (guarda: passa antes da mudança, porque hoje o host sobe sem conferir os registros).
- **IT-02** — Dado um serviço de teste, posto por `ConfigureServices`, que pede no construtor uma interface sem registro, quando o host sobe em `Development`, `Testing` e `Production`, então falha nos três antes de atender, com os nomes do serviço e da interface na mensagem.
- **IT-03** — Dado o pacote no ar em `https://localhost`, numa porta livre, com bar, equipe e "Evidências" criados pelo comando do pacote, quando a jornada curta roda num `dotnet test` aninhado com as quatro variáveis, então o cookie `__Host-juker-cliente` existe no celular e o resultado mostra 1 teste executado, 1 aprovado e nenhum pulado.
- **IT-04** — Dado o mesmo pacote e outro bar, sem TV conectada, quando a página de entrada abre com cache vazio e o cliente entra com o código lido no painel, pede 3 músicas em Buscar e abre a Fila, então os dois totais ficam dentro do limite e a saída traz os números, também com 1 teste executado e nenhum pulado.
- **IT-05** — Dado o mesmo pacote e outro bar, com rede e processador lentos pelo CDP, quando a página de entrada abre 3 vezes com cache vazio, então a saída traz os três tempos até responder ao toque, a mediana e a meta de 3 s, com 1 teste executado, 1 aprovado seja qual for o tempo e nenhum pulado.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado o bar da "Sexta-feira", com os quatro celulares em Chromium, quando os 15 passos acontecem pelas telas, então cada passo mostra o que a tabela diz na TV (1920×1080), no painel (1280×800) e nos celulares (390×844), e a lista "Próximas" é a da tabela depois de cada mudança.
- **E2E-02** — Dado o bar da "Noite ruim" e o player falso no modo normal, quando o host para e volta duas vezes, então os 5 passos se confirmam e os três pedidos tocam uma vez cada.
- **E2E-03** — Dado o destino escolhido pelas variáveis, quando a jornada curta é feita pelas três telas, então a TV toca "Evidências" com "Pedido da comanda 12" e, depois de "Pular", mostra "A fila está vazia".

### 7.6 Outros
- N/A — carga e aparelho de verdade ficam para o teste no bar.

**Dublês e dados de teste:** nenhum módulo falso. Bar, equipe e catálogo nascem por comando: no AppHost, `RunAdminAsync`; no pacote, `docker compose exec -T juker dotnet Juker.Host.dll admin …`. Slug e usuário ganham um final sorteado a cada rodada, porque usuário não se repete entre bares. Os títulos das duas noites também, colado na palavra (`Aurora7k2f`), porque o catálogo é um só e uma palavra comum faria a busca trazer outras músicas. `gil`, P1 e Q1 são os nomes no roteiro. As miniaturas de `i.ytimg.com` são respondidas com uma imagem local. IT-03, IT-04 e IT-05 ficam em `tests/Juker.IntegrationTests/Package`, no namespace da pasta, e na coleção `NestedTestRun`, que roda sozinha depois das outras; sobem um pacote só para os três com as peças dos testes da SPEC-0035 (pasta temporária, nome de projeto, sub-redes e portas livres próprias, tudo desfeito no fim). O nome do site ali é `localhost`, que o navegador abre sem DNS, com a porta em `JUKER_PUBLIC_URL`. Cada teste cria o próprio bar, com 4 músicas e nenhuma playlist da casa. Todo projeto de teste aceita terminar com zero testes; por isso eles conferem a contagem, e não só o código de saída. A parte deles que roda no navegador fica em `Rehearsal`, com as mesmas tags `SPEC-0036:IT-04` e `SPEC-0036:IT-05`; nenhuma leva `Category=Smoke`.

**Ambiente de execução:** local com Docker e Chromium; no CI, as jornadas rodam no job `e2e` e o pacote, no job `integration`. Só Chromium: o WebKit é provado na SPEC-0024.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** host com registro de serviço faltando deixa de subir; antes, o erro só aparecia no uso.
- **Observabilidade:** N/A — sem comportamento novo em execução.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: conferência ao subir**
- [x] Red: IT-02 com a tag `SPEC-0036:IT-02`, falhando porque o host sobe com o registro faltando; IT-01 (guarda) escrito junto e já verde
- [x] Green: `ValidateOnBuild = true` no `Program.cs`, sem o comentário antigo, e os dois testes antigos da seção 6 ajustados
- [x] Refactor e validação (G2/G3)

**Fase 2: kit**
- [x] Red: UT-01 e UT-02, falhando porque a conta do peso e a leitura das variáveis não existem
- [x] Green: conta do peso, variáveis, certificado interno, `StopHostAsync`, `StartHostAsync` e `AdvanceClockToAsync`
- [x] Refactor e validação (G2/G3)

**Fase 3: as noites no AppHost**
- [x] Red: E2E-03, E2E-01 e E2E-02, nessa ordem, falhando no primeiro passo que falta
- [x] Green: roteiros completos, com o limite e a arrumação; defeito de outra spec corrigido no PR dela
- [x] Refactor e validação (G2/G3)

**Fase 4: o pacote**
- [x] Red: IT-03, IT-04 e IT-05, falhando porque nada roda contra o pacote
- [x] Green: criação do bar no contêiner, execução aninhada e medidas; seção "Ensaio geral" em `docs/testing.md`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); pacote exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 39s 758ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 805ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 15 aviso(s)) — d503081 | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:48.68); suítes afetadas 6/14: it_produto exit 0 (duration: 4s 658ms); pacote exit 0 (duration: 4m 09s 354ms); harness exit 0 (duration: 1m 35s 650ms); e2e exit 0 (duration: 6m 40s 214ms); arquitetura exit 0 (duration: 3s 675ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 15 aviso(s)); lint exit 0 () — fe1a2b7 | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 388ms) — fe1a2b7 | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 9ca0809 (4ª leitura; ACH-01 a 05, 07 e 09 resolvidos, ACH-06 e 08 no fechamento) — fe1a2b7 | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:49.71); test exit 0 (duration: 7m 04s 067ms); test_integration exit 0 (duration: 6m 15s 622ms); test_e2e exit 0 (duration: 6m 38s 645ms); arch_test exit 0 (duration: 3s 627ms); security_scan exit 0 ([90m8:28PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 934c819 | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 769154a (árvore suja) | 2026-12-26 |

### Histórico de reprovações
- G4 FAIL 2026-12-26 — ensaio falha à toa em máquina lenta: 2 majors no teste, nenhum no produto (saidas/1226-0036-review-*) — 31a539b
- G4 PASS 2026-12-26 — depois de 1 reprovação(ões)
- G5 FAIL 2026-12-26 — build exit 0 (Time Elapsed 00:00:49.52); test exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); test_integration exit 0 (duration: 6m 12s 261ms); test_e2e exit 0 (duration: 6m 38s 821ms); arch_test exit 0 (duration: 3s 390ms); security_scan exit 0 ([90m6:43PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 1e099df
- G5 PASS 2026-12-26 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T20:43:35Z | review | major | teste-instavel | FridayNightTests.ShouldBeOutAsync chama WaitForNewsAsync numa Fila que navega sozinha para Entrar: 'Execution context was destroyed' em 2 de 4 voltas com 1,5 núcleo | teste:tests/Juker.E2ETests/Rehearsal/FridayNightTests.cs | sem a chamada, a sexta passou 3 de 3 com 1,5 núcleo e 3 de 3 com 1 (db6d706); antes, 2 falhas em 4 com 1,5 (manual) | 2027-06-24 |
| ACH-02 | 2026-12-26T20:43:36Z | review | major | teste-instavel | GuestClock e PanelClock só zeram performance.now no readystatechange; em máquina lenta first-second.js lê antes, e nenhum envio daquela página sai: 3 de 4 voltas com 1 núcleo | teste:tests/Juker.E2ETests/Rehearsal/FridayNightTests.cs | relógio sem troca no meio da abertura (db6d706): 3 de 3 com 1 núcleo, antes 4 falhas em 5; com a trava do produto desligada, 7 de 7 testes de toque duplo falham (manual) | 2027-06-24 |
| ACH-03 | 2026-12-26T20:43:36Z | review | minor | teste-que-nao-falha | A asserção de justiça sobre _turns compara os argumentos do próprio teste e não tem como falhar | teste:tests/Juker.E2ETests/Rehearsal/FridayNightTests.cs | asserção apagada em db6d706; a comanda nas três telas e a lista exata de cargas do player reprovam ordem injusta (manual) | 2027-06-24 |
| ACH-04 | 2026-12-26T20:43:36Z | review | minor | segredo-na-mensagem | ShouldHaveSafeCookieAsync imprime o valor do cookie quando a asserção falha (bar descartável) | teste:tests/Juker.E2ETests/Rehearsal/ShortJourneyTests.cs | db6d706 compara só nome e Secure; a jornada passou no pacote (manual) | 2027-06-24 |
| ACH-05 | 2026-12-26T20:43:36Z | review | minor | comentario-desatualizado | NestedTestRun.cs ainda diz que a causa da falha intermitente não foi confirmada; o fbb95ea a encontrou | teste:tests/Juker.IntegrationTests/Harness/NestedTestRun.cs | comentário corrigido em 944d4a0 (manual) | 2027-06-24 |
| ACH-06 | 2026-12-26T20:43:36Z | review | minor | diagnostico-ausente | O job integration da CI não guarda o trace do Playwright quando a jornada contra o pacote falha |  |  |  |
| ACH-07 | 2026-12-26T21:44:28Z | ci | major | teste-instavel | ShortJourneyTests lê o estado do player uma vez só, logo que a TV diz que a fila está vazia; o player falso obedece ao stopVideo 30 ms depois, e a suíte do G5 falhou 1 vez | teste:tests/Juker.E2ETests/Rehearsal/ShortJourneyTests.cs | b325775 espera o player parar: 5 de 5 com 1 núcleo e 3 de 3 com 1,5; com o core.js sem mandar stop, falha com 'o vídeo para' (manual) | 2027-06-24 |
| ACH-08 | 2026-12-26T22:12:36Z | review | minor | leitura-antes-de-guardar | NetworkMeter tira o arquivo de _open antes de guardá-lo em _files; numa janela de microssegundos o peso sairia sem o último arquivo. Vai no PR de fechamento |  |  |  |
| ACH-09 | 2026-12-26T22:49:47Z | ci | major | teste-depende-do-ambiente | No GitHub o dotnet test aninhado escreve o resumo em cores, e os 3 RehearsalTests não o reconhecem, com a jornada aprovada; numa sessão de agente as cores se desligam e escondem a falha | teste:tests/Juker.IntegrationTests/Package/RehearsalTests.cs | com GITHUB_ACTIONS=true e sem as variáveis de agente: 3 de 3 falham antes de 9ca0809 e 3 de 3 passam depois (manual) | 2027-06-24 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Uma sexta-feira inteira é ensaiada antes do bar: quatro celulares, três comandas, a TV e o gerente, com vídeo que falha, música pulada, comanda bloqueada e a virada das 06:00. Em outra noite, o Juker cai duas vezes e nenhum pedido se perde. A jornada curta também roda contra o pacote que vai para o bar, que tem o peso e o tempo de abertura medidos. O Juker não sobe mais com registro de serviço faltando.

### Como foi feito
Testes em `6913431`, `130fa66` (esqueleto), `3044467`, `a6ec456`, `b3f2577`, `db6d706`, `944d4a0`, `b325775` e `9ca0809`; código em `28ef8be`, `f9475f3`, `fbb95ea`, `7b333a3` e `398abc7`.

- No produto, só `ValidateOnBuild = true` em `Program.cs`. O resto é o kit e os roteiros do ensaio.
- O kit derruba e sobe o host no mesmo endereço (`StopHostAsync`, `StartHostAsync`), acerta a hora (`AdvanceClockToAsync`) e pesa as telas (`PageWeight`).
- O ensaio não achou defeito no produto. Nove defeitos plantados de propósito foram pegos.
- A causa da falha intermitente da listagem de testes foi achada: o `dotnet test` de dentro herdava um identificador do de fora (`fbb95ea`).
- A primeira revisão reprovou o ensaio, que falhava sem motivo em máquina lenta (ACH-01 e ACH-02). Corrigido, passou 6 de 6 voltas com 1 e 1,5 núcleo.
- O `touches` foi ampliado para quatro arquivos de teste, sem mudar o contrato.
- Na primeira entrega, a suíte completa falhou 1 vez: a jornada curta lia o player antes de ele obedecer ao comando de parar (ACH-07). Corrigido em `b325775`, passou 8 de 8 voltas com CPU limitada.
- A primeira CI do PR reprovou os três testes do pacote, com as jornadas aprovadas: no GitHub o resumo sai em cores, e a conferência não o reconhecia (ACH-09). Corrigido em `9ca0809`.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | O primeiro de cada par passa, o segundo falha com o total, o limite e os 5 mais pesados em ordem, e o arquivo repetido conta uma vez | PASS | `PageWeightTests.cs`; CI 52024986409 do PR 42 |
| UT-02 | O destino é o AppHost, o pacote ou o erro "Falta a variável JUKER_E2E_VENUE.", as medidas só rodam com endereço definido e o certificado interno só é aceito no… | PASS | `JourneyTargetTests.cs`; CI 52024986409 do PR 42 |
| IT-01 | `/health/live` responde 200 nos quatro (guarda: passa antes da mudança, porque hoje o host sobe sem conferir os registros) | PASS | `HostStartupTests.cs`; CI 52024986409 do PR 42 |
| IT-02 | Falha nos três antes de atender, com os nomes do serviço e da interface na mensagem | PASS | `HostStartupTests.cs`; CI 52024986409 do PR 42 |
| IT-03 | O cookie `__Host-juker-cliente` existe no celular e o resultado mostra 1 teste executado, 1 aprovado e nenhum pulado | PASS | `RehearsalTests.cs`; CI 52024986409 do PR 42 |
| IT-04 | Os dois totais ficam dentro do limite e a saída traz os números, também com 1 teste executado e nenhum pulado | PASS | `PackageMeasureTests.cs`, `RehearsalTests.cs`; CI 52024986409 do PR 42 |
| IT-05 | A saída traz os três tempos até responder ao toque, a mediana e a meta de 3 s, com 1 teste executado, 1 aprovado seja qual for o tempo e nenhum pulado | PASS | `PackageMeasureTests.cs`, `RehearsalTests.cs`; CI 52024986409 do PR 42 |
| E2E-01 | Cada passo mostra o que a tabela diz na TV (1920×1080), no painel (1280×800) e nos celulares (390×844), e a lista "Próximas" é a da tabela depois de cada mudança | PASS | `FridayNightTests.cs`; CI 52024986409 do PR 42 |
| E2E-02 | Os 5 passos se confirmam e os três pedidos tocam uma vez cada | PASS | `OutageNightTests.cs`; CI 52024986409 do PR 42 |
| E2E-03 | A TV toca "Evidências" com "Pedido da comanda 12" e, depois de "Pular", mostra "A fila está vazia" | PASS | `ShortJourneyTests.cs`, `RehearsalTests.cs`; CI 52024986409 do PR 42 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — no pacote: página de entrada com 86.373 bytes, para um limite de 133.120; JavaScript do cliente com 5.039 bytes, para 35.840 (IT-04); com rede e processador lentos, mediana de 0,51 s até responder ao toque, para uma meta de 3 s (IT-05)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — No PR de fechamento do épico: o trace do Playwright no job `integration` da CI (ACH-06) e a ordem de gravação no `NetworkMeter` (ACH-08). Com 1 núcleo, a volta mais lenta da sexta levou 3min39, para um limite de 5 min. Quando o Postgres reinicia com o Juker de pé, cada pessoa pode ver uma vez "Algo deu errado. Tente de novo."; depois normaliza. Sem teste: a mensagem de `StartHostAsync` quando o host não volta. `Testing/DotnetWithEnvironment.cs` tem a mesma herança de variáveis, hoje sem efeito. Falta o ensaio com vídeo de verdade na TV do bar (SPEC-0043).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 42, com merge commit.

### Pendências
No PR de fechamento do épico: o trace do Playwright no job `integration` da CI (ACH-06) e a ordem de gravação no `NetworkMeter` (ACH-08). Com 1 núcleo, a volta mais lenta da sexta levou 3min39, para um limite de 5 min. Quando o Postgres reinicia com o Juker de pé, cada pessoa pode ver uma vez "Algo deu errado. Tente de novo."; depois normaliza. Sem teste: a mensagem de `StartHostAsync` quando o host não volta. `Testing/DotnetWithEnvironment.cs` tem a mesma herança de variáveis, hoje sem efeito. Falta o ensaio com vídeo de verdade na TV do bar (SPEC-0043).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
