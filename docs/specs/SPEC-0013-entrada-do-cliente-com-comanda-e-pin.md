---
id: SPEC-0013
title: Entrada com comanda e código da TV
tier: full
type: feature
user_facing: false
security: [acesso, dados-usuario]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0009, SPEC-0034]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Sessions/Juker.Modules.Sessions/**", "tests/Juker.Modules.Sessions.UnitTests/**", "tests/Juker.IntegrationTests/Sessions/**"]
adrs: [ADR-0004, ADR-0022]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:5ad77b62b1c9f1f610a69fad21edd0c845121b5240393218b7b85ca6d2dd86df;emendas=1
---

# SPEC-0013 — Entrada com comanda e código da TV

## 1. Visão Geral
O cliente aponta a câmera para o QR Code da TV, digita a comanda e entra, sem cadastro. Quem não consegue ler o QR Code digita os quatro números que aparecem na TV e mudam a cada 15 minutos. A entrada vale até a virada da noite. Cada celular usa uma comanda por noite e pode corrigir o número uma vez. Se alguém bagunçar, o gerente recomeça a fila e todos entram de novo.

## 2. Motivação & Escopo
**Motivação:** entrar precisa levar segundos, e só quem está no bar pode pedir. O código que muda na TV prova a presença sem cadastro; o passe do QR Code evita digitação e não gasta tentativa.

**Objetivos (dentro do escopo):**
- Código de 4 dígitos e passe longo por bar, trocados a cada 15 minutos.
- Entrada com comanda e código ou passe, com limite de tentativas erradas por aparelho, por rede e por bar.
- Uma comanda por aparelho por noite, com uma correção de número.
- Reconhecer a sessão, sair e recomeçar (encerrar todas as entradas do bar).
- Limpeza diária do que passou de 30 dias.

**Não-objetivos (fora do escopo):**
- Telas, rotas e cookies: a entrada do cliente é a SPEC-0024; o código aparece na TV pela SPEC-0020 e a SPEC-0021, e no painel pela SPEC-0023.
- Bloqueio de comanda: SPEC-0018.
- Impedir quem limpa os dados do navegador de parecer um aparelho novo: a saída é `ResetAsync`, que o gerente usa em "recomeçar a fila".

## 3. Dependências
- **Implementações necessárias:** SPEC-0009 (código de sessão, limite de tentativas e chave de rede) e SPEC-0034 (banco atualizado na subida, tarefas diárias e `RunDailyJobsAsync`). Por elas já chegam os tipos e os dublês da SPEC-0032 e o kit da SPEC-0033.
- **Contratos consumidos:** `IVenuesModule.GetRulesAsync`, publicado pela SPEC-0032. Quem o implementa é a SPEC-0011; aqui entra o `FakeVenues`.
- **Pré-requisitos externos:** N/A — sem conta, chave ou serviço de fora.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O módulo Sessions é uma casca: `SessionsModule.cs` não registra nada e o `.csproj` só referencia o próprio `.Contracts`. Valem o ADR-0004 (um schema e um `DbContext` por módulo) e o ADR-0022 (sessão por código aleatório, com só o hash no banco).

**Decisão:** o código e o passe não são gravados: saem de uma conta com o segredo do bar e o relógio. O banco guarda o segredo e as entradas. A sessão usa `SessionToken` e o limite usa `IAttemptLimiter`, os dois da SPEC-0009. A noite vem sempre de `VenueRules`.

**Justificativa:** sem código gravado não há tarefa de troca, e reiniciar o Juker não muda o que está na TV nem derruba quem entrou. Trocar o segredo invalida tudo de uma vez.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** código sorteado e gravado a cada troca (uma tarefa a mais que pode falhar no meio da noite); só o código de 4 dígitos, sem passe (uma pessoa errando de propósito fecharia a entrada para a rede inteira do bar); um celular por comanda (o fundador escolheu dividir a comanda entre celulares).

**ADRs:** ADR-0004 e ADR-0022.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — um bar cheio faz poucas dezenas de leituras de sessão por segundo, cada uma por chave.
- **Segurança:** ver 6.2. Passe, código de sessão e chave de rede nunca vão para o log — IT-02. Código e passe são comparados com `CryptographicOperations.FixedTimeEquals`, e o segredo e o código de 4 dígitos também ficam fora do log — conferido na revisão (G4), porque 4 algarismos aparecem em qualquer log.
- **Privacidade e dados pessoais:** guarda comanda, código aleatório do aparelho, noite e horários; a chave de rede não é gravada — IT-02. Some em 30 dias — IT-14.
- **Disponibilidade e resiliência:** segredo e entradas ficam no banco; dez leituras ao mesmo tempo de um bar novo dão o mesmo código — IT-01.
- **Acessibilidade (UI):** N/A — sem tela nesta spec.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** a implementação de `ISessionsModule`, com os tipos da SPEC-0032; nenhuma rota, tela ou comando.
O código de 4 dígitos e o passe do QR Code saem do mesmo segredo do bar e mudam juntos a cada 15 minutos; os anteriores ainda valem.
`EnterAsync` recusa nesta ordem: comanda fora da faixa, tentativas demais, código errado e troca de comanda demais.
Quem entra recebe um código de sessão que vale até a virada da noite, até sair, até entrar de novo pelo mesmo aparelho ou até o bar recomeçar.
`ResetAsync` troca o segredo e encerra, na hora, todas as entradas do bar.

**Segredo, código e passe.** Cada bar tem um segredo de 256 bits, sorteado com `RandomNumberGenerator` na primeira vez que alguém precisa dele. O resto é conta:

```text
w         = segundos Unix ÷ 900, sem a fração                          a janela de 15 minutos
mac       = HMAC-SHA256(segredo, w em 8 bytes big-endian)              32 bytes
Pass      = bytes 0 a 15 do mac em base64url, sem "="                  22 caracteres
Code      = bytes 16 a 19 do mac (uint32 big-endian) módulo 10000      4 dígitos, com zeros à esquerda
ExpiresAt = (w + 1) × 900 segundos Unix
```

Exemplo para conferir: segredo com os 32 bytes de valor 0 a 31, às 2030-01-01 12:00:00 UTC (1893499200 segundos, `w` = 2103888, em bytes `00 00 00 00 00 20 1a 50`). O comando abaixo imprime o passe e o código; o resultado é `Z01BwlS2egAvKlmRb_MxFg 3027`, com `ExpiresAt` às 12:15:00 UTC.

```bash
python3 -c "import hmac,hashlib,base64; m=hmac.new(bytes(range(32)),(2103888).to_bytes(8,'big'),hashlib.sha256).digest(); print(base64.urlsafe_b64encode(m[:16]).decode().rstrip('='), f\"{int.from_bytes(m[16:20],'big')%10000:04d}\")"
```

`GetPinAsync` devolve o par da janela atual. Para entrar, valem o da janela atual e o da anterior: o que apareceu às 12:00 vale até 12:29:59.

**`EnterAsync`**, nesta ordem:

| Passo | Quando | O que acontece |
|---|---|---|
| 1 | `AcceptsComanda` diz não | `COMANDA_OUT_OF_RANGE`; nenhuma tentativa é contada |
| 2 | `Code` é o passe atual ou o anterior | vai para o passo 6, sem consultar nem gastar limite |
| 3 | `Code` é qualquer outro texto | reserva 1 tentativa do aparelho (regra `guest-device`, 5 em 10 min), 1 da rede (regra `guest-network`, 60 em 10 min) e 1 do bar (regra `guest-venue`, 300 em 12 h); se uma recusa, devolve as que já reservou e responde `TOO_MANY_ATTEMPTS`, mesmo com o código certo |
| 4 | não é o código atual nem o anterior | `PIN_INVALID`; as três tentativas ficam contadas |
| 5 | é o código atual ou o anterior | devolve as três reservas |
| 6 | o aparelho já usou 2 números neste bar nesta noite e pede um que não é o último aceito | `DEVICE_COMANDA_LIMIT`, com `{n}` = o último aceito; a sessão em vigor continua |
| 7 | nada recusou | encerra a sessão anterior deste aparelho neste bar e abre a nova |

| Código | Tipo | Texto |
|---|---|---|
| `COMANDA_OUT_OF_RANGE` | Validation | "Comanda inválida. Confira o número na sua comanda." |
| `TOO_MANY_ATTEMPTS` | TooManyRequests | "Muitas tentativas. Tente de novo em alguns minutos ou leia o QR Code da TV." |
| `PIN_INVALID` | Unauthorized | "Código inválido ou vencido. Confira o código na TV ou peça à equipe do bar." |
| `DEVICE_COMANDA_LIMIT` | BusinessRule | "Este aparelho já trocou de comanda hoje. Entre com a comanda {n} ou peça pelo celular de outra pessoa." |

- As janelas de tentativa são deslizantes. A chave do aparelho é `DeviceId`; a da rede, `Network`; a do bar, `Venue`. Espaço nas pontas de `Code` é ignorado.
- O limite do bar é contra quem troca de rede para adivinhar. Quem gasta as 300 de propósito deixa o bar sem entrada por código digitado por até 12 h; o QR Code continua entrando.
- Exemplo do passo 6: entrou com 12 e corrigiu para 15; dali em diante, só a 15 entra naquela noite, quantas vezes quiser. Voltar para a 12 também é recusado.
- Sair ou recomeçar não zera a conta de números do aparelho; a noite seguinte zera. Cada bar conta separado. Vários aparelhos podem usar a mesma comanda.
- Sessão nova: `Night` = `NightOf(agora)`, `ExpiresAt` = `NightEndsAt(agora)`, `Token` = `SessionToken.Create()`. O banco guarda só o hash do `Token`.
- Entradas do mesmo aparelho no mesmo bar são tratadas uma de cada vez. Entrada e `ResetAsync` do mesmo bar também: nenhuma entrada conferida com o segredo antigo sobrevive ao recomeço.

**Outras operações**
- `FindSessionAsync` devolve a identidade enquanto a noite dela for a noite atual do bar, pelas regras em vigor: se a hora da virada mudar, vale a nova. Devolve `null` depois da virada, de `LeaveAsync`, de `ResetAsync`, de outra entrada do mesmo aparelho no bar e para código desconhecido.
- `LeaveAsync` encerra só aquela sessão; código desconhecido não é erro.
- `ResetAsync` troca o segredo (o código e o passe da TV mudam na leitura seguinte) e encerra todas as sessões do bar. Os outros bares não mudam.
- Quem recebe o bar chama `TenantScope.Use`. `FindSessionAsync` e `LeaveAsync` recebem só o código de sessão: leem com `IgnoreQueryFilters(["Tenant"])` e não mexem no `TenantScope`; a tarefa diária idem.
- Tarefa diária: apaga as entradas feitas há mais de 30 dias.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. `SessionsModule.cs` registra o `DbContext`, a interface e a tarefa. O `.csproj` do módulo ganha referência a `Juker.Infrastructure`, a `Juker.Modules.Venues.Contracts` e a `Microsoft.EntityFrameworkCore.Design` (`PrivateAssets="all"`, versão já fixada). `Juker.Modules.Sessions.UnitTests.csproj` perde `JukerAllowZeroTests` e ganha `CsCheck`.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Conta do código e do passe | o exemplo da seção 6 | os mesmos valores | UT-01 |
| Troca a cada 15 min | 12:00:00, 12:14:59 e 12:15:00 | mesmo par nos dois primeiros; outro no terceiro | UT-02 |
| Validade do par | par das 12:00, conferido de 11:59:59 a 12:30:00 | vale de 12:00:00 a 12:29:59 | UT-02, IT-03 |
| Primeiro código do bar | dez leituras ao mesmo tempo, sem segredo ainda | um segredo só, o mesmo par em todas | IT-01 |
| Entrar com o código | comanda 12, código atual | sessão da comanda 12 até 06:00 do dia seguinte | IT-02 |
| Entrar com o passe | comanda 12, passe atual, outro aparelho | entra; os dois aparelhos ficam na comanda 12 | IT-02 |
| Comanda fora da faixa | 0 e 301, faixa 1–300 | `COMANDA_OUT_OF_RANGE`, sem gastar tentativa | IT-04 |
| Código errado | 4 dígitos que não valem; passe vencido | `PIN_INVALID` | IT-03, IT-05 |
| Erros demais no aparelho | 5 códigos errados em 10 min | `TOO_MANY_ATTEMPTS`; o passe ainda entra; passa em 10 min | IT-05 |
| Erros demais na rede | 60 códigos errados em 10 min, de aparelhos diferentes | `TOO_MANY_ATTEMPTS` para quem digita; o passe ainda entra | IT-06 |
| Erros demais no bar | 300 códigos errados em 12 h, de redes diferentes | `TOO_MANY_ATTEMPTS` para quem digita, de qualquer rede, até a janela passar; o passe ainda entra e o outro bar não muda | IT-06 |
| Corrigir a comanda | 12 e depois 15 | entra com a 15 | IT-07 |
| Trocar de novo | 16, ou voltar para a 12 | `DEVICE_COMANDA_LIMIT` citando a comanda 15; a sessão da 15 continua | IT-07 |
| Entrar de novo com a mesma | 15 outra vez; 12 na noite seguinte | entra | IT-07 |
| Uma sessão por aparelho | segunda entrada do mesmo aparelho | a sessão anterior devolve `null` | IT-08 |
| Três números ao mesmo tempo | 12, 15 e 16 juntos, mesmo aparelho | dois aceitos, um recusado, uma sessão em vigor | IT-09 |
| Virada da noite | 05:59 e 06:00 em São Paulo | vale; depois `null` | IT-10 |
| Virada mudada no meio da noite | às 02:00, a virada passa de 06:00 para 01:00 | `null` | IT-10 |
| Sair | `LeaveAsync` com código certo e com código inventado | a sessão acaba; o inventado não é erro | IT-11 |
| Recomeçar | `ResetAsync` com duas pessoas dentro e outras entrando | todas as entradas acabam, o par antigo é recusado e o novo entra | IT-12 |
| Dois bares | o mesmo aparelho no Bar do Rock e no Bar do Samba | uma sessão em cada; o passe de um não entra no outro | IT-13 |
| Limpeza | entradas de 35 e de 16 dias | só a primeira some | IT-14 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | adivinhar os 4 dígitos pelo mesmo aparelho | da 6ª tentativa em 10 min em diante, `TOO_MANY_ATTEMPTS` mesmo com o código certo; com o passe, entra | v5.0.0-6.3.1 | IT-05 |
| AB-02 | acesso | mandar 100 códigos de uma vez, cada um com um `DeviceId` novo | só 60 são conferidos; de outra rede, o código certo entra | v5.0.0-6.3.1 | IT-06 |
| AB-03 | acesso | ocupar várias comandas com um celular só, em sequência ou de uma vez | o terceiro número é recusado; o último aceito entra | regra do produto | IT-07, IT-09 |
| AB-04 | acesso | usar a sessão depois de sair, da virada ou do recomeço | `null`; antes disso, a identidade certa | v5.0.0-7.4.1 | IT-10, IT-11, IT-12 |
| AB-05 | acesso | entrar com foto antiga do QR Code ou com o de outro bar | `PIN_INVALID`; o passe em vigor do próprio bar entra | v5.0.0-8.2.2 | IT-03, IT-13 |
| AB-06 | dados-usuario | achar no banco ou no log o código de sessão, o passe ou a rede de um cliente | só o hash da sessão no banco e nada no log; o código verdadeiro continua valendo | regra do produto | IT-02 |
| AB-07 | acesso | adivinhar os 4 dígitos trocando de rede | só 300 códigos errados são conferidos por bar em 12 h; depois, nem o certo entra, de rede nenhuma; o passe entra e o outro bar não muda | v5.0.0-6.3.1 | IT-06 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | o código tem 4 dígitos, o passe tem 22 caracteres de base64url, e os dois valem do instante em que aparecem até 15 minutos depois de `ExpiresAt` | regra de negócio: quem lê a TV no último segundo ainda consegue entrar | segredos de 32 bytes sorteados; instantes de 2020 a 2040, com o início e o fim da janela | UT-03 |
| INV-02 | um aparelho tem no máximo 2 números aceitos por noite, e o último aceito sempre entra de novo | regra de negócio: uma comanda por aparelho, com uma correção | sequências de 1 a 30 pedidos com números de 1 a 5 | UT-04 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — o módulo está vazio; não há comportamento entregue para prender.

### 7.2 Testes Unitários
- **UT-01** — Dado o segredo com os bytes 0 a 31 e o instante 2030-01-01 12:00:00 UTC, quando o par é calculado, então `Pass` é `Z01BwlS2egAvKlmRb_MxFg`, `Code` é `3027` e `ExpiresAt` é 12:15:00 UTC.
- **UT-02** — Dado o mesmo segredo, quando o par é calculado às 12:00:00, 12:14:59 e 12:15:00, então os dois primeiros são iguais e o terceiro é outro; e o passe das 12:00 é recusado às 11:59:59, aceito às 12:00:00, 12:15:00 e 12:29:59 e recusado às 12:30:00.
- **UT-03** — Dado segredos e instantes gerados pelo CsCheck, quando o par é calculado, então o código e o passe têm o formato da INV-01, `ExpiresAt` vem depois do instante e no máximo 15 min à frente, e os dois são aceitos no próprio instante, em `ExpiresAt` e 1 segundo antes de `ExpiresAt` mais 15 min.
- **UT-04** — Dado sequências de números geradas pelo CsCheck, quando a regra do passo 6 é aplicada a cada pedido, então há no máximo 2 números diferentes entre os aceitos e, depois de cada pedido, o último aceito é aceito de novo.

### 7.3 Testes de Integração
Comum a todos: Bar do Rock com comandas 1–300 e virada às 06:00, e o relógio em 2030-01-01 12:00 UTC (09:00 em São Paulo). "Código errado" é o primeiro entre `0000`, `0001` e `0002` que não é o atual nem o anterior.
- **IT-01** — Dado o bar sem segredo, quando dez `GetPinAsync` saem ao mesmo tempo, cada um no próprio escopo de DI, então todos trazem o mesmo código e o mesmo passe, com `ExpiresAt` às 12:15 UTC; às 12:14 a leitura é igual e às 12:15 o passe é outro.
- **IT-02** — Dado dois aparelhos, quando o primeiro entra com a comanda 12 e o código, e o segundo com a comanda 12 e o passe, então cada um recebe uma sessão da comanda 12, noite 2030-01-01, `ExpiresAt` 2030-01-02 09:00 UTC, e `FindSessionAsync` devolve a mesma identidade; os códigos de sessão, o passe e a chave de rede não aparecem no texto de nenhuma linha das tabelas do módulo nem em nenhuma mensagem guardada por um `ILoggerProvider` do teste, com todos os níveis ligados.
- **IT-03** — Dado o código e o passe lidos às 12:00, quando dois aparelhos tentam às 12:29, um com cada, e um terceiro tenta com o passe às 12:30, então os dois primeiros entram e o terceiro recebe `PIN_INVALID`.
- **IT-04** — Dado um aparelho, quando tenta 0 e 301 dez vezes cada, com o código certo e com o errado, então todas dão `COMANDA_OUT_OF_RANGE` com o texto da seção 6, e logo depois ele entra com a comanda 300 e o código.
- **IT-05** — Dado um aparelho que entrou dez vezes seguidas com a comanda 12 e o código, quando erra o código cinco vezes às 12:00, então recebe cinco `PIN_INVALID`, a sexta tentativa, com o código certo, dá `TOO_MANY_ATTEMPTS`, e no mesmo instante ele entra com o passe; outro aparelho da mesma rede entra com o código; às 12:09 o primeiro ainda é recusado com o código e às 12:11 entra.
- **IT-06** — Dado 100 aparelhos na mesma rede, quando mandam o código errado ao mesmo tempo, cada um no próprio escopo de DI, então 60 recebem `PIN_INVALID` e 40 recebem `TOO_MANY_ATTEMPTS`; depois, um aparelho novo nessa rede é recusado com o código certo e entra com o passe, e outro, em outra rede, entra com o código. Quando mais 240 aparelhos, 60 em cada uma de outras quatro redes, mandam o código errado, então todos recebem `PIN_INVALID` e o bar chega a 300 tentativas: às 12:00, um aparelho de uma rede nova recebe `TOO_MANY_ATTEMPTS` com o código certo, entra com o passe e entra no Bar do Samba com o código de lá; às 23:59 UTC, é recusado cinco vezes com o código certo daquela hora; e às 00:01 UTC entra com o código.
- **IT-07** — Dado um aparelho que entrou com a 12, de novo com a 12 e depois com a 15, quando tenta a 16 e a 12, então as duas dão `DEVICE_COMANDA_LIMIT` com "Entre com a comanda 15" no texto e a sessão da 15 continua valendo; com a 15 ele entra; outro aparelho entra com a 16; às 06:00 do dia seguinte em São Paulo, com o código novo, o primeiro entra com a 12.
- **IT-08** — Dado dois aparelhos na comanda 12, quando o primeiro entra outra vez, então a sessão antiga dele devolve `null`, a nova vale e a do outro aparelho continua.
- **IT-09** — Dado um aparelho novo, quando entra com 12, 15 e 16 ao mesmo tempo, cada uma no próprio escopo de DI, então duas são aceitas, uma dá `DEVICE_COMANDA_LIMIT` e só uma das duas sessões vale.
- **IT-10** — Dado uma sessão aberta, quando o relógio vai a 05:59 e a 06:00 de 2030-01-02 em São Paulo, então ela vale no primeiro e devolve `null` no segundo; em outra noite, com uma sessão aberta às 23:00 e o relógio às 02:00, ela vale com a virada às 06:00 e às 05:00, e devolve `null` quando as regras passam a dizer 01:00.
- **IT-11** — Dado dois aparelhos dentro, um deles com a 12 já corrigida para a 15, quando esse sai por `LeaveAsync` e um código inventado também "sai", então a sessão dele devolve `null` e a do outro continua; ao voltar, a 16 é recusada e a 15 entra.
- **IT-12** — Dado duas sessões no Bar do Rock e uma no Bar do Samba, quando `ResetAsync` do Bar do Rock roda junto com dez entradas de aparelhos novos com o passe antigo, então, no fim, nenhuma sessão do Bar do Rock aberta com o passe antigo vale, a do Bar do Samba vale, o passe antigo dá `PIN_INVALID` e o novo entra.
- **IT-13** — Dado o Bar do Rock e o Bar do Samba, quando o mesmo aparelho entra com a 12 no primeiro e com a 40 no segundo, então as duas sessões valem, cada uma com o próprio bar; o passe do Bar do Rock no Bar do Samba dá `PIN_INVALID`.
- **IT-14** — Dado uma entrada em 2030-01-01 e outra em 2030-01-20, quando o relógio vai a 2030-02-05 e `RunDailyJobsAsync` roda duas vezes, então a tabela de entradas tem só a segunda.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — a jornada é provada na SPEC-0024, em que o cliente entra pela tela.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade.

**Dublês e dados de teste:** só o `FakeVenues`, posto por `AddJukerFake<FakeVenues>()` no lugar de `IVenuesModule`. Não use `AddJukerFakes()`: ele trocaria também o módulo testado. Para mudar as regras no meio do teste (IT-10), embrulhe o dublê numa classe do próprio teste que devolve as regras da vez. Para provar recusa, use o passe, e não o código de 4 dígitos: dois códigos sorteados podem coincidir.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** primeira migration do módulo, com duas tabelas novas (segredo do bar e entradas): `dotnet ef migrations add Initial --project src/Modules/Sessions/Juker.Modules.Sessions --output-dir Infrastructure/Persistence/Migrations`.
- **Compatibilidade:** N/A — primeira implementação da interface; ninguém a usa ainda.
- **Observabilidade:** N/A — cada recusa aparece na hora para quem tenta entrar, na tela da SPEC-0024.
- **Rollback:** reverter o merge; a migration só acrescenta e pode ficar.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regras puras**
- [x] Red: UT-01 a UT-04 com a tag `SPEC-0013:<ID>`, falhando pelo motivo certo
- [x] Green: conta do código e do passe, validade do par e regra de troca de comanda
- [x] Refactor e validação (G2/G3)

**Fase 2: código da TV e entrada**
- [x] Red: IT-01 a IT-09
- [x] Green: `DbContext`, migration `Initial`, `GetPinAsync`, `EnterAsync` e `FindSessionAsync`
- [x] Refactor e validação (G2/G3)

**Fase 3: fim da sessão e limpeza**
- [x] Red: IT-10 a IT-14
- [x] Green: virada, `LeaveAsync`, `ResetAsync` e a tarefa diária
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: unit_sessions exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 2s 151ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — 7209bb3 | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:12.96); suítes afetadas 4/14: unit_sessions exit 0 (duration: 470ms); it_produto exit 0 (duration: 9s 027ms); arquitetura exit 0 (duration: 2s 238ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — b1dd5b3 | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 2s 099ms) — b1dd5b3 | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em b1dd5b3 (0 blocker, 0 major, 3 minor) — b1dd5b3 | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:37.73); test exit 0 (duration: 3m 14s 618ms); test_integration exit 0 (duration: 3m 26s 464ms); test_e2e exit 0 (duration: 33s 151ms); arch_test exit 0 (duration: 2s 162ms); security_scan exit 0 ([90m3:16PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 43a56fd | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — e004ece (árvore suja) | 2026-12-25 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T18:07:43Z | review | minor | teste-de-corrida | a corrida entre entrada e recomeço (IT-12) só usa o passe; nenhum teste refaz a conferência com o código de 4 dígitos (EnterHandler.cs:46-60). Pela leitura está certo |  |  |  |
| ACH-02 | 2026-12-25T18:07:43Z | review | minor | segredo-no-tostring | VenuePin, EntryAttempt, GuestSession e StaffSession mostram código, passe, rede ou token no ToString gerado. Ninguém os escreve no log hoje; os arquivos são de Contracts, fora do touches |  |  |  |
| ACH-03 | 2026-12-25T18:07:43Z | review | minor | consulta-que-cresce | a entrada lê todas as entradas do aparelho na noite com a trava do bar na mão (EnterHandler.cs:117-123): 50 mil entradas de um aparelho custam 9 ms. No uso normal são poucas |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O cliente já pode entrar com o número da comanda e o código da TV, ou pelo passe do QR Code, sem cadastro. O código muda a cada 15 minutos e o anterior ainda vale. A entrada vale até a virada da noite. Cada aparelho pode corrigir a comanda uma vez, quem erra demais espera, e o bar pode recomeçar as entradas quando quiser.

### Como foi feito
Testes em `eba3d05` (esqueleto), `ea80c7d`, `035fd16` e `7209bb3`; código em `a82e057`, `226ce3e` e `b1dd5b3`.

- O código e o passe não são gravados: saem de uma conta com o segredo do bar e o relógio.
- Faixa, passe, limites e código são conferidos fora da trava do bar, para quem erra não atrasar a fila. Dentro dela o segredo é relido, e nenhuma entrada com o segredo antigo sobrevive ao recomeço.
- Encerrar uma sessão apaga só o hash dela; a linha fica até a limpeza de 30 dias, porque conta os números que o aparelho já usou na noite.
- No IT-10, o teste troca as regras pelo próprio dublê, em vez de embrulhá-lo.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | `Pass` é `Z01BwlS2egAvKlmRb_MxFg`, `Code` é `3027` e `ExpiresAt` é 12:15:00 UTC | PASS | `TvPinTests.cs`; CI 51827841003 do PR 31 |
| UT-02 | Os dois primeiros são iguais e o terceiro é outro; e o passe das 12:00 é recusado às 11:59:59, aceito às 12:00:00, 12:15:00 e 12:29:59 e recusado às 12:30:00 | PASS | `TvPinTests.cs`; CI 51827841003 do PR 31 |
| UT-03 | O código e o passe têm o formato da INV-01, `ExpiresAt` vem depois do instante e no máximo 15 min à frente, e os dois são aceitos no próprio instante, em `ExpiresAt`… | PASS | `TvPinTests.cs`; CI 51827841003 do PR 31 |
| UT-04 | Há no máximo 2 números diferentes entre os aceitos e, depois de cada pedido, o último aceito é aceito de novo | PASS | `ComandaSwitchTests.cs`; CI 51827841003 do PR 31 |
| IT-01 | Todos trazem o mesmo código e o mesmo passe, com `ExpiresAt` às 12:15 UTC; às 12:14 a leitura é igual e às 12:15 o passe é outro | PASS | `PinTests.cs`; CI 51827841003 do PR 31 |
| IT-02 | Cada um recebe uma sessão da comanda 12, noite 2030-01-01, `ExpiresAt` 2030-01-02 09:00 UTC, e `FindSessionAsync` devolve a mesma identidade; os códigos de sessão, o… | PASS | `EntryPrivacyTests.cs`, `EntryTests.cs`; CI 51827841003 do PR 31 |
| IT-03 | Os dois primeiros entram e o terceiro recebe `PIN_INVALID` | PASS | `PinTests.cs`; CI 51827841003 do PR 31 |
| IT-04 | Todas dão `COMANDA_OUT_OF_RANGE` com o texto da seção 6, e logo depois ele entra com a comanda 300 e o código | PASS | `EntryTests.cs`; CI 51827841003 do PR 31 |
| IT-05 | Recebe cinco `PIN_INVALID`, a sexta tentativa, com o código certo, dá `TOO_MANY_ATTEMPTS`, e no mesmo instante ele entra com o passe; outro aparelho da mesma rede… | PASS | `EntryLimitTests.cs`; CI 51827841003 do PR 31 |
| IT-06 | 60 recebem `PIN_INVALID` e 40 recebem `TOO_MANY_ATTEMPTS`; depois, um aparelho novo nessa rede é recusado com o código certo e entra com o passe, e outro, em outra… | PASS | `EntryLimitTests.cs`; CI 51827841003 do PR 31 |
| IT-07 | As duas dão `DEVICE_COMANDA_LIMIT` com "Entre com a comanda 15" no texto e a sessão da 15 continua valendo; com a 15 ele entra; outro aparelho entra com a 16; às… | PASS | `ComandaChangeTests.cs`; CI 51827841003 do PR 31 |
| IT-08 | A sessão antiga dele devolve `null`, a nova vale e a do outro aparelho continua | PASS | `EntryTests.cs`; CI 51827841003 do PR 31 |
| IT-09 | Duas são aceitas, uma dá `DEVICE_COMANDA_LIMIT` e só uma das duas sessões vale | PASS | `ComandaChangeTests.cs`; CI 51827841003 do PR 31 |
| IT-10 | Ela vale no primeiro e devolve `null` no segundo; em outra noite, com uma sessão aberta às 23:00 e o relógio às 02:00, ela vale com a virada às 06:00 e às 05:00, e… | PASS | `SessionEndTests.cs`; CI 51827841003 do PR 31 |
| IT-11 | A sessão dele devolve `null` e a do outro continua; ao voltar, a 16 é recusada e a 15 entra | PASS | `SessionEndTests.cs`; CI 51827841003 do PR 31 |
| IT-12 | Dado duas sessões no Bar do Rock e uma no Bar do Samba, quando `ResetAsync` do Bar do Rock roda junto com dez entradas de aparelhos novos com o passe antigo, então,… | PASS | `SessionEndTests.cs`; CI 51827841003 do PR 31 |
| IT-13 | As duas sessões valem, cada uma com o próprio bar; o passe do Bar do Rock no Bar do Samba dá `PIN_INVALID` | PASS | `EntryTests.cs`; CI 51827841003 do PR 31 |
| IT-14 | A tabela de entradas tem só a segunda | PASS | `SessionEndTests.cs`; CI 51827841003 do PR 31 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — dez leituras simultâneas de um bar novo dão o mesmo código (IT-01); nada de passe, sessão ou rede no banco ou no log (IT-02)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Fica registrado: os tipos `VenuePin`, `EntryAttempt` e `GuestSession` mostrariam código, passe e sessão se alguém os escrevesse inteiros no log. Hoje ninguém escreve; as telas precisam do mesmo cuidado.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 31, com merge commit.

### Pendências
Nenhuma spec nova. Fica registrado: os tipos `VenuePin`, `EntryAttempt` e `GuestSession` mostrariam código, passe e sessão se alguém os escrevesse inteiros no log. Hoje ninguém escreve; as telas precisam do mesmo cuidado.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Saem rotas HTTP, telas, modo ouvinte e aviso de troca do código. Entram o passe do QR Code, limites por aparelho, por rede e por bar, até dois números por aparelho na noite, recomeço das entradas e limpeza de 30 dias. | Um cliente podia travar a entrada da rede inteira do bar; o passe do QR não passa pelo limite, e as telas vão para as specs próprias. | SPEC-0021, SPEC-0023, SPEC-0024 | thomas, 2026-12-24 |
