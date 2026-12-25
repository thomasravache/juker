---
id: SPEC-0009
title: Segurança básica e sessões
tier: full
type: feature
user_facing: false
security: [acesso, dados-usuario]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0032, SPEC-0033]
consumes_contract: []
contract_version: 2
touches: [src/Juker.Host/Security/**, src/BuildingBlocks/Juker.SharedKernel/**, src/BuildingBlocks/Juker.Infrastructure/Security/**, tests/Juker.TestKit/Access/**, tests/Juker.BuildingBlocks.UnitTests/Security/**, tests/Juker.BuildingBlocks.UnitTests/Juker.BuildingBlocks.UnitTests.csproj, tests/Juker.IntegrationTests/Security/**, tests/Juker.ArchitectureTests/PublicApi/**, tests/Juker.IntegrationTests/BuildingBlocks/OutboxLatencyTests.cs, tests/Juker.IntegrationTests/Harness/TemplateDatabaseTests.cs, tests/Juker.IntegrationTests/Harness/TimingTests.cs, tests/Juker.IntegrationTests/BuildingBlocks/OutboxRetryTests.cs, tests/Juker.IntegrationTests/BuildingBlocks/OutboxOptInTests.cs]
adrs: [ADR-0002, ADR-0016, ADR-0022]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:a2a87183470f32838f66f14fa190adec3ca38681cb8d5f2c0eb505ac43eb74a1;emendas=2
---

# SPEC-0009 — Segurança básica e sessões

## 1. Visão Geral
Define quem passa em cada porta do Juker: o cliente com a comanda, a equipe com a senha e a TV do bar. Quem não entrou volta para a tela de entrada, quem é de outro bar não vê nada deste e quem sai perde o acesso na hora. Também recusa comando que vem de outro site e freia quem fica chutando senha ou código.

## 2. Motivação & Escopo
**Motivação:** as próximas specs criam contas, comandas, TV e telas. Se cada uma inventasse a própria proteção, um esquecimento bastaria para um cliente pular a música dos outros. Aqui a proteção fica num lugar só e já vem ligada.

**Objetivos (dentro do escopo):**
- Três acessos (`Guest`, `Staff`, `Tv`) por código de sessão em cookie, conferido no módulo dono a cada requisição e, em `/b/{slug}/**`, separado por bar.
- Negar por padrão: rota sem declaração não abre, e um teste percorre todas as rotas.
- Regra de origem no lugar de token de formulário, cabeçalhos de segurança, endereço real atrás do proxy e limites de tamanho e de ritmo.
- Peças para os módulos (código de sessão, limite de tentativas, chave de rede) e para os testes (agir como cliente, equipe, TV ou outro site).

**Não-objetivos (fora do escopo):**
- Telas de entrada (SPEC-0021, SPEC-0023 e SPEC-0024), páginas de erro (SPEC-0007), recuperação de senha, segundo fator e níveis de acesso dentro da equipe.
- Contas, senha, comanda, código da TV e TV conectada (SPEC-0011, SPEC-0013 e SPEC-0020). Aqui os dublês de `tests/Juker.Fakes` respondem por eles.

## 3. Dependências
- **Implementações necessárias:** SPEC-0032 (tipos dos `.Contracts`, `Juker.Fakes` e pacote `CsCheck`) e SPEC-0033 (encaixes `AddJukerSecurity()` e `UseJukerSecurity()` já chamados no `Program.cs`, `AllowAnonymous` em `/health/**`, `/_diag/**` e `/_test/**`, e `Juker:PublicUrl` nos testes que sobem o host em `Production`).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — sem conta, chave ou serviço de fora.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Os módulos ainda são cascas: nenhum implementa sessão. Valem o ADR-0022 (código aleatório, origem e separação entre bares), o ADR-0002 (erro em `ProblemDetails` com `code`) e o ADR-0016 (nada sensível no log).

**Decisão:**
- Um esquema de autenticação por acesso, os três com a mesma classe, que herda de `SignInAuthenticationHandler<AuthenticationSchemeOptions>`, lê o cookie e pergunta ao módulo dono. Módulo que não está registrado vale como sem sessão.
- `FallbackPolicy` que nega sempre, e um `IAuthorizationMiddlewareResultHandler` próprio que escolhe entre 303 e 401. A `FallbackPolicy` também pega requisição que não caiu em rota nenhuma: se `GetEndpoint()` não é um `RouteEndpoint`, ele deixa seguir, e o ASP.NET responde 404 ou 405.
- `UseJukerSecurity()` chama `UseAuthentication()` e `UseAuthorization()`: sem isso o .NET põe os dois sozinho no começo, antes da regra de origem. Os cabeçalhos entram por `Response.OnStarting`, para valer também em erro, quando o ASP.NET limpa a resposta.
- `ForwardedHeadersOptions`: limpar `KnownProxies` e `KnownIPNetworks` antes de pôr as redes configuradas. Com as duas listas vazias o ASP.NET confia em todo mundo; por isso, sem rede configurada, esse middleware não entra.

**Justificativa:** quem escreve uma rota nova só diz qual é a política. O resto acontece antes de o código dela rodar.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** cookie cifrado do ASP.NET Core (não dá para cancelar no servidor e depende de chaves guardadas fora do banco); token em cada formulário (página aberta antes de trocar o contêiner pararia de funcionar); limitador do ASP.NET Core (não devolve tentativa nem segue o relógio falso dos testes).

**ADRs:** ADR-0002, ADR-0016 e ADR-0022.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** cada requisição com sessão faz uma consulta ao módulo dono, e mais uma ao bar em `/b/{slug}/**`. Não há cópia em memória, para sair valer na hora — IT-02.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** o código da sessão existe só no cookie; o módulo grava o hash. A chave de rede vive só na memória do limitador. Nenhum dos dois vai para o log — IT-12.
- **Disponibilidade e resiliência:** o limitador guarda no máximo 10.000 chaves por regra e zera quando o servidor reinicia — UT-03.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** toda rota do Juker declara uma das três políticas ou `AllowAnonymous()`; sem declaração, ela não abre para ninguém.
A sessão é um código aleatório num cookie, e o módulo dono diz a cada requisição de quem ele é.
Método que muda algo só passa se o pedido vier do próprio site; por isso nenhuma rota GET muda estado.
Recusa em `/api/**` sai em `application/problem+json` com `code` e o texto em `title`; nas outras rotas sai só o status, e a SPEC-0007 desenha a página.
Ordem em cada requisição: proxy, cabeçalhos, tamanho, origem, sessão, política e ritmo. Só então a rota roda.

```csharp
// Juker.SharedKernel: as telas só enxergam este projeto e os .Contracts
public static class AccessPolicies { public const string Guest = "Guest", Staff = "Staff", Tv = "Tv"; }
public static class AccessSession { public static ClaimsPrincipal FromToken(string token); public static string? TokenOf(ClaimsPrincipal principal); }
public static class NetworkKey { public static string Of(IPAddress? address); }
// Juker.Infrastructure.Security
public static class SessionToken { public static string Create(); public static byte[] Hash(string token); }
public sealed record AttemptRule(string Name, int Limit, TimeSpan Window);
public interface IAttemptLimiter { bool TryReserve(AttemptRule rule, string key); void Release(AttemptRule rule, string key); }
// Juker.TestKit.Access
public static HttpClient UseSession(this HttpClient client, string policy, string token);
public static HttpClient FromSite(this HttpClient client, string? secFetchSite, string? origin);
public static IServiceCollection AddAccessProbes(this IServiceCollection services);
// Uso: a rota declara .RequireAuthorization(AccessPolicies.Staff). Abaixo, http é o HttpContext e session é o que o módulo devolveu ao entrar
await http.SignInAsync(AccessPolicies.Staff, AccessSession.FromToken(session.Token), new() { ExpiresUtc = session.ExpiresAt });
var staff = http.Features.GetRequiredFeature<StaffIdentity>();                 // rota com política
var entrada = await http.AuthenticateAsync(AccessPolicies.Guest);              // página anônima; se entrada.Succeeded, a identidade também está em Features
await accounts.SignOutAsync(AccessSession.TokenOf(http.User)!, cancellationToken); await http.SignOutAsync(AccessPolicies.Staff);
```

- **Peças:** `Create` dá 32 bytes aleatórios em base64url (43 caracteres). `Hash` é o SHA-256 do texto em UTF-8. `TokenOf` devolve `null` para quem não entrou. `NetworkKey`: IPv4 inteiro; IPv6, os 64 primeiros bits (`2001:db8:1:2::/64`); IPv4 mapeado em IPv6 vira IPv4; sem endereço, `unknown`. `UseSession` usa o nome de cookie do endereço em `BaseAddress`, e repetir a mesma política troca o código. Em `FromSite`, `null` tira o cabeçalho. Os dois devolvem o mesmo cliente.
- **Limitador:** um só para o host (singleton registrado em `AddJukerSecurity()`), na memória, com `TimeProvider` e janela deslizante: cada reserva vale por `Window` a partir da chegada. `TryReserve` confere e conta numa operação só; recusa não conta. `Release` devolve a reserva mais nova da chave e, sem reserva, não faz nada. Regras com `Name` diferente não se misturam; por isso o `Name` é único no Juker inteiro, e o da regra daqui é `guest-requests`. Cada regra guarda até 10.000 chaves; a seguinte tira a que está há mais tempo sem reservar.

**Sessões e cookies.** Todo cookie tem `HttpOnly`, `SameSite=Lax`, `Path=/` e `Expires` igual a `ExpiresUtc`, sem `Domain`. Em HTTPS tem também `Secure`. Em HTTP fora de `localhost` o cookie não é lido nem gravado, e a tentativa de gravar deixa um aviso no log.

| Política | Cookie em HTTPS | Cookie em `http://localhost` | Quem diz de quem é | Identidade em `HttpContext.Features` |
|---|---|---|---|---|
| `Guest` | `__Host-juker-cliente` | `juker-cliente` | `ISessionsModule.FindSessionAsync` | `GuestIdentity` |
| `Staff` | `__Host-juker-equipe` | `juker-equipe` | `IStaffAccounts.FindSessionAsync` | `StaffIdentity` |
| `Tv` | `__Host-juker-tv` | `juker-tv` | `IPlaybackModule.FindTvAsync` | `TvIdentity` |

Em `/b/{slug}/**`, a sessão `Guest` só vale se o bar dela é o do `slug` (`IVenuesModule.FindBySlugAsync`). Outro bar, ou bar que não existe, vale como não ter entrado. Em página anônima, `http.User` fica vazio, e quem lê a sessão é `AuthenticateAsync`: sem cookie ou com sessão de outro bar, o resultado é `None`; com código que não vale mais (encerrado, vencido ou inventado), é `Failure`, e a tela sabe que a entrada acabou. Para encerrar ali uma sessão que vale, o código vem de `TokenOf(entrada.Principal!)`.

**Rotas com política e rotas anônimas.** A lista de anônimas é fechada: rota anônima fora dela reprova no teste. Rota sem declaração responde 401 em qualquer endereço, mesmo para quem tem sessão. Endereço sem rota responde 404, e método que a rota não aceita, 405. No `Location`, o `{slug}` vai com `Uri.EscapeDataString`: ele chega decodificado, e o Kestrel recusa letra com acento em cabeçalho.

| Endereço | Acesso | Sem acesso |
|---|---|---|
| `/b/{slug}/**` | `Guest` | 303 para `/b/{slug}` |
| `/admin` e `/admin/**` | `Staff` | 303 para `/admin/entrar` |
| `/api/v1/tv/**` | `Tv` | 401 `UNAUTHENTICATED` |
| `/b/{slug}`, `/tv`, `/tv/entrar` e `/admin/entrar` | anônima: entrada do cliente, da TV e da equipe | — |
| `/`, `/privacidade`, `/erro` e arquivos estáticos (`StaticAssetDescriptor` nos metadados) | anônima: páginas públicas, CSS, JavaScript, fontes e ícone | — |
| `/health/**`, `/_diag/**` e `/_test/**` | anônima: saúde, diagnóstico e testes, já limitados pela SPEC-0033 | — |

**Regra de origem.** Vale em todas as rotas. "Endereço do site" é `Juker:PublicUrl` ou, sem a chave, o esquema, o host e a porta da requisição.

| Método | `Sec-Fetch-Site` | `Origin` | Resultado |
|---|---|---|---|
| GET, HEAD, OPTIONS | qualquer | qualquer | passa |
| outro | `same-origin` ou `none` | qualquer | passa |
| outro | outro valor, como `cross-site` e `same-site` | qualquer | 403 `CROSS_SITE` |
| outro | ausente | igual ao endereço do site | passa |
| outro | ausente | diferente, inclusive `null` | 403 `CROSS_SITE` |
| outro | ausente | ausente (não é navegador) | passa |

**Recusas.** A requisição recusada pode ser reexecutada para desenhar a página de erro (`IStatusCodeReExecuteFeature` ou `IExceptionHandlerFeature` presente). Nessa segunda passada, tamanho e origem não recusam.

| Status e `code` | Quando | Texto |
|---|---|---|
| 401 `UNAUTHENTICATED` | sem acesso | "Entre de novo para continuar." |
| 403 `CROSS_SITE` | regra de origem | "Não deu para fazer isso a partir de outro site." |
| 413 `BODY_TOO_LARGE` | `Content-Length` acima de 64 KB (65.536 bytes), sem chegar à rota. O Kestrel recebe o mesmo limite, para corpo sem tamanho declarado | "Esse envio é grande demais." |
| 429 `RATE_LIMITED` | acima de 120 requisições por minuto por sessão em rota `Guest`, pela regra `guest-requests` do `IAttemptLimiter`, com o hash do código como chave | "Muitos toques em pouco tempo. Espere um minuto e tente de novo." |

**Cabeçalhos,** uma vez só em toda resposta, arquivo estático incluído, seja qual for o status, também na resposta reexecutada. Vale o endereço pedido, e não o da página de erro desenhada no lugar dele.

| Cabeçalho | Valor | Em `/tv` e `/tv/**`, no fim do valor |
|---|---|---|
| `Content-Security-Policy` | `default-src 'self'; img-src 'self' https://i.ytimg.com; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'` | `; script-src 'self' https://www.youtube.com https://s.ytimg.com; frame-src https://www.youtube.com` |
| `Permissions-Policy` | `camera=(), microphone=(), geolocation=()` | `, autoplay=(self "https://www.youtube.com")` |
| `X-Content-Type-Options` | `nosniff` | — |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | — |
| `Strict-Transport-Security` | `max-age=2592000`, só em HTTPS, fora de `Development` e fora de `localhost` | — |

**Configuração.** Valor vazio vale como ausente. Valor inválido ou, em `Production`, `Juker:PublicUrl` ausente: o host não sobe e mostra o texto.

| Chave | Valor | Ausente | Inválida |
|---|---|---|---|
| `Juker:PublicUrl` | `https://` e o host, com porta opcional, como `https://juker.test` | "Falta a configuração Juker:PublicUrl." | "A configuração Juker:PublicUrl precisa ser um endereço https:// sem caminho nem barra no fim." |
| `Juker:TrustedProxies` | redes separadas por vírgula, como `172.30.0.0/24,fd00:6a75::/64`. Só conexão vinda delas pode informar `X-Forwarded-For`, `-Proto` e `-Host`, e só o último valor de cada um conta (`ForwardLimit = 1`) | os três cabeçalhos são ignorados | "A configuração Juker:TrustedProxies tem uma rede inválida: 172.30.0.0/99." |

**Rotas de prova.** Ficam no TestKit, nunca no produto. `AddAccessProbes()` põe um `IStartupFilter` que chama `next(app)` e depois `app.UseEndpoints(…)`, e assim elas passam por todos os middlewares do `Program.cs`. A SPEC-0007 também as usa. Respostas em JSON:

```text
GET, POST  /b/{slug}/_prova, /admin/_prova, /api/v1/tv/_prova  políticas Guest, Staff e Tv → 200 { "venue": "<id do bar>" }, lido da identidade
PUT        /admin                                              política Staff → o mesmo que as de cima; PUT, para não disputar o GET da SPEC-0023
GET        /b/{slug}/_prova/entrou                             anônima → 200 { "venue": "<id do bar>", "result": "succeeded" }; sem entrada, null e "none" ou "failure"
qualquer   /_prova/conexao                                     anônima → { "network": "203.0.113.9", "scheme": "https", "host": "juker.test" }, sem mexer no status
POST       /_prova/entrar, /_prova/sair                        anônima, { "policy": "Guest", "token": "abc" } → 204, depois de SignInAsync por 1 hora ou de SignOutAsync
GET        /_prova/sem-declaracao                              sem política nem AllowAnonymous → nunca chega a responder
```

**Design:** N/A — sem interface. **Arquivos/módulos afetados:** ver `touches`. `NetworkKey` fica no `Juker.SharedKernel` porque as telas o usam e a regra ARQ-05 não as deixa ver o `Juker.Infrastructure`. O snapshot `Juker.SharedKernel.approved.txt` ganha os três tipos. O `Juker.BuildingBlocks.UnitTests.csproj` ganha `CsCheck` e `Microsoft.Extensions.TimeProvider.Testing`. O `docs/testing.md` fica com a SPEC-0007, para esta spec poder andar junto com a SPEC-0034.

**Liberdade de implementação:** nomes internos, middlewares, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Rotas abertas continuam abertas | saúde e diagnóstico, sem sessão | 200, como hoje | CH-01 |
| Código de sessão | 1.000 códigos; texto `abc` | 43 caracteres, sem repetir; hash conhecido; o código volta por `TokenOf` | UT-01 |
| Chave de rede | tabela do UT-02 | a mesma chave para a mesma rede | UT-02 |
| Limite de tentativas | 5 em 10 min; 6ª às 12:09:59 e às 12:10:00; 500 ao mesmo tempo | recusa; aceita; só 5 passam | UT-03, UT-04 |
| Rota com sessão | sessão válida em cada política, também em `/admin` | 200, com o bar da identidade | IT-01 |
| Rota sem sessão | nenhum cookie; `slug` com acento | 303 `/b/rock`; 303 `/admin/entrar`, também em `/admin`; 401 `UNAUTHENTICATED`; 303 `/b/jo%C3%A3o` | IT-01, IT-03 |
| Sessão que não vale | encerrada; código inventado; código de outro acesso; módulo não registrado | igual a sem sessão | IT-02 |
| Outro bar | sessão do `rock` em `/b/samba/**` e em bar que não existe | 303 para a entrada daquele endereço | IT-03 |
| Sessão lida em página anônima | sessão válida; sem cookie ou de outro bar; código que não vale mais | a identidade; `None`; `Failure` | IT-03 |
| Endereço que não abre | `/nada` e `/api/nada`; DELETE em `/admin/_prova`; rota sem declaração, com e sem sessão | 404; 405; 401 | IT-04 |
| Todas as rotas declaradas | varredura em `Testing` e em `E2E` | política da tabela ou anônima da lista | IT-04 |
| Origem | linhas "passa" da tabela; linhas 403, com e sem sessão | a rota responde; 403 `CROSS_SITE` e, reexecutada, continua 403 e chega com corpo | IT-05 |
| Entrar e sair | os três acessos em HTTPS e em `http://localhost`; em `http://juker.test` | cookie com o nome e os atributos da tabela e, ao sair, vazio e vencido; nada é lido nem gravado, com aviso no log | IT-06 |
| Cabeçalhos | respostas 200, 303, 401, 403, 404 e 413; uma 403 e uma 404 de `/tv/**` reexecutadas; `/tv`, `/tv/entrar` e `/tvx` | os valores da tabela, letra por letra, uma vez cada | IT-07 |
| Proxy | conexão da rede configurada; de outra rede; chave ausente | vale o que ele informa; ignorado; ignorado | IT-08 |
| Tamanho do corpo | 65.536 e 65.537 bytes | 200; 413 `BODY_TOO_LARGE` | IT-09 |
| Ritmo por sessão | 121 requisições no mesmo minuto | a 121ª dá 429; outra sessão segue; 1 min depois volta | IT-10 |
| Configuração faltando ou inválida | casos da tabela de configuração | o host não sobe e mostra o texto | IT-11 |
| Log sem segredo | entrar, usar e ser recusado | nenhum código, cookie ou endereço de rede; a recusa de origem deixa um aviso | IT-12 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | abrir `/admin/_prova` direto, sem entrar | 303 `/admin/entrar`, sem dado do bar; com a sessão da equipe, 200 | `v5.0.0-8.2.1` | IT-01 |
| AB-02 | acesso | pôr o código de cliente no cookie da equipe | 303 `/admin/entrar`; na rota do cliente ele segue valendo | `v5.0.0-8.2.1` | IT-02 |
| AB-03 | acesso | trocar o `slug` do endereço pelo de outro bar | 303 `/b/samba`, sem dado do `samba`; em `/b/rock`, 200 | `v5.0.0-8.2.2` | IT-03 |
| AB-04 | acesso | usar de novo o cookie guardado depois de sair | igual a sem sessão; antes de sair, 200 | `v5.0.0-7.4.1` | IT-02 |
| AB-05 | acesso | outro site envia um formulário para `/admin/_prova` no navegador da equipe | 403, sem chegar à rota; o mesmo POST do próprio site, 200 | regra do produto | IT-05 |
| AB-06 | acesso | forjar `X-Forwarded-For` para ganhar tentativas novas | a chave de rede continua a da conexão; vindo do proxy configurado, vale o endereço real | regra do produto | IT-08 |
| AB-07 | acesso | mandar 500 tentativas ao mesmo tempo para furar o limite | 5 passam; as outras são recusadas | `v5.0.0-6.3.1` | UT-04 |
| AB-08 | acesso | deixar uma aba em laço pedindo páginas | 429 a partir da 121ª no minuto; as outras sessões seguem com 200 | `v5.0.0-2.4.1` | IT-10 |
| AB-09 | dados-usuario | ler o cookie por script ou numa conexão sem HTTPS | `HttpOnly`, `Secure`, `SameSite=Lax` e `__Host-`; o navegador ainda o manda ao próprio site | `v5.0.0-3.3.1` | IT-06 |
| AB-10 | dados-usuario | procurar código de sessão ou endereço de rede no log | nada aparece; o aviso da recusa está lá | regra do produto | IT-12 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | em nenhuma janela há mais reservas aceitas e não devolvidas do que o limite, e abaixo dele nunca há recusa | regra do produto: o limite é o que protege o código de 4 dígitos | limites de 1 a 10, janelas de 1 a 60 s, até 200 passos entre reservar, devolver e avançar o relógio de 0 a 2 janelas | UT-05 |

## 7. Artefato B — Plano de Testes (TDD)
### 7.1 Testes de Caracterização
- **CH-01** — Dado o host em `Testing`, quando `/health/live`, `/health/ready` e `/_diag/modules` são abertos sem sessão, então respondem 200, antes e depois desta spec.

### 7.2 Testes Unitários
- **UT-01** — Dado 1.000 códigos de `SessionToken.Create()`, quando conferidos, então cada um tem 43 caracteres entre letras, números, `-` e `_`, nenhum se repete e `TokenOf(FromToken(código))` devolve o próprio código; `TokenOf` de quem não entrou devolve `null`; e `Hash("abc")` em hexadecimal é `ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad`.
- **UT-02** — Dado os endereços da tabela, quando `NetworkKey.Of` recebe cada um, então: `203.0.113.7` e `::ffff:203.0.113.7` dão `203.0.113.7`; `2001:db8:1:2:a:b:c:d` e `2001:db8:1:2::1` dão `2001:db8:1:2::/64`; `2001:db8:1:3::1` dá `2001:db8:1:3::/64`; e `null` dá `unknown`.
- **UT-03** — Dado a regra de 5 em 10 min e o relógio em 12:00:00, quando a chave `A` reserva 5 vezes e tenta a 6ª às 12:00:00, às 12:09:59 e às 12:10:00, então as duas primeiras são recusadas e a terceira passa; a chave `B` e outra regra não são afetadas; `Release` abre uma vaga e, sem reserva, não faz nada; e, com limite 1 e 10.001 chaves em sequência, sem o relógio andar, a segunda chave continua recusada e a primeira volta a passar.
- **UT-04** — Dado a regra com limite 5, quando 500 chamadas simultâneas de `TryReserve` usam a mesma chave, então exatamente 5 devolvem verdadeiro.
- **UT-05** — Dado sequências de passos geradas pelo CsCheck, quando aplicadas ao limitador e a uma lista simples de horários, então os dois respondem igual em todos os passos e INV-01 vale.

### 7.3 Testes de Integração
- **IT-01** — Dado o bar `rock` e, nos dublês, uma sessão do cliente da comanda 12, uma de "Ana" da equipe e uma da TV, quando `/b/rock/_prova`, `/admin/_prova`, PUT em `/admin` e `/api/v1/tv/_prova` são chamados com `UseSession` e depois sem sessão, então respondem 200 com o id do `rock` e, sem sessão, 303 para `/b/rock`, 303 para `/admin/entrar` nos dois da equipe e 401 com `code` `UNAUTHENTICATED`.
- **IT-02** — Dado as mesmas três sessões respondendo 200, quando cada uma é encerrada (`LeaveAsync`, `SignOutAsync` e `ConnectTvAsync` de outra TV), quando o cookie leva um código inventado, quando o cookie da equipe leva o código do cliente e quando o módulo dono sai do registro (`RemoveAll`), então a rota responde como sem sessão.
- **IT-03** — Dado os bares `rock` e `samba` e uma sessão de cliente no `rock`, quando ela é usada em `/b/samba/_prova`, `/b/nao-existe/_prova` e `/b/rock/_prova`, então responde 303 `/b/samba`, 303 `/b/nao-existe` e 200; `/_prova/entrou` devolve o id do `rock` e `succeeded` em `/b/rock`, `null` e `none` em `/b/samba` e sem cookie, e `null` e `failure` em `/b/rock` depois de `LeaveAsync`; e, sem sessão, `/b/jo%C3%A3o/_prova` responde 303 com o texto do `Location` igual a `/b/jo%C3%A3o` (o servidor de teste não faz a conferência do Kestrel).
- **IT-04** — Dado o host em `Testing` e em `E2E`, sem as rotas de prova, quando todas as rotas do `EndpointDataSource` são percorridas, então cada uma tem a política da tabela para o endereço dela (`Staff` vale para `/admin` e para `/admin/**`) ou tem `AllowAnonymous` e está na lista de anônimas. Com as de prova, `/nada` e `/api/nada` dão 404, DELETE em `/admin/_prova` dá 405 e `/_prova/sem-declaracao` dá 401 sem sessão e com cada uma das três.
- **IT-05** — Dado `Juker:PublicUrl` igual a `https://juker.test` e a sessão de "Ana", quando um POST em `/admin/_prova` repete cada linha da tabela de origem com `FromSite`, então passa com 200 ou é recusado com 403, e a recusa é igual sem cookie; em `/api/v1/tv/_prova` ela traz `CROSS_SITE`; sem a chave, `Origin: http://localhost` passa e `Origin: https://juker.test` não; e com `UseStatusCodePagesWithReExecute("/_prova/conexao")`, posto no teste por `IStartupFilter`, a recusa continua 403 e chega com corpo, prova de que a segunda passada não foi recusada.
- **IT-06** — Dado o relógio em 2030-01-01 12:00 UTC, quando `/_prova/entrar` e `/_prova/sair` são chamados para os três acessos em `https://juker.test` e em `http://localhost`, então o `Set-Cookie` tem o nome e os atributos da tabela, vence às 13:00 e, ao sair, volta vazio e vencido; o cookie recebido abre a rota de prova; e em `http://juker.test` nenhum cookie é gravado, o que for enviado é ignorado e o log ganha um aviso.
- **IT-07** — Dado respostas 200, 303, 401, 403, 404 e 413, a 403 de `/admin/_prova` e a 404 de `/tv/nada` também reexecutadas, como no IT-05, quando os cabeçalhos são lidos, então cada um aparece uma vez e é igual ao da tabela; `/tv`, `/tv/entrar` e `/tv/nada` trazem os da TV e `/tvx` os comuns, seja qual for o status, também na resposta reexecutada; e `Strict-Transport-Security` aparece em `https://juker.test`, mas não em `http://localhost`, em `https://localhost` nem em `Development`.
- **IT-08** — Dado `Juker:TrustedProxies` igual a `172.30.0.0/24,fd00:6a75::/64` e uma requisição com `X-Forwarded-For: 1.1.1.1, 203.0.113.9`, `X-Forwarded-Proto: https` e `X-Forwarded-Host: juker.test`, quando ela chega de `172.30.0.5`, de `::ffff:172.30.0.5`, de `fd00:6a75::5` e de `198.51.100.7`, então `/_prova/conexao` devolve `203.0.113.9`, `https` e `juker.test` nas três primeiras e `198.51.100.7`, `http` e `localhost` na última; sem a chave, a conexão de `172.30.0.5` devolve `172.30.0.5`, `http` e `localhost`.
- **IT-09** — Dado a sessão da TV, quando um POST em `/api/v1/tv/_prova` leva 65.536 bytes e outro leva 65.537, com `Content-Length`, então o primeiro responde 200 e o segundo 413 com `BODY_TOO_LARGE`; e `KestrelServerOptions.Limits.MaxRequestBodySize` vale 65.536.
- **IT-10** — Dado duas sessões de cliente no `rock` e o relógio parado, quando a primeira abre `/b/rock/_prova` 121 vezes, então 120 respondem 200 e a última 429; a segunda sessão responde 200; e 60 s depois a primeira volta a responder 200.
- **IT-11** — Dado o host em `Production`, quando sobe com `Juker:PublicUrl` vazia, com `http://juker.test`, com `https://juker.test/`, com `https://juker.test/x` e com a rede `172.30.0.0/99`, então falha com a mensagem da tabela em cada caso; com `https://juker.test`, sobe e `/health/live` responde 200.
- **IT-12** — Dado um `ILoggerProvider` de teste que guarda as mensagens nos níveis do `appsettings.json`, quando um cliente vindo de `203.0.113.9` entra, usa a sessão, tenta outro bar, volta com o mesmo código depois de `LeaveAsync` e faz um POST de outro site, então nenhuma mensagem contém o código da sessão, o cabeçalho `Cookie` nem `203.0.113.9`, e há um aviso com `CROSS_SITE`, o método e o caminho.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — a jornada é provada na SPEC-0021 (TV), na SPEC-0023 (equipe) e na SPEC-0024 (cliente); aqui não há tela.

### 7.6 Outros
- N/A — sem requisito de carga; o ritmo por sessão é provado no IT-10.

**Dublês e dados de teste:** `ConfigureServices(s => { s.AddJukerFakes(); s.AddAccessProbes(); })` no `JukerApiFactory`, com bares e sessões criados nos próprios dublês; configuração por `WithWebHostBuilder(b => b.UseSetting(…))`. O IT-11 usa o `HostEnvironmentFactory`, que em `Production` já traz as chaves das outras specs, e troca só as duas daqui. O cliente HTTP usa `BaseAddress` `https://juker.test` ou `http://localhost`, com `AllowAutoRedirect` desligado. O servidor de teste não tem endereço de rede: para IT-08 e IT-12, `factory.Server.SendAsync` preenche `Connection.RemoteIpAddress`.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** subir em `Production` passa a exigir `Juker:PublicUrl`; rota nova sem declaração responde 401.
- **Observabilidade:** aviso no log para recusa de origem (método, caminho, `Origin` recebido e endereço do site) e para cookie não gravado por falta de HTTPS. São os dois sinais de proxy ou endereço mal configurado.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: peças dos módulos**
- [x] CH-01 passando antes de qualquer mudança; Red: UT-01 a UT-05, com a tag `SPEC-0009:<ID>`, falhando porque os tipos não existem
- [x] Green: `AccessPolicies`, `AccessSession`, `NetworkKey`, `SessionToken` e o limitador; snapshot do `Juker.SharedKernel` atualizado
- [x] Refactor e validação (G2/G3)

**Fase 2: sessões e negar por padrão**
- [x] Red: IT-01, IT-02, IT-03, IT-04 e IT-06, com `UseSession` e as rotas de prova, falhando porque nada é negado
- [x] Green: três esquemas, políticas, `FallbackPolicy` e o handler de resultado
- [x] Refactor e validação (G2/G3)

**Fase 3: origem, cabeçalhos, proxy, limites e configuração**
- [x] Red: IT-05, IT-07, IT-08, IT-09, IT-10, IT-11 e IT-12, com `FromSite`, falhando pelo motivo certo
- [x] Green: os middlewares na ordem da seção 6 e a leitura da configuração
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 10/14: unit_venues exit 0 (verde: duration: 480ms); unit_sessions exit 0 (verde: duration: 310ms); unit_catalog exit 0 (verde: duration: 308ms); unit_queue exit 0 (verde: duration: 312ms); unit_playback exit 0 (verde: duration: 302ms); unit_kit exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 35s 700ms); arquitetura exit 0 (verde: duration: 1s 696ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — d950b2d | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:07.96); suítes afetadas 11/14: unit_venues exit 0 (duration: 517ms); unit_sessions exit 0 (duration: 304ms); unit_catalog exit 0 (duration: 301ms); unit_queue exit 0 (duration: 304ms); unit_playback exit 0 (duration: 299ms); unit_kit exit 0 (duration: 1s 029ms); it_produto exit 0 (duration: 5s 475ms); harness exit 0 (duration: 1m 31s 304ms); e2e exit 0 (duration: 26s 322ms); arquitetura exit 0 (duration: 1s 618ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — 9d94e36 | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 1s 572ms) — 9d94e36 | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 9d94e36 (0 blocker, 0 major, 6 minors) — 9d94e36 | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:07.26); test exit 0 (duration: 1m 59s 567ms); test_integration exit 0 (duration: 1m 49s 538ms); test_e2e exit 0 (duration: 23s 168ms); arch_test exit 0 (duration: 1s 723ms); security_scan exit 0 ([90m5:35AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 5e2bb29 | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — aa1323d (árvore suja) | 2026-12-25 |

### Histórico de reprovações
- G2 FAIL 2026-12-25 — build exit 0 (Time Elapsed 00:00:07.75); suítes afetadas 11/14: unit_venues exit 0 (duration: 465ms); unit_sessions exit 0 (duration: 328ms); unit_catalog exit 0 (duration: 305ms); unit_queue exit 0 (duration: 310ms); unit_playback exit 0 (duration: 293ms); unit_kit exit 0 (duration: 1s 025ms); it_produto exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (duration: 1m 32s 652ms); e2e exit 0 (duration: 26s 380ms); arquitetura exit 0 (duration: 1s 664ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — f4634eb
- G2 FAIL 2026-12-25 — build exit 0 (Time Elapsed 00:00:08.92); suítes afetadas 11/14: unit_venues exit 0 (duration: 512ms); unit_sessions exit 0 (duration: 330ms); unit_catalog exit 0 (duration: 316ms); unit_queue exit 0 (duration: 324ms); unit_playback exit 0 (duration: 319ms); unit_kit exit 0 (duration: 1s 180ms); it_produto exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (duration: 1m 36s 007ms); e2e exit 0 (duration: 27s 279ms); arquitetura exit 0 (duration: 1s 665ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — 4b4d08a
- G2 PASS 2026-12-25 — depois de 2 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T06:42:58Z | ci | minor | teste-de-tempo-com-carga | OutboxLatencyTests (p95 < 1 s) falhou no G2 com 1,46 s porque mede relógio real enquanto as outras classes rodam em paralelo; TemplateDatabaseTests tem o mesmo risco |  |  |  |
| ACH-02 | 2026-12-25T07:23:59Z | ci | minor | teste-instavel | O G2 falhou em it_produto no commit 4b4d08a às 03:59 sem a ferramenta guardar qual teste; não se repetiu em 21 rodadas nem no G2 seguinte. Causa desconhecida; a saída das suítes agora fica guardada |  |  |  |
| ACH-03 | 2026-12-25T07:38:03Z | review | minor | teste-instavel | OutboxRetryTests.cs:73-91: com a máquina carregada, o relógio falso anda demais entre a falha e o cálculo do NextAttemptAt; reproduzido 1 vez em 12 com 2 CPUs; suspeito mais forte do ACH-02 | teste:tests/Juker.IntegrationTests/BuildingBlocks/OutboxRetryTests.cs | 0794422: com pausa forçada de 200 ms, o teste antigo falhou em 5 de 9 rodadas e o novo em 0 de 9 (manual) | 2027-06-23 |
| ACH-04 | 2026-12-25T07:38:03Z | review | minor | comportamento-sem-teste | TrustedProxies.cs:37-39: conexão sem endereço e cabeçalho relido na reexecução não têm teste | teste:tests/Juker.IntegrationTests/Security/TrustedProxyTests.cs | 6cbcdaf: sem cada condição do código, só o caso esperado falha (manual) | 2027-06-23 |
| ACH-05 | 2026-12-25T07:38:03Z | review | minor | excecao-ao-contrato | SecurityExtensions.cs:25-29: em E2E a opção de proxy do ASP.NET continua valendo, por causa de um teste da SPEC-0033; aceito, porque E2E não sobe com endereço público |  |  |  |
| ACH-06 | 2026-12-25T07:38:03Z | review | minor | cabecalhos-ausentes | Program.cs:46-49: o 404 da trava de /_test/** sai sem os cabeçalhos de segurança; aceito, só existe em E2E |  |  |  |
| ACH-07 | 2026-12-25T07:38:04Z | review | minor | data-protection | SecurityExtensions.cs:57: AddAuthentication registra o Data Protection, que usa ~/.aspnet; conferir no pacote da SPEC-0035 |  |  |  |
| ACH-08 | 2026-12-25T07:38:04Z | review | minor | tempo-real-em-teste | ProgramSlotsTests.cs:52-61 (1 s) e Rendezvous.cs:6 (15 s) têm prazo de relógio real; suspeitos fracos |  |  |  |
| ACH-09 | 2026-12-25T08:15:09Z | review | minor | teste-instavel | OutboxOptInTests.cs:50: o teste drena a outbox enquanto o dispatcher ainda grava a mesma mensagem e dá 23505 em pk_inbox_messages; 2 falhas em 30 suítes; candidato à falha do ACH-02 | teste:tests/Juker.IntegrationTests/BuildingBlocks/OutboxOptInTests.cs | 9d94e36: com pausa forçada de 300 ms, o teste antigo falhou 5 de 5 e o novo passou 5 de 5 (manual) | 2027-06-23 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Toda rota do Juker declara quem pode abri-la, e a que não declara não abre para ninguém. Cliente, equipe e TV têm sessões separadas, em cookies com código aleatório, conferidas a cada pedido e presas ao bar. Pedido que muda algo só passa se vier do próprio site. Há limite de tamanho e de ritmo, limitador de tentativas para as próximas specs, cabeçalhos de segurança em toda resposta e só o proxy configurado pode informar o endereço real.

### Como foi feito
Testes em `7ebd2ee`, `cb9314f` (esqueleto), `d950b2d`, `0dafda2` e `6cbcdaf`; código em `d9065c4`, `a613cfc` e `f4634eb`.

- Um handler de autenticação atende os três acessos e pergunta ao módulo dono; módulo ausente vale como sem sessão.
- `ASPNETCORE_FORWARDEDHEADERS_ENABLED` deixou de valer fora do E2E: com ela, qualquer um escolheria a própria chave de rede. Em E2E ela continua, por causa de um teste da SPEC-0033; esse ambiente não sobe com endereço público.
- O `touches` ganhou cinco arquivos de teste. O G2 reprovou duas vezes por testes antigos instáveis: `OutboxLatencyTests` e `TemplateDatabaseTests` passaram a rodar sozinhos (`4b4d08a`), e `OutboxRetryTests` (`0794422`) e `OutboxOptInTests` (`9d94e36`) tiveram a causa corrigida. Não há registro de qual teste falhou na segunda reprovação.
- A primeira rodada do G5 não chegou a um veredito: o sistema a encerrou por falta de memória na máquina. A segunda, no mesmo commit, passou.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | Respondem 200, antes e depois desta spec | PASS | `OpenRoutesTests.cs`; CI 51756358441 do PR 27 |
| UT-01 | Cada um tem 43 caracteres entre letras, números, `-` e `_`, nenhum se repete e `TokenOf(FromToken(código))` devolve o próprio código; `TokenOf` de quem não entrou… | PASS | `SessionTokenTests.cs`; CI 51756358441 do PR 27 |
| UT-02 | Dado os endereços da tabela, quando `NetworkKey.Of` recebe cada um, então: `203.0.113.7` e `::ffff:203.0.113.7` dão `203.0.113.7`; `2001:db8:1:2:a:b:c:d` e… | PASS | `NetworkKeyTests.cs`; CI 51756358441 do PR 27 |
| UT-03 | As duas primeiras são recusadas e a terceira passa; a chave `B` e outra regra não são afetadas; `Release` abre uma vaga e, sem reserva, não faz nada; e, com limite 1… | PASS | `AttemptLimiterTests.cs`; CI 51756358441 do PR 27 |
| UT-04 | Exatamente 5 devolvem verdadeiro | PASS | `AttemptLimiterTests.cs`; CI 51756358441 do PR 27 |
| UT-05 | Os dois respondem igual em todos os passos e INV-01 vale | PASS | `AttemptLimiterPropertyTests.cs`; CI 51756358441 do PR 27 |
| IT-01 | Respondem 200 com o id do `rock` e, sem sessão, 303 para `/b/rock`, 303 para `/admin/entrar` nos dois da equipe e 401 com `code` `UNAUTHENTICATED` | PASS | `SessionAccessTests.cs`; CI 51756358441 do PR 27 |
| IT-02 | A rota responde como sem sessão | PASS | `SessionAccessTests.cs`; CI 51756358441 do PR 27 |
| IT-03 | Responde 303 `/b/samba`, 303 `/b/nao-existe` e 200; `/_prova/entrou` devolve o id do `rock` e `succeeded` em `/b/rock`, `null` e `none` em `/b/samba` e sem cookie, e… | PASS | `VenueIsolationTests.cs`; CI 51756358441 do PR 27 |
| IT-04 | Cada uma tem a política da tabela para o endereço dela (`Staff` vale para `/admin` e para `/admin/**`) ou tem `AllowAnonymous` e está na lista de anônimas. Com as de… | PASS | `RouteDeclarationTests.cs`; CI 51756358441 do PR 27 |
| IT-05 | Passa com 200 ou é recusado com 403, e a recusa é igual sem cookie; em `/api/v1/tv/_prova` ela traz `CROSS_SITE`; sem a chave, `Origin: http://localhost` passa e… | PASS | `RequestOriginTests.cs`; CI 51756358441 do PR 27 |
| IT-06 | O `Set-Cookie` tem o nome e os atributos da tabela, vence às 13:00 e, ao sair, volta vazio e vencido; o cookie recebido abre a rota de prova; e em `http://juker.test`… | PASS | `SessionCookieTests.cs`; CI 51756358441 do PR 27 |
| IT-07 | Cada um aparece uma vez e é igual ao da tabela; `/tv`, `/tv/entrar` e `/tv/nada` trazem os da TV e `/tvx` os comuns, seja qual for o status, também na resposta… | PASS | `SecurityHeadersTests.cs`; CI 51756358441 do PR 27 |
| IT-08 | `/_prova/conexao` devolve `203.0.113.9`, `https` e `juker.test` nas três primeiras e `198.51.100.7`, `http` e `localhost` na última; sem a chave, a conexão de… | PASS | `TrustedProxyTests.cs`; CI 51756358441 do PR 27 |
| IT-09 | O primeiro responde 200 e o segundo 413 com `BODY_TOO_LARGE`; e `KestrelServerOptions.Limits.MaxRequestBodySize` vale 65.536 | PASS | `RequestLimitsTests.cs`; CI 51756358441 do PR 27 |
| IT-10 | 120 respondem 200 e a última 429; a segunda sessão responde 200; e 60 s depois a primeira volta a responder 200 | PASS | `RequestLimitsTests.cs`; CI 51756358441 do PR 27 |
| IT-11 | Falha com a mensagem da tabela em cada caso; com `https://juker.test`, sobe e `/health/live` responde 200 | PASS | `SecuritySettingsTests.cs`; CI 51756358441 do PR 27 |
| IT-12 | Nenhuma mensagem contém o código da sessão, o cabeçalho `Cookie` nem `203.0.113.9`, e há um aviso com `CROSS_SITE`, o método e o caminho | PASS | `LogPrivacyTests.cs`; CI 51756358441 do PR 27 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — uma consulta ao módulo dono por pedido, sem cópia em memória (IT-02); limitador com no máximo 10.000 chaves por regra (UT-03) e sem furo com 500 chamadas juntas (UT-04)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Ficam registrados: o 404 das rotas de teste sai sem os cabeçalhos de segurança, só em E2E; o Data Protection do ASP.NET usa uma pasta do usuário, a conferir na SPEC-0035; e o `OutboxLatencyTests` ainda pode falhar com a máquina sobrecarregada por outros programas.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 27, com merge commit.

### Pendências
Nenhuma spec nova. Ficam registrados: o 404 das rotas de teste sai sem os cabeçalhos de segurança, só em E2E; o Data Protection do ASP.NET usa uma pasta do usuário, a conferir na SPEC-0035; e o `OutboxLatencyTests` ainda pode falhar com a máquina sobrecarregada por outros programas.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| escopo | 2026-09-30 | Verificação de cabeçalhos com securityheaders.com transferida para a SPEC-0006; conferência local com curl | CD e ambientes adiados por decisão do fundador | SPEC-0006 | thomas — autorização prévia no chat (2026-09-30: "deixar a infra de fora… optar pela recomendação"), confirmada por thomas no chat em 2026-10-13 |
| 2 | 2026-12-24 | Saem o ASP.NET Core Identity e o cookie assinado: cliente, equipe e TV usam código de sessão aleatório conferido pelo módulo dono; entram negar por padrão, regra de origem, limite de tentativas e proxy confiável; o login vai para a SPEC-0011 e a SPEC-0023 | Sair, bloquear e desconectar valem na hora, e um mecanismo só atende cliente, equipe e TV (ADR-0022) | SPEC-0007, SPEC-0011, SPEC-0013, SPEC-0020 | thomas, 2026-12-24 |
