---
id: SPEC-0008
title: Saber antes do dono do bar
tier: full
type: foundation
user_facing: false
security: [integracao, dados-usuario]
status: implemented
created: 2026-09-30
parent: SPEC-0037
depends_on: [SPEC-0036]
consumes_contract: []
contract_version: 2
touches: ["src/Juker.Host/Alerts/**", "src/Juker.Host/Program.cs", "src/Juker.Host/appsettings.json", "src/BuildingBlocks/Juker.Infrastructure/Telemetry/**", "src/BuildingBlocks/Juker.Infrastructure/Jobs/**", "src/BuildingBlocks/Juker.Infrastructure/InfrastructureRegistration.cs", "src/Modules/Playback/Juker.Modules.Playback/**", "tests/Juker.BuildingBlocks.UnitTests/Telemetry/**", "tests/Juker.IntegrationTests/Alerts/**", "deploy/compose.yaml", "deploy/.env.exemplo", "docs/piloto.md", "tests/Juker.IntegrationTests/Cli/AdminProcessTests.cs", "deploy/comum.bash", "tests/Juker.IntegrationTests/Package/PackageFilesTests.cs", ".gitleaks.toml"]
adrs: [ADR-0010, ADR-0018, ADR-0025]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:36e523beb4d2effadc5813136fdb241a2759c49f92ca15c713254505fe58d111;emendas=3
---

# SPEC-0008 — Saber antes do dono do bar

## 1. Visão Geral
Quando a TV do bar perde o sinal, a música para ou os vídeos começam a falhar, quem cuida do Juker recebe uma mensagem no celular, antes de o dono ligar. Quando volta ao normal, chega outra, dizendo quanto tempo durou. É uma mensagem por problema, sem repetição, e fechar a casa pelo botão "Pausar pedidos" não gera aviso.

## 2. Motivação & Escopo
**Motivação:** no piloto, quem cuida do Juker não está no bar. Sem aviso, ele descobre o silêncio pela reclamação do dono, e o log de hoje não ajuda a achar o motivo: é texto solto e uma noite cheia o apaga em minutos.

**Objetivos (dentro do escopo):**
- Avisos de TV sem sinal, silêncio, vídeos falhando, erros do servidor e tarefa diária que falhou, com um aviso na volta.
- Comando `juker admin test-alert`, para saber na hora se o endereço dos avisos funciona.
- Log em JSON, com o identificador da requisição e do bar, sem dado que identifique pessoa e sem segredo.

**Não-objetivos (fora do escopo):**
- Perceber que o servidor inteiro caiu: quem confere de fora é a SPEC-0006.
- Painel de gráficos, histórico de avisos, escolha de horário ou de destinatário por bar.
- Avisar o gerente: o painel da SPEC-0023 já mostra o problema da TV e o que fazer.
- Métricas próprias, aviso de cota do YouTube e amostragem de traces, que o ADR-0010 previa: voltam com um segundo bar.

## 3. Dependências
- **Implementações necessárias:** SPEC-0036, que fecha o épico anterior: TV e reprodução, fila, catálogo, comandos, tarefas diárias e o pacote já funcionam juntos.
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — os testes usam um destino falso nesta máquina. O endereço de verdade entra na SPEC-0006.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O `Juker.ServiceDefaults` já liga o OpenTelemetry e só exporta com endereço configurado (ADR-0010 e ADR-0025). Não há aviso nem redator, e o log sai em texto.

**Decisão:** um laço dentro do próprio Juker lê a situação de cada bar pelos `.Contracts` e manda a mensagem por um POST simples. A regra de quando avisar é uma máquina de estados pura, em `Juker.Infrastructure.Telemetry`; a leitura e o envio ficam em `src/Juker.Host/Alerts`. O redator age no único formatador do console.

**Justificativa:** não pede conta, agente nem serviço a mais, e cabe inteiro nos testes. O que ele não vê, que é a própria queda, a verificação de fora vê.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** regras de alerta num serviço de métricas (pede conta e deixa o aviso fora dos testes); e-mail ou WhatsApp (pedem conta, senha ou contrato); guardar os avisos no banco (o banco fora do ar é um dos problemas a avisar).

**ADRs:** ADR-0010 (telemetria; pela nota de 2026-12-24 dele, valem os avisos, os tempos e os testes daqui), ADR-0018 (limite de tempo e nova tentativa) e ADR-0025 (avisos por webhook).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** uma leitura a cada 30 s, fora das requisições. Pedir, abrir a fila e a batida da TV no meio de uma música não escrevem no log quando dão certo: com 60 celulares perguntando a cada 4 s, os 30 MB guardados acabariam em menos de uma hora — IT-03.
- **Segurança:** o endereço dos avisos é segredo e nunca aparece em log nem em saída de comando — IT-02 e IT-08.
- **Privacidade e dados pessoais:** nenhum endereço de rede, cookie, senha, código da TV, passe ou sessão no log — IT-03. O aviso leva só o nome do bar e o tempo — IT-01.
- **Disponibilidade e resiliência:** destino fora do ar ou lento não segura requisição nem para o laço — IT-08.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** N/A — sem serviço pago; o destino pode ser um canal gratuito de mensagens.

## 6. Artefato A — Contrato
**Interface:** um laço lê todos os bares a cada 30 s e manda uma mensagem curta para `Alerts:WebhookUrl` quando um problema abre e outra quando ele acaba.
Enquanto o problema continua, o mesmo aviso não se repete.
Sem o endereço nada é enviado, e com o destino fora do ar nenhuma requisição espera.
O log passa a ter um objeto JSON por linha, com o identificador da requisição e do bar, e tudo o que é segredo ou endereço de rede vira `[oculto]`.
`juker admin test-alert` manda uma mensagem de teste e diz se ela chegou.

```csharp
// Juker.Infrastructure.Telemetry
public sealed class AlertOptions { public string? WebhookUrl { get; set; } public bool MonitorEnabled { get; set; } = true; }   // seção "Alerts"
// Uma leitura completa, com os avisos que ela gerar. O laço a chama a cada 30 s; os testes, direto. Uma por vez: a segunda espera.
public interface IAlertMonitor { Task CheckAsync(CancellationToken cancellationToken); }
// Os bares que têm uma TV conectada. Quem implementa é o módulo Playback.
public interface IConnectedVenues { Task<IReadOnlyList<VenueId>> ListAsync(CancellationToken cancellationToken); }
```

| Chave | Valor | Ausente ou vazia |
|---|---|---|
| `Alerts:WebhookUrl` | endereço `https://` que recebe os avisos (`http://` só em `localhost` e `127.0.0.1`) | nenhuma mensagem sai |
| `Alerts:MonitorEnabled` | `false` desliga só o laço; é o que os testes usam para chamar `CheckAsync` na hora certa | `true` |

Endereço inválido não derruba o Juker: ele sobe sem avisos e escreve no log "A configuração Alerts:WebhookUrl precisa ser um endereço https://.", sem mostrar o valor. O laço só roda se houver endereço válido. A primeira leitura é 30 s depois da subida, para a TV ter tempo de voltar a falar.

**Avisos do bar.** Cada leitura olha os bares com TV conectada, por `GetStatusAsync` e `GetAsync`. "Com sinal" é `Online`.

| Problema | Abre quando | Texto |
|---|---|---|
| TV sem sinal | a última batida foi há 5 min ou mais | "TV do Bar do Rock sem sinal há 5 min." |
| Vídeos falhando | TV com sinal e `Problem` é `VideosFailing`; sai na primeira leitura que o encontra | "Os vídeos estão falhando no Bar do Rock." |
| Silêncio | TV com sinal e, em todas as leituras dos últimos 2 min, nada toca ou `Problem` é `SoundBlocked`, `PlayerNotReady` ou `NotAdvancing` | "Bar do Rock em silêncio há 2 min." |
| Fim do problema | havia aviso aberto e a leitura encontra TV com sinal, música tocando e `Problem` nulo | "Voltou ao normal no Bar do Rock (8 min)." |

- **Só durante a noite.** Os avisos do bar valem da primeira leitura que encontra uma música iniciada nesta noite (`QueueItem.StartedAt` e `VenueRules.NightOf`), ou TV com sinal e vídeos falhando, até a virada. Na virada, o que estava aberto acaba sem mensagem.
- **Música pausada não é problema.** Com `Paused`, nada abre e nada fecha.
- **Fechar a casa não é problema.** Com os pedidos pausados (`AcceptingRequests` falso), "TV sem sinal" não abre: `docs/piloto.md` manda tocar em "Pausar pedidos" e desligar a TV. Os outros dois avisos continuam valendo, porque neles a TV está com sinal.
- **Um problema por bar.** Do primeiro aviso até "Voltou ao normal", cada texto sai no máximo uma vez. Se a TV volta sem som, o silêncio é avisado quando completar os 2 min dele, e a volta continua sendo uma só.
- **Minutos.** Em "há {n} min", inteiros completos desde o começo daquele problema: a última batida (ou a primeira leitura, se a TV nunca falou) ou a primeira das leituras seguidas em silêncio. Em "({n} min)", desde o começo mais antigo entre os problemas já avisados até a leitura que achou tudo normal, no mínimo 1.
- Bar sem pedido e sem playlist da casa também está em silêncio, e é avisado. Bar que deixa de ter TV conectada é esquecido, sem mensagem.

**Avisos do servidor**, a qualquer hora:

| Problema | Abre | Fecha |
|---|---|---|
| Respostas com status 500 | mais de 10 nos últimos 5 min: "O Juker respondeu com erro 11 vezes em 5 min." (o número é o da leitura) | 5 min sem nenhuma: "O Juker voltou a responder sem erro (12 min)." (desde o primeiro erro contado na abertura) |
| Tarefa diária | terminou com exceção: "A tarefa diária {nome} falhou.", uma vez até ela dar certo | terminou bem: "A tarefa diária {nome} voltou a funcionar." |

- Recusa de regra (4xx) e 503 não contam como erro. O estado fica na memória: depois de reiniciar, um problema que continua é avisado de novo.
- Leitura de um bar que falha (banco fora do ar) não abre nem fecha nada: vira uma linha no log, e as outras partes da leitura seguem.

**Envio.** `POST` com `Content-Type: application/json` e o corpo `{ "text": "…" }`, uma mensagem por vez, na ordem: bares em ordem de nome, erros, tarefas. Qualquer 2xx é entregue. Outro status, redirecionamento (que não é seguido), falha de conexão ou 5 s sem resposta, contados pelo `TimeProvider`: 1 nova tentativa na hora. Falhou de novo: uma linha no log, "Aviso não entregue: o destino respondeu 500." ou "Aviso não entregue: o destino não respondeu.", e aquele aviso não é repetido. Todo aviso, entregue ou não, também vira uma linha de log de nível `Warning`.

**`juker admin test-alert`** manda "Teste do Juker: os avisos chegam aqui." do mesmo jeito.

| Situação | Saída |
|---|---|
| entregue | "Aviso de teste enviado." e saída 0 |
| sem endereço | "Falta o endereço dos avisos (Alerts:WebhookUrl)." no stderr e saída 1 |
| endereço inválido | "A configuração Alerts:WebhookUrl precisa ser um endereço https://." no stderr e saída 1 |
| não entregue | "O aviso não chegou: o destino respondeu 404." ou "O aviso não chegou: o destino não respondeu." no stderr e saída 1 |

**Log.** Fora de `Development`, cada linha do console é um objeto JSON, a partir do host montado. Configuração inválida lida antes disso sai em texto comum, com o valor digitado. Campo sem valor não aparece:

```json
{"time":"2030-01-02T01:10:02.118Z","level":"Warning","category":"Juker.Infrastructure.Pipeline.LoggingCommandHandlerDecorator","message":"Comando … falhou com erro PIN_INVALID: …","requestId":"0HNA…:00000002","venueId":"3f0c…","data":{"CommandType":"…","ErrorCode":"PIN_INVALID","ErrorMessage":"…"},"exception":"…"}
```

- `requestId` é o `HttpContext.TraceIdentifier`, igual em todas as linhas da mesma requisição. `venueId` aparece a partir do momento em que a requisição sabe de qual bar é (`TenantScope`). `data` traz os valores da mensagem, pelo nome.
- `Microsoft.AspNetCore`, `Microsoft.EntityFrameworkCore`, `System.Net.Http.HttpClient` e `Juker.Infrastructure.Pipeline` só escrevem a partir de `Warning`; o resto, a partir de `Information`.
- O pacote não passa destino de OTLP: fora desta máquina nada é exportado, e o log tem um caminho só, o que passa pelo redator.

**Redator.** Vira `[oculto]`, em `message`, `data` e `exception`:

| Onde | O que é trocado |
|---|---|
| campo cujo nome contém `password`, `senha`, `token`, `cookie`, `authorization`, `secret`, `apikey`, `passe`, `network` ou `webhook`, sem diferença de maiúscula | o valor inteiro, também onde ele aparece na mensagem |
| campo `code`, `codigo` ou `pin` com 4 dígitos ou com 22 letras, números, `-` e `_` | o valor inteiro, também na mensagem |
| qualquer texto | endereço IPv4 ou IPv6, menos `127.0.0.1`, `0.0.0.0`, `::1` e `::` |
| qualquer texto | o valor de cookie `juker-…=` e dos parâmetros `key=`, `token=`, `k=`, `codigo=` e `senha=` |
| qualquer texto | sequência isolada de 43 letras, números, `-` e `_`, que é o tamanho do código de sessão |
| qualquer texto | os valores de `Alerts:WebhookUrl`, de `YouTube:ApiKey` e da senha do banco, quando têm 12 letras ou mais |

O redator é a segunda proteção. A primeira continua sendo não escrever esses dados.

**Pacote.** `deploy/compose.yaml` passa `Alerts__WebhookUrl` ao Juker, lido do `.env` por `JUKER_ALERTS_URL`, vazio por padrão. `deploy/.env.exemplo` explica a variável em uma linha e diz que o endereço é segredo. `docs/piloto.md` ganha, em "Para quem cuida do servidor", a linha `docker compose exec -T juker dotnet Juker.Host.dll admin test-alert`.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. `Program.cs` ganha o registro dos avisos e, antes do `UseExceptionHandler`, um passo que põe a requisição no log e conta as respostas 500. A tarefa diária informa o resultado pelo executor em `src/BuildingBlocks/Juker.Infrastructure/Jobs`. Os `.Contracts` e os dublês não mudam.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| TV sem sinal e volta | 5 min sem batida; batida de novo aos 8 min | um aviso; "Voltou ao normal no Bar do Rock (8 min)." | UT-01, IT-01 |
| Outro bar | a TV do Samba continua falando | nenhum aviso do Samba | IT-01 |
| Silêncio | 1 min 59 s e 2 min sem som | nada; "Bar do Rock em silêncio há 2 min." | UT-01, IT-04 |
| Vídeos falhando | freio ligado na TV | aviso na primeira leitura | UT-01, IT-04 |
| Problema que muda | do silêncio para vídeos falhando; TV que volta sem som | cada texto uma vez e uma volta só, contada do primeiro | UT-01, IT-04 |
| Fora da noite | antes da primeira música; depois da virada | nenhuma mensagem | UT-01, IT-05 |
| Casa fechada | "Pausar pedidos" ou "Pausar", e TV desligada | nenhuma mensagem | UT-01, IT-05 |
| Pedidos pausados, TV ligada e sem som | 2 min sem som | o aviso de silêncio | UT-01 |
| Reinício com problema aberto | última batida há 62 min | "TV do Bar do Rock sem sinal há 62 min." | UT-01 |
| TV desconectada ou que nunca falou | bar sai da lista; `LastSeenAt` nulo | esquecido; conta da primeira leitura | UT-01 |
| Erros do servidor | 10 e 11 respostas 500 em 5 min; 404 e 503 | nada; um aviso; não contam | IT-06 |
| Fim dos erros | 5 min sem nenhuma resposta 500 | "O Juker voltou a responder sem erro (9 min)." | IT-06 |
| Leitura que falha | a lista de bares lança exceção | linha no log e os avisos do servidor continuam saindo | IT-06 |
| Tarefa diária | falha hoje e amanhã; funciona depois | um aviso; nada; um aviso de volta | IT-07 |
| Nova tentativa | 500 e depois 200 | entregue uma vez | IT-02 |
| Destino fora do ar | não responde nas duas tentativas | linha no log, requisições normais e o aviso seguinte sai | IT-08 |
| Laço | relógio avançando de 30 em 30 s | o aviso sai sem ninguém chamar | IT-09 |
| Sem endereço ou com endereço inválido | vazio; `http://avisos.exemplo/x` | nenhuma chamada; o host sobe; no segundo caso, a linha de erro sem o endereço | IT-09 |
| Teste do endereço | entregue, sem endereço, inválido e não entregue | texto e saída de cada caso | IT-02 |
| Linha de log | mensagem com quebra de linha, exceção, campos vazios | uma linha de JSON válido, sem os campos vazios | UT-05 |
| Redator | cada linha da tabela e textos parecidos que não são segredo | `[oculto]` no lugar certo; o resto igual | UT-03 |
| Log de uma requisição | recusa com código errado; pedido, fila e batida no meio de uma música, que dão certo | linha com `requestId` e `venueId`; nenhuma linha | IT-03 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | integracao | achar o endereço dos avisos no log ou na saída do comando | aparece só o motivo da falha; com o destino de pé, o aviso chega | v5.0.0-13.3.1 | IT-02, IT-08 |
| AB-02 | integracao | destino que segura a resposta para travar o Juker | página e batida da TV respondem 200 enquanto o envio espera, e ele desiste em 10 s | regra do produto | IT-08 |
| AB-03 | integracao | destino que redireciona a mensagem para outro endereço | o segundo endereço não recebe nada; o comando diz que o destino respondeu 302; com 200, entrega | regra do produto | IT-02 |
| AB-04 | dados-usuario | descobrir pelo log quem entrou, de onde e com qual código | nenhum endereço de rede, cookie, senha, código, passe ou sessão; a linha da recusa está lá | regra do produto | IT-03 |
| AB-05 | dados-usuario | saber pelo aviso o que uma comanda pediu | o corpo tem só o texto da tabela, com o nome do bar e os minutos | regra do produto | IT-01 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | entre duas voltas de um bar nenhum texto se repete; não há volta sem aviso antes; nada sai fora da noite nem com a música pausada; TV sem sinal não sai com os pedidos pausados; os minutos da volta nunca são menores que os do aviso | regra de negócio: aviso repetido ou solto faz a pessoa ignorar todos | sequências de até 200 leituras de 30 em 30 s, com sinal, música pausada, pedidos pausados, problema, música e virada sorteados | UT-02 |
| INV-02 | endereço de rede, cookie, sessão ou segredo configurado posto em qualquer ponto de um texto não sobra na saída, e texto sem nenhum deles sai igual | privacidade: um só vazamento no log basta | IPv4 e IPv6 em todas as escritas, valores de 43 e de 12 a 80 letras, no começo, no meio e no fim | UT-04 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — saúde, tarefas diárias, fila e batida da TV já são presas pelos testes da SPEC-0034, da SPEC-0018 e da SPEC-0020, que continuam verdes sem mudar o que conferem.

### 7.2 Testes Unitários
- **UT-01** — Dado a regra pura dos avisos com a noite já começada e leituras de 30 em 30 s, quando recebe cada sequência, então sai exatamente isto: TV calada desde 22:00:00 → nada às 22:04:30, "TV do Bar do Rock sem sinal há 5 min." às 22:05:00 e "Voltou ao normal no Bar do Rock (8 min)." às 22:08:00; silêncio desde 22:00:00 → aviso às 22:02:00, e com uma leitura normal às 22:01:30 a conta recomeça; vídeos falhando às 22:00:00 e tudo normal às 22:00:30 → aviso na hora e "(1 min)"; TV calada desde 22:00, de volta sem som às 22:06, calada outra vez às 22:09 e normal às 22:20 → sem sinal às 22:05, silêncio às 22:08, nada às 22:14 e "(20 min)"; última batida há 62 min na primeira leitura → "há 62 min"; `LastSeenAt` nulo → conta da primeira leitura; TV com sinal, pedidos pausados e sem som por 2 min → aviso de silêncio; TV calada há 10 min com os pedidos pausados, antes da primeira música, com a música pausada, depois das 06:00 e com o bar fora da lista → nada.
- **UT-02** — Dado sequências de leituras geradas pelo CsCheck, quando a regra dos avisos as recebe, então INV-01 vale em todas.
- **UT-03** — Dado uma tabela com pelo menos um caso por linha do redator e os textos `12:30:45`, `Position 4821`, `PIN_INVALID` num campo `ErrorCode`, `Bar do Rock` e `127.0.0.1`, quando passam pelo redator, então os primeiros viram `[oculto]`, inclusive dentro da mensagem e da exceção, e os outros saem iguais.
- **UT-04** — Dado textos gerados pelo CsCheck com e sem dado proibido, quando passam pelo redator, então INV-02 vale em todos.
- **UT-05** — Dado um registro de log com quebra de linha na mensagem, exceção, dois valores e um escopo de requisição, e outro só com a mensagem, quando o formatador escreve os dois, então saem duas linhas, cada uma um JSON válido com os campos da seção 6, e a segunda não tem `requestId`, `venueId`, `data` nem `exception`.

### 7.3 Testes de Integração
- **IT-01** — Dado os bares Rock e Samba, cada um com playlist da casa e a TV tocando às 09:00, quando a TV do Rock se cala, a do Samba continua batendo e `CheckAsync` roda às 09:04:59, 09:05:00, 09:06:00 e 09:08:00, esta depois de a TV do Rock voltar a tocar, então o destino recebe exatamente duas mensagens, `{ "text": "TV do Bar do Rock sem sinal há 5 min." }` às 09:05 e `{ "text": "Voltou ao normal no Bar do Rock (8 min)." }` às 09:08.
- **IT-02** — Dado o destino falso, quando `juker admin test-alert` roda com ele respondendo 200; 500 e depois 200; 404 duas vezes; 302 para um segundo destino; e sem endereço e com endereço inválido, então o texto, a saída e o número de chamadas são os da seção 6 (1, 2, 2, 2, 0 e 0), o segundo destino não recebe nada e nenhum texto mostra o endereço.
- **IT-03** — Dado o formatador de verdade ligado a um registrador de teste, nos níveis da seção 6, e um cliente vindo de `203.0.113.9`, quando ele erra o código da TV, entra com o código, entra com o passe, pede uma música e abre a fila, quando Ana erra e acerta a senha, a TV conecta e bate, e `youtube-csv` falha com a chave de teste, então nenhuma linha contém o endereço de rede, os valores dos cookies, a senha, o passe ou a chave; os 4 dígitos do código não são o valor de nenhum campo de `data` nem uma palavra de `message` ou `exception`; a recusa do código tem `requestId` e `venueId`; e pedir, abrir a fila e bater no meio de uma música não escreveram nenhuma linha.
- **IT-04** — Dado o Bar do Rock com a TV tocando, quando às 09:01:00 a TV informa `soundBlocked` e `CheckAsync` roda nesse instante, às 09:02:59 e às 09:03:00, sempre depois de uma batida; quando em seguida três músicas falham com menos de 30 s tocados e `CheckAsync` roda; e quando às 09:03:30 uma da casa toca 6 s e `CheckAsync` roda outra vez, então saem três mensagens: "Bar do Rock em silêncio há 2 min.", "Os vídeos estão falhando no Bar do Rock." e "Voltou ao normal no Bar do Rock (2 min).".
- **IT-05** — Dado quatro bares: um com a TV conectada e sem som desde o começo, que se cala antes da primeira música; um que tocava, pausou os pedidos e desligou a TV; um que tocava, pausou a música e desligou a TV; e um que tocava e tem a TV calada desde 05:50, quando `CheckAsync` roda de minuto em minuto até 06:15 e a TV do quarto volta a tocar às 06:10, então a única mensagem é a de TV sem sinal do quarto, às 05:55.
- **IT-06** — Dado um `IVenuesModule` de teste que lança exceção quando mandado e um `IConnectedVenues` que sempre lança, quando GET `/b/rock` responde 500 dez vezes às 09:00 e `CheckAsync` roda, então nada sai; com a 11ª, sai "O Juker respondeu com erro 11 vezes em 5 min."; mais um erro às 09:04 não gera outra; às 09:08:59 nada e às 09:09:00 sai "O Juker voltou a responder sem erro (9 min)."; dez respostas 404 e dez 503 de `/health/ready`, com uma checagem de saúde de teste que falha, não contam; e a falha da lista de bares está no log.
- **IT-07** — Dado uma tarefa diária de teste chamada `prova`, quando ela falha em duas execuções e funciona na terceira, com `CheckAsync` depois de cada uma, então saem "A tarefa diária prova falhou.", nada e "A tarefa diária prova voltou a funcionar.".
- **IT-08** — Dado um destino que segura a resposta e uma TV que acabou de completar 5 min sem sinal, quando `CheckAsync` começa e o destino recebe a chamada, então GET `/b/rock` e a batida da TV de outro bar respondem 200 com o envio ainda esperando; depois de duas vezes 5 s no relógio falso, a leitura termina, o destino recebeu duas vezes o mesmo texto e o log tem "Aviso não entregue: o destino não respondeu.", sem o endereço; quando o destino volta e a TV toca, então "Voltou ao normal" chega.
- **IT-09** — Dado o laço ligado e a TV do Rock calada, quando o relógio falso avança de 30 em 30 s, então o aviso chega sem ninguém chamar `CheckAsync`; com `Alerts:WebhookUrl` vazio, o host sobe e nada é chamado; com `http://avisos.exemplo/x`, o host sobe e o log tem a frase da seção 6, sem `avisos.exemplo`.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — nenhuma tela muda; o caminho inteiro, da batida da TV à mensagem no destino, é provado no IT-01.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade; o teste com destino de verdade é da SPEC-0006.

**Dublês e dados de teste:** módulos de verdade, bares e catálogo criados por comando, TV simulada por POST em `/api/v1/tv/sync`. O destino é um servidor HTTP pequeno em `tests/Juker.IntegrationTests/Alerts`, no molde de `tests/Juker.IntegrationTests/Testing/RecordingServer.cs`: guarda os corpos e responde o que o teste manda. `ConfigureServices` ajusta `AlertOptions` com o endereço dele e, menos no IT-09, com `MonitorEnabled = false`. O relógio é o falso.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — sem tabela; o estado dos avisos fica na memória.
- **Compatibilidade:** o log do console muda de texto para JSON fora de `Development`; nenhum script do pacote lê essas linhas.
- **Observabilidade:** é o assunto da spec.
- **Rollback:** esvaziar `Alerts:WebhookUrl` desliga os avisos sem publicar de novo; para o resto, reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regra dos avisos e redator**
- [x] Red: UT-01 a UT-05 com a tag `SPEC-0008:<ID>`, falhando pelo motivo certo
- [x] Green: máquina de estados, redator e formatador em `Juker.Infrastructure.Telemetry`
- [x] Refactor e validação (G2/G3)

**Fase 2: leitura e envio**
- [x] Red: IT-01, IT-02, IT-04, IT-05, IT-08 e IT-09 falhando pelo motivo certo
- [x] Green: `IConnectedVenues`, monitor, laço, envio, `test-alert` e a linha dele em `docs/piloto.md`
- [x] Refactor e validação (G2/G3)

**Fase 3: servidor, log e pacote**
- [x] Red: IT-03, IT-06 e IT-07 falhando pelo motivo certo
- [x] Green: contagem de respostas 500, resultado da tarefa diária, escopo da requisição, níveis do log, `deploy/compose.yaml` e `deploy/.env.exemplo`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 11/14: unit_venues exit 0 (verde: duration: 2s 300ms); unit_sessions exit 0 (verde: duration: 473ms); unit_catalog exit 0 (verde: duration: 1s 406ms); unit_queue exit 0 (verde: duration: 4s 701ms); unit_playback exit 0 (verde: duration: 2s 132ms); unit_kit exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); pacote exit 0 (verde: duration: 4m 15s 724ms); e2e exit 0 (verde: duration: 6m 42s 538ms); arquitetura exit 0 (verde: duration: 3s 592ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 16 aviso(s)) — 54664c1 | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:55.52); suítes afetadas 11/14: unit_venues exit 0 (duration: 2s 632ms); unit_sessions exit 0 (duration: 485ms); unit_catalog exit 0 (duration: 1s 345ms); unit_queue exit 0 (duration: 5s 256ms); unit_playback exit 0 (duration: 2s 187ms); unit_kit exit 0 (duration: 1s 654ms); it_produto exit 0 (duration: 4s 685ms); pacote exit 0 (duration: 4m 20s 742ms); e2e exit 0 (duration: 6m 42s 725ms); arquitetura exit 0 (duration: 3s 553ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 16 aviso(s)); lint exit 0 () — d352474 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 714ms) — d352474 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 4d34a60 (nenhum blocker ou major; ACH-01 a ACH-09 minor) — e448980 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:50.54); test exit 0 (duration: 7m 07s 403ms); test_integration exit 0 (duration: 6m 29s 495ms); test_e2e exit 0 (duration: 6m 43s 923ms); arch_test exit 0 (duration: 4s 114ms); security_scan exit 0 ([90m1:36AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — bd9d46b | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 439c91c (árvore suja) | 2026-12-27 |

### Histórico de reprovações
- G5 FAIL 2026-12-27 — build exit 0 (Time Elapsed 00:00:52.79); test exit 0 (duration: 7m 06s 403ms); test_integration exit 0 (duration: 6m 30s 701ms); test_e2e exit 0 (duration: 6m 42s 420ms); arch_test exit 0 (duration: 4s 218ms); security_scan exit 1 ([90m1:11AM[0m [33mWRN[0m [1mleaks found: 2[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 549548f
- G5 PASS 2026-12-27 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T03:13:37Z | review | minor | teste-faltando | VenueNight.cs:35: nenhum teste falha se a pausa deixar de zerar a conta do silêncio. | teste:tests/Juker.BuildingBlocks.UnitTests/Telemetry/VenueAlertsTests.cs | Pausa_zera_a_conta_do_silencio, em 0333de5: falhou com a linha retirada (manual) | 2027-06-25 |
| ACH-02 | 2026-12-27T03:13:38Z | review | minor | teste-faltando | RequestObservation.cs: nenhum teste passa pelo ramo em que a própria página de erro falha e a resposta 500 ainda não começou. | teste:tests/Juker.IntegrationTests/Alerts/ServerAlertsTests.cs | Erro_conta_tambem_quando_a_propria_pagina_de_erro_quebra, em 0333de5: falhou sem a soma no catch (manual) | 2027-06-25 |
| ACH-03 | 2026-12-27T03:13:38Z | review | minor | queda-fora-do-redator | Program.cs:54 e :77: exceção na subida sai no stderr em texto de várias linhas, sem JSON e sem redator, com o IP do banco. Contradiz a seção 6 (Log). | teste:tests/Juker.IntegrationTests/Cli/AdminProcessTests.cs | Com_o_banco_fora_do_ar_o_servidor_so_escreve_JSON_sem_o_IP_e_sem_a_senha: vermelho em 24a4337, verde em ca349cf (manual) | 2027-06-25 |
| ACH-04 | 2026-12-27T03:13:38Z | review | minor | relogio-para-tras | ServerErrorAlerts.cs:51-57: se o relógio volta, um erro com hora futura trava a limpeza da fila, e os erros de horas diferentes somam um aviso falso. | teste:tests/Juker.BuildingBlocks.UnitTests/Telemetry/ServerErrorAlertsTests.cs | Erro_de_antes_de_o_relogio_voltar_1_hora_nao_segura_os_outros_na_conta_de_5_min: vermelho em 24a4337, verde em ca349cf (manual) | 2027-06-25 |
| ACH-05 | 2026-12-27T03:13:38Z | review | minor | redator-lacuna | LogRedactor.cs:115 e :125: IPv6 encostado em letra (2001:db8::7x) não é trocado, e o gerador do UT-04 não cola letra no endereço. Nenhuma linha do Juker escreve assim. |  |  |  |
| ACH-06 | 2026-12-27T03:13:38Z | review | minor | redator-esconde-demais | LogRedactor.cs:47 e :79-82: valor curto de campo com nome de segredo (TokenCount=1) é trocado na linha inteira; versão com quatro partes parece IPv4. Nenhum log do Juker tem campo assim. |  |  |  |
| ACH-07 | 2026-12-27T03:13:38Z | review | minor | spec-desatualizada | Seção 6, Minutos: a volta conta desde o começo do primeiro problema avisado, mas só o começo mais antigo entre os avisados cumpre a INV-01. O código usa o mais antigo; a frase pede emenda. |  |  |  |
| ACH-08 | 2026-12-27T03:41:23Z | review | minor | queda-fora-do-redator | Configuração inválida lida antes de montar o host (Juker:TrustedProxies, DailyJobs:Enabled) sai em texto comum, com o valor digitado; não é segredo. A revisão sugere aceitar e dizer na seção 6 que o JSON vale a partir do host montado. |  |  |  |
| ACH-09 | 2026-12-27T04:12:30Z | ci | minor | falso-segredo-no-teste | O security_scan do G5 parou em dois valores inventados dos testes (AlertInbox.cs:22, em ed26bb7, e ConsolePrivacyTests.cs:181, em b0f8b7f). Nenhum segredo de verdade. | lint:.gitleaks.toml | exceção por arquivo e texto exatos em 4d34a60, com as regras padrão mantidas; revisada (manual) | 2027-06-25 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Quem cuida do Juker recebe uma mensagem quando a TV do bar fica 5 min sem sinal, a música para por 2 min, os vídeos falham, o servidor responde com erro ou uma tarefa diária falha, e outra quando tudo volta ao normal, com o tempo que durou. Cada problema avisa uma vez só, e fechar a casa pelo botão "Pausar pedidos" não avisa. `juker admin test-alert` confere o endereço dos avisos na hora. O log do servidor virou uma linha JSON por registro, sem segredo nem endereço de rede.

### Como foi feito
Testes em `995cd04` (esqueleto), `e6739bc`, `ed26bb7`, `c0e89d4`, `57f8629`, `b0f8b7f`, `0333de5` e `24a4337`; código em `0471fc5`, `197b08e`, `624091b`, `1058136` e `ca349cf`; exceção da busca por segredos em `4d34a60`.

- As regras são puras, em `Juker.Infrastructure/Telemetry`: `VenueAlerts`, `ServerErrorAlerts` e `DailyJobAlerts`. A leitura e o envio ficam em `src/Juker.Host/Alerts`.
- Cada leitura fecha o banco antes de enviar. Um bar com erro não atrapalha os outros, e o envio desiste em 10 s.
- O cliente dos avisos não segue redirecionamento e não deixa rastro do endereço em log nem em trace.
- O redator age no único formatador do console. Se uma expressão estoura 1 s, a linha sai toda oculta.
- Queda na subida, como banco fora do ar, também vira uma linha JSON, e o processo termina com 1.
- O endereço entra por `JUKER_ALERTS_URL`, no `.env` do pacote.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Sai exatamente isto: TV calada desde 22:00:00 → nada às 22:04:30, "TV do Bar do Rock sem sinal há 5 min." às 22:05:00 e "Voltou ao normal no Bar do Rock (8 min)." às… | PASS | `VenueAlertsTests.cs`; CI 52057691669 do PR 45 |
| UT-02 | INV-01 vale em todas | PASS | `VenueAlertsPropertyTests.cs`; CI 52057691669 do PR 45 |
| UT-03 | Os primeiros viram `[oculto]`, inclusive dentro da mensagem e da exceção, e os outros saem iguais | PASS | `LogRedactorTests.cs`; CI 52057691669 do PR 45 |
| UT-04 | INV-02 vale em todos | PASS | `LogRedactorPropertyTests.cs`; CI 52057691669 do PR 45 |
| UT-05 | Saem duas linhas, cada uma um JSON válido com os campos da seção 6, e a segunda não tem `requestId`, `venueId`, `data` nem `exception` | PASS | `JsonLogFormatterTests.cs`; CI 52057691669 do PR 45 |
| IT-01 | O destino recebe exatamente duas mensagens, `{ "text": "TV do Bar do Rock sem sinal há 5 min." }` às 09:05 e `{ "text": "Voltou ao normal no Bar do Rock (8 min)." }`… | PASS | `TvSignalTests.cs`; CI 52057691669 do PR 45 |
| IT-02 | O texto, a saída e o número de chamadas são os da seção 6 (1, 2, 2, 2, 0 e 0), o segundo destino não recebe nada e nenhum texto mostra o endereço | PASS | `TestAlertCommandTests.cs`; CI 52057691669 do PR 45 |
| IT-03 | Nenhuma linha contém o endereço de rede, os valores dos cookies, a senha, o passe ou a chave; os 4 dígitos do código não são o valor de nenhum campo de `data` nem uma… | PASS | `ConsolePrivacyTests.cs`, `AdminProcessTests.cs`; CI 52057691669 do PR 45 |
| IT-04 | Saem três mensagens: "Bar do Rock em silêncio há 2 min.", "Os vídeos estão falhando no Bar do Rock." e "Voltou ao normal no Bar do Rock (2 min)." | PASS | `SilenceTests.cs`; CI 52057691669 do PR 45 |
| IT-05 | A única mensagem é a de TV sem sinal do quarto, às 05:55 | PASS | `NightLimitsTests.cs`; CI 52057691669 do PR 45 |
| IT-06 | Nada sai; com a 11ª, sai "O Juker respondeu com erro 11 vezes em 5 min."; mais um erro às 09:04 não gera outra; às 09:08:59 nada e às 09:09:00 sai "O Juker voltou a… | PASS | `ServerErrorAlertsTests.cs`, `ServerAlertsTests.cs`; CI 52057691669 do PR 45 |
| IT-07 | Saem "A tarefa diária prova falhou.", nada e "A tarefa diária prova voltou a funcionar." | PASS | `ServerAlertsTests.cs`; CI 52057691669 do PR 45 |
| IT-08 | GET `/b/rock` e a batida da TV de outro bar respondem 200 com o envio ainda esperando; depois de duas vezes 5 s no relógio falso, a leitura termina, o destino recebeu… | PASS | `SlowInboxTests.cs`; CI 52057691669 do PR 45 |
| IT-09 | O aviso chega sem ninguém chamar `CheckAsync`; com `Alerts:WebhookUrl` vazio, o host sobe e nada é chamado; com `http://avisos.exemplo/x`, o host sobe e o log tem a… | PASS | `LoopTests.cs`; CI 52057691669 do PR 45 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — com um destino que não responde, a página do bar e a batida da TV responderam 200 enquanto o envio esperava (IT-08); 400 mil caracteres feitos para atrapalhar passaram pelo redator em menos de 200 ms por texto (medida da revisão, num clone)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — O primeiro G5 parou na busca por segredos por causa de dois valores inventados dos testes; a exceção vale só para esses dois textos exatos, cada um no seu arquivo, e foi revisada (ACH-09). Emendas a propor na seção 6: a volta conta desde o começo mais antigo entre os problemas avisados (ACH-07), e o JSON vale a partir do host montado, porque configuração inválida lida antes disso sai em texto comum, sem segredo (ACH-08). À espera de aceite da pessoa: IPv6 colado em letra não é trocado (ACH-05), e valor curto num campo com nome de segredo é trocado na linha inteira (ACH-06); nenhum log do Juker cai nesses casos. Número de versão com quatro partes parece IPv4 e sai oculto. Sem teste automático: o mínimo de 1 min na volta quando o relógio anda para trás com o aviso aberto. O teste com um destino de verdade é da SPEC-0006.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 45, com merge commit.

### Pendências
O primeiro G5 parou na busca por segredos por causa de dois valores inventados dos testes; a exceção vale só para esses dois textos exatos, cada um no seu arquivo, e foi revisada (ACH-09). Emendas a propor na seção 6: a volta conta desde o começo mais antigo entre os problemas avisados (ACH-07), e o JSON vale a partir do host montado, porque configuração inválida lida antes disso sai em texto comum, sem segredo (ACH-08). À espera de aceite da pessoa: IPv6 colado em letra não é trocado (ACH-05), e valor curto num campo com nome de segredo é trocado na linha inteira (ACH-06); nenhum log do Juker cai nesses casos. Número de versão com quatro partes parece IPv4 e sai oculto. Sem teste automático: o mínimo de 1 min na volta quando o relógio anda para trás com o aviso aberto. O teste com um destino de verdade é da SPEC-0006.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| escopo | 2026-09-30 | Alertas e uptime check versionados agora e ativados com a SPEC-0006; conta do backend e segredos OTLP saem dos pré-requisitos; disparo real do alerta transferido para a SPEC-0006 | CD e ambientes adiados por decisão do fundador | SPEC-0006 | thomas — autorização prévia no chat (2026-09-30: "deixar a infra de fora… optar pela recomendação"), confirmada por thomas no chat em 2026-10-13 |
| 2 | 2026-12-24 | Saem a conta de telemetria, os arquivos de alerta e as métricas de negócio; entram avisos por webhook (TV sem sinal, silêncio, vídeos falhando, erros 500, tarefa diária) e log em JSON com redator | Avisar quem cuida do bar antes da reclamação, sem conta nem servidor no ar | SPEC-0006 | thomas, 2026-12-24 |
| texto | 2026-12-29 | A volta conta os minutos desde o começo mais antigo entre os problemas avisados (ACH-07); o log em JSON vale a partir do host montado (ACH-08) | O texto passa a dizer o que o código já faz; nenhum comportamento muda | nenhuma | thomas, 2026-12-29 |
