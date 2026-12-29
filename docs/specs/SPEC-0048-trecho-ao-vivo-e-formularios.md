---
id: SPEC-0048
title: Trecho ao vivo e formulários
tier: full
type: feature
user_facing: true
security: none
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: [SPEC-0007]
consumes_contract: []
contract_version: 1
touches: ["src/Web/Juker.Web/Shared/**", "src/Web/Juker.Web/Guest/GuestLayout.razor", "src/Web/Juker.Web/Admin/AdminLayout.razor", "src/Web/Juker.Web/wwwroot/js/live.js", "src/Web/Juker.Web/wwwroot/js/page.js", "src/Web/Juker.Web/wwwroot/css/juker.css", "src/Juker.Host/Testing/**", "tests/Juker.Web.UnitTests/Shared/**", "tests/Juker.Web.UnitTests/Js/**", "tests/Juker.IntegrationTests/Web/Live/**", "tests/Juker.E2ETests/Web/**", "tests/Juker.E2ETests/Pages/Live/**", "docs/testing.md"]
adrs: [ADR-0020, ADR-0021]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:52a39fda0e2a7760e82c07eade521c920fe70ebb36964c1f79bb988e1d466c76;emendas=1
---

# SPEC-0048 — Trecho ao vivo e formulários

## 1. Visão Geral
O que muda na noite aparece sozinho na tela do cliente e no painel, sem recarregar. Quando a internet cai, a tela avisa, segura os toques e volta sem ninguém mexer. Toque duplo não manda duas vezes, e o que não tem volta pede confirmação.

## 2. Motivação & Escopo
**Motivação:** a fila anda a noite toda, e o Wi-Fi do bar cai. Se cada tela inventasse o próprio jeito de se atualizar e de avisar a queda, cada uma falharia de um modo.

**Objetivos (dentro do escopo):**
- Trecho ao vivo: um pedaço da página que se atualiza por conta própria.
- Aviso de conexão, toque único e diálogo de confirmação, iguais em toda tela.
- Página de exemplo, só no ambiente de teste, com cada componente no navegador de verdade.

**Não-objetivos (fora do escopo):**
- As telas que usam isto: SPEC-0023 (painel) e SPEC-0024 (cliente). A TV tem o próprio mecanismo: SPEC-0045 e SPEC-0021.
- Atualização empurrada pelo servidor (ADR-0021) e uso sem rede.

## 3. Dependências
- **Implementações necessárias:** SPEC-0007 (layouts, componentes, erros, arquivos estáticos e `Jint` nos testes de tela). Por ela chegam a SPEC-0009 (origem e acesso) e a SPEC-0033 (trava de `/_test/**`).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou acesso à internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. A SPEC-0007 desenha as páginas no servidor. Vale o ADR-0021: tela ao vivo é consulta periódica por HTTP comum.

**Decisão:**
- O servidor desenha o pedaço, com o mesmo componente da página, e o navegador troca o pedaço quando ele muda.
- Dois módulos de JavaScript, sem etapa de build: `live.js` (trecho) e `page.js` (formulários). O que decide fica em função pura, testada com Jint; o que mexe na página, com Playwright.

**Justificativa:** quem desenha a tela é o mesmo código que a atualiza. Rede que cai, servidor que reinicia e aba esquecida se resolvem na pergunta seguinte.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** SignalR (conexão aberta que cai com a tela do celular apagada; ADR-0021); trocar só as linhas que mudaram (mais JavaScript para o mesmo resultado).

**ADRs:** ADR-0020 e ADR-0021.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** uma pergunta por vez, e nenhuma com a aba escondida — E2E-01. `live.js` tem até 120 linhas — UT-02.
- **Segurança:** só entra na página resposta 200 da própria origem — UT-02 e E2E-01.
- **Privacidade e dados pessoais:** N/A — nada é guardado no navegador nem no servidor.
- **Disponibilidade e resiliência:** o trecho sobrevive a queda de rede e a servidor fora do ar — E2E-01.
- **Acessibilidade (UI):** WCAG 2.2 AA; o foco fica no lugar quando o trecho troca; tudo pelo teclado — E2E-01 e E2E-02.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** trecho ao vivo é uma rota que devolve só o pedaço da página; `LiveRegion` o desenha pela primeira vez, e `live.js` o mantém em dia.
`page.js` cuida de dois atributos de formulário: `data-once` (toque único) e `data-confirm` (pergunta antes).
`GuestLayout` e `AdminLayout` passam a carregar os dois arquivos; `TvLayout`, não.
Sem JavaScript, a página funciona: só não se atualiza nem pergunta.
Rota nova, só em E2E: `/_test/live`. Os textos entre aspas são finais.

**Padrão de página com trecho** (é a própria página de exemplo, em `src/Juker.Host/Testing/`). O trecho é um componente sem `@layout`.

```csharp
var live = test.MapGroup("/live").DisableAntiforgery();   // em Juker.Web o grupo já vem pronto
live.MapGet("", (LiveSample sample) => new RazorComponentResult<LiveSamplePage>(new { sample.Text }));
live.MapGet("/trecho", (LiveSample sample) => new RazorComponentResult<LiveSampleFragment>(new { sample.Text }));
live.MapPost("", IResult (HttpContext http, LiveSample sample, [FromForm] string? nome) =>
{
    if (string.IsNullOrWhiteSpace(nome)) { return new RazorComponentResult<LiveSamplePage>(new { sample.Text, Error = "Preencha o nome." }) { StatusCode = 422 }; }
    http.Response.Headers.Location = "/_test/live";
    return Results.StatusCode(StatusCodes.Status303SeeOther);
});
```

```razor
@layout GuestLayout
<PageTitle>Exemplo · Juker</PageTitle>
<h1>Exemplo</h1>
<LiveRegion Url="/_test/live/trecho" EverySeconds="4"><LiveSampleFragment Text="@Text" /></LiveRegion>
<form method="post"><Field Name="nome" Label="Nome" Error="@Error" /><Button Once="true">Enviar</Button></form>
@code { [Parameter, EditorRequired] public string Text { get; set; } = ""; [Parameter] public string? Error { get; set; } }
```

```js
// @ts-check
/** Diz se a resposta entra. Não toca na página, para o Jint testar.
 * @param {string | null} last @param {string} text @param {boolean} busy */
export function shouldSwap(last, text, busy) { return !busy && text !== last; }
if (typeof document !== 'undefined') start();
```

**`LiveRegion`** (`Shared/LiveRegion.razor`) recebe `Url`, `EverySeconds` e o conteúdo inicial. A `Url` é o endereço da página mais `/trecho`, com a mesma parte depois do `?`; caminho sem `/trecho` no fim dá erro ao desenhar.

**`live.js`**
- Pergunta a cada `EverySeconds`, uma por vez, com `fetch(url, { redirect: 'manual' })` e limite de 10 s. Aba escondida não pergunta; quando volta, pergunta na hora.
- A primeira resposta entra mesmo que pareça igual, porque o navegador reescreve o HTML inicial e não há com o que comparar. Depois, só entra a que mudou.
- Com um diálogo aberto na página, com um botão ou link do trecho apertado, ou com campo em foco ou botão `data-once` desligado dentro do trecho, nada entra: a troca fica para a próxima pergunta.
- A troca mantém a rolagem, e o foco volta para o elemento de mesmo `id`: todo botão ou link dentro de um trecho tem `id` fixo.
- Redirecionamento ou 401: abre a página do trecho (a `Url` sem `/trecho`) por GET. `location.reload()` não serve: em página que veio de formulário, o navegador pergunta se quer reenviar.
- Outro status, rede fora ou demora é falha, e o corpo é jogado fora: a página de erro do Caddy, com 502, nunca entra no trecho. Na segunda seguida aparece "Sem conexão. Tentando de novo…", preso no alto da tela; a primeira resposta boa tira. O texto já vem no HTML, escondido, num `role="status"` fora do que é trocado.

**`page.js`.** Escuta no `document`, porque o trecho troca os botões.
- `data-once`: desliga o botão logo depois de o envio começar (antes disso, o nome dele não iria no formulário) e religa em 10 s ou no evento `pageshow`. Até religar, outro envio do mesmo formulário é barrado.
- `<form data-confirm="{id}">`: o envio abre o `Dialog` com esse `id`, que fica fora do formulário. O botão de confirmar envia; "Cancelar" e Esc não. O foco começa em "Cancelar", e nos primeiros 500 ms a pergunta não aceita resposta: é o resto do toque duplo que a abriu. Sem JavaScript, ou em iPhone anterior ao iOS 16, o botão envia direto.
- Os dois juntos: abrir o diálogo não é envio. O botão só desliga quando a pessoa confirma, e cancelar deixa tudo como estava.
- Com "Sem conexão. Tentando de novo…" à vista, nenhum formulário sai, nem pelo diálogo: o botão continua ligado e o aviso fica. Sem isso, o navegador trocaria a tela pela página de erro dele, que não volta sozinha. Em página sem trecho ao vivo, nada muda.

**Página de exemplo,** só em E2E: a página, o trecho e o formulário acima, mais cada componente da SPEC-0007 em cada `Kind`, com `/favicon.svg` no lugar da miniatura. O trecho traz também um campo, um botão com `id` e um formulário com o diálogo "Tirar “{texto}” da lista?", que confirma com "Tirar" e envia `nome` escondido; o botão desse formulário usa `Once`. `POST /_test/live/estado` com `{ "text": "B", "status": 200 }` escolhe o que o trecho responde dali em diante; `status` pode ser 200, 303 (com `Location: /`), 401, 500 ou 502 (os dois últimos com uma página HTML no corpo).

**Design:** o aviso de conexão usa o visual do `Notice` de aviso, preso no alto, sem cobrir o título. Nenhum token novo.

**Arquivos/módulos afetados:** ver `touches`. `docs/testing.md` ganha os testes com Jint, o `page.Clock` e `/_test/live`.

**Liberdade de implementação:** nomes internos, classes de CSS, funções do JavaScript, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Trecho desenhado | `Url` com `/trecho`, com `?` e sem `/trecho` | conteúdo e aviso escondido; erro ao desenhar | UT-01 |
| Página e trecho no servidor | `/_test/live`, o trecho e o envio com e sem nome | página inteira com os dois scripts; só o pedaço; 303 e 422 | IT-01 |
| Trecho mudou, ou não | resposta igual; diferente; diferente com a pessoa mexendo | nada; troca com rolagem e foco no lugar; troca só quando ela termina | UT-02, E2E-01 |
| Conexão caiu e voltou | 1 falha; 2 seguidas; resposta boa | nada; aviso; aviso some | UT-02, E2E-01 |
| Servidor reiniciando | 502 com página HTML | conta como falha; nada dela entra | UT-02, E2E-01 |
| Envio sem conexão | aviso à vista e toque em "Enviar" ou em "Tirar" | a página fica onde está, com o botão ligado | E2E-01 |
| Acesso acabou | trecho responde 303 ou 401 | a página abre de novo por GET | UT-02, E2E-01 |
| Aba escondida | esconder e voltar | não pergunta; pergunta na hora | E2E-01 |
| Formulário | nome vazio; nome preenchido; toque duplo | 422 com "Preencha o nome."; 303; um envio só, e o botão religa | IT-01, E2E-02 |
| Confirmação | "Tirar"; "Cancelar"; Esc; sem JavaScript | envia; não envia e o botão segue ligado; igual; envia direto | E2E-02 |
| Fora do ambiente de teste | `/_test/live` em `Testing`, `Staging` e `Production` | 404 | IT-01 |

### 6.2 Casos de Abuso
N/A — `security: none`: nenhuma rota nova existe fora do ambiente de teste. Acesso, origem e limite são da SPEC-0009.

### 6.3 Propriedades
Nenhuma — a decisão do trecho é uma tabela curta, coberta inteira pelo UT-02.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — nenhuma página do Juker tem JavaScript ainda.

### 7.2 Testes Unitários
- **UT-01** — Dado `LiveRegion` com um conteúdo, quando desenhado com `/x/trecho` e com `/x/trecho?novo=1`, então traz o conteúdo, o endereço, o intervalo e "Sem conexão. Tentando de novo…" escondido num `role="status"` fora do que é trocado; com `/x` e com `/x?y=/trecho`, dá erro.
- **UT-02** — Dado `live.js` importado pelo Jint, quando as funções que decidem recebem a tabela de casos (primeira resposta; igual; diferente; diferente com a pessoa mexendo e depois livre; uma falha; duas seguidas, a segunda um 502 com HTML; falha, resposta boa e falha; redirecionamento), então o resultado é, na ordem: troca; nada; troca; nada e depois troca; nada; aviso; nada; abrir a página. O arquivo tem até 120 linhas.

### 7.3 Testes de Integração
- **IT-01** — Dado o host em memória no ambiente `E2E`, quando `/_test/live` é pedida, então vem a página inteira, com o trecho dentro e os endereços de `live.js` e `page.js`, que respondem 200 com o conteúdo do repositório; `/_test/live/trecho` traz só o pedaço, sem `<html>`; o envio com `nome` vazio responde 422 com "Preencha o nome.", e com "Ana", 303 para `/_test/live`; depois de gravar o estado 502, o trecho responde 502. Em `Testing`, `Staging` e `Production`, a página, o trecho e o estado respondem 404.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado `/_test/live` aberta, com o texto "A" e o relógio do navegador parado, quando o estado vira "B" e passam 4 s, então "B" aparece sem recarregar, com a rolagem e o foco no lugar; um texto novo só entra depois de fechar o diálogo, depois de sair do campo e, com a aba escondida, na hora em que ela volta; uma resposta 502 com HTML não muda nada, a pergunta seguinte, sem rede, mostra "Sem conexão. Tentando de novo…", e aí nem "Enviar" nem "Tirar" saem da página; a primeira resposta boa tira o aviso; uma pergunta parada por 10 s também conta como falha; e, na página que voltou com "Preencha o nome.", o trecho em 303 e em 401 abre `/_test/live` por GET, sem esse erro.
- **E2E-02** — Dado `/_test/live` em 390×844, quando o formulário vai vazio, então volta com "Preencha o nome." ligado ao campo; com "Ana" e toque duplo, sai um POST só, o botão fica desligado e religa em 10 s e no `pageshow`; "Cancelar" e Esc não enviam e deixam o botão ligado, "Tirar" envia, e sem JavaScript o botão envia direto; todo botão, link e campo visível tem 44×44 px ou mais, todo texto tem 14 px ou mais, imagem e ícone de `SongRow` medem 96×54, e o axe não acha violação com o diálogo fechado e aberto.

### 7.6 Outros
- N/A — o peso das páginas é medido no pacote, na SPEC-0036.

**Dublês e dados de teste:** `AddJukerFakes()` no host em memória, criado pelo `HostEnvironmentFactory` com o ambiente pedido. Os testes com Jint ficam em `tests/Juker.Web.UnitTests/Js`. Os E2E rodam em Chromium. `page.Clock` controla o tempo (por isso o limite de 10 s usa `setTimeout` com `AbortController`, e não `AbortSignal.timeout`), `Context.SetOfflineAsync` tira a rede, e a aba escondida é `document.hidden` trocado por script com o evento `visibilitychange`. O POST do toque duplo é respondido com 204 pelo `RouteAsync`, para a página não sair do lugar: com a navegação presa à espera da resposta, o Playwright não consegue mais ler a página. O teste espera esse POST chegar e só então anda o relógio, porque, com ele parado, nem `setTimeout(0)` dispara. A página sem JavaScript vem de `page.Context.Browser.NewContextAsync`, com `JavaScriptEnabled` desligado. O estado de `/_test/live` é um só: cada teste começa gravando o dele.

**Ambiente de execução:** local com Docker (AppHost e Playwright) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; nenhuma tela usa o trecho até a SPEC-0023 e a SPEC-0024.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** `GuestLayout` e `AdminLayout` passam a carregar dois scripts pequenos.
- **Observabilidade:** N/A — cada pergunta é um pedido HTTP comum, já contado pelo host.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: trecho e página de exemplo**
- [x] Red: UT-01, UT-02 e IT-01 com a tag `SPEC-0048:<ID>`, falhando porque `LiveRegion`, `live.js` e `/_test/live` não existem
- [x] Green: `LiveRegion`, funções que decidem no `live.js`, os scripts nos dois layouts e a página de exemplo
- [x] Refactor e validação (G2/G3)

**Fase 2: no navegador**
- [x] Red: E2E-01 e E2E-02 com a tag `SPEC-0048:<ID>`, falhando porque nada se atualiza nem pergunta
- [x] Green: o resto do `live.js`, `page.js` e `docs/testing.md`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 5/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 306ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 12 aviso(s)) — abacb45 | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:41.97); suítes afetadas 5/14: web exit 0 (duration: 11s 361ms); it_produto exit 0 (duration: 5s 340ms); e2e exit 0 (duration: 36s 865ms); arquitetura exit 0 (duration: 3s 618ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 13 aviso(s)); lint exit 0 () — fc432df | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 402ms) — fc432df | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em fc432df (ACH-01, 02, 05 e 06 fechados; ACH-03 e 04 aceitos; 1 minor novo, ACH-07) — fc432df | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:47.99); test exit 0 (duration: 5m 05s 495ms); test_integration exit 0 (duration: 4m 56s 711ms); test_e2e exit 0 (duration: 36s 572ms); arch_test exit 0 (duration: 3s 083ms); security_scan exit 0 ([90m5:04AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 9cccf7a | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 5c4fd1f (árvore suja) | 2026-12-26 |

### Histórico de reprovações
- G4 FAIL 2026-12-26 — o mesmo gesto que abre a pergunta também a confirma (ACH-02), e iPhone sem requestSubmit ou showModal não envia ou envia sem perguntar (ACH-01) — aab1848
- G4 PASS 2026-12-26 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T07:25:14Z | review | major | navegador-antigo | page.js:62: iPhone sem requestSubmit (antes do iOS 16) ou sem showModal (antes do 15.4): Tirar não envia, e o toque seguinte envia sem perguntar | teste:tests/Juker.E2ETests/Web/LiveFormTests.cs | vermelho em dd1f578 (o envio não saía da página), verde em 8371060; revisor repetiu (manual) | 2027-06-24 |
| ACH-02 | 2026-12-26T07:25:14Z | review | major | confirmacao-sem-querer | page.js:60 e Dialog.razor:6: toque duplo no mesmo ponto, ou Enter duas vezes, abre a pergunta e já a confirma | teste:tests/Juker.E2ETests/Web/LiveFormTests.cs | vermelho em dd1f578 (saía o POST), verde em 8371060; revisor repetiu R2b, R3 e R21 (manual) | 2027-06-24 |
| ACH-03 | 2026-12-26T07:25:14Z | review | minor | trecho-parado | live.js:90: botão data-once que o servidor já desenhe desligado dentro do trecho impede toda troca |  |  |  |
| ACH-04 | 2026-12-26T07:25:15Z | review | minor | trecho-parado | live.js:74: se a abertura depois do 303 ou 401 não troca a página, o trecho só pergunta de novo quando a aba volta |  |  |  |
| ACH-05 | 2026-12-26T07:25:15Z | review | minor | toque-perdido | live.js:95: se a troca cai entre apertar e soltar o botão, o toque some | teste:tests/Juker.E2ETests/Web/LiveRegionTests.cs | vermelho em dd1f578, verde em 8371060, com mouse; com o dedo só num aparelho de verdade (manual) | 2027-06-24 |
| ACH-06 | 2026-12-26T07:25:15Z | review | minor | leitor-de-tela | LiveRegion.razor:3: o role=status nasce escondido junto com o texto, e o leitor de tela pode não anunciar a queda | teste:tests/Juker.Web.UnitTests/Shared/LiveRegionTests.cs | vermelho em dd1f578, verde em 8371060; falta ouvir no VoiceOver (manual) | 2027-06-24 |
| ACH-07 | 2026-12-26T07:51:59Z | review | minor | spec-desatualizada | seções 6 e 15: a espera de 500 ms, o foco inicial em Cancelar, o iOS 16 como mínimo e a espera com botão apertado estão no código e nos testes, mas não no contrato; propor emenda à pessoa no relatório final |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
As páginas do Juker já podem se manter em dia sozinhas: o servidor desenha o pedaço que muda e o navegador o troca, sem recarregar a página nem tirar a pessoa do lugar. Quando a conexão cai, aparece "Sem conexão. Tentando de novo…", e nenhum formulário sai da tela. O toque duplo manda um envio só, e o que não dá para desfazer pergunta antes, sem que um toque duplo ou um Enter repetido confirme sem querer.

### Como foi feito
Testes em `337d050` (esqueleto), `d7b7138`, `f08fce1`, `0eed64a`, `dd1f578` e `fc432df`; código em `bdedddc`, `35d9f3e` e `8371060`; documentação em `e94aded` e `f675d95`.

- `LiveRegion` desenha o trecho pela primeira vez, `live.js` o mantém em dia e `page.js` cuida dos formulários. O que decide é função pura, testada com Jint; o resto, no navegador.
- A página de exemplo, `/_test/live`, só existe no ambiente dos testes E2E e é o molde das telas do painel e do cliente.
- Resolvidos aqui três achados da SPEC-0007: `hidden` agora esconde todo componente (ACH-02), a `class` passada ao botão soma à dele (ACH-01) e os layouts do cliente e do painel têm teste (ACH-03).
- Decidido na construção, sem mudar o contrato: o botão só religa antes dos 10 s na volta pelo histórico, e, sem conexão, a pergunta de confirmação nem abre.
- A primeira revisão achou dois defeitos sérios, corrigidos com teste antes: a confirmação sem querer (ACH-02) e o iPhone sem os recursos novos, que agora envia direto, sem a pergunta (ACH-01).

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Traz o conteúdo, o endereço, o intervalo e "Sem conexão. Tentando de novo…" escondido num `role="status"` fora do que é trocado; com `/x` e com `/x?y=/trecho`, dá erro | PASS | `ButtonClassTests.cs`, `LiveRegionTests.cs`; CI 51919364778 do PR 38 |
| UT-02 | O resultado é, na ordem: troca; nada; troca; nada e depois troca; nada; aviso; nada; abrir a página. O arquivo tem até 120 linhas | PASS | `LiveScriptTests.cs`; CI 51919364778 do PR 38 |
| IT-01 | Vem a página inteira, com o trecho dentro e os endereços de `live.js` e `page.js`, que respondem 200 com o conteúdo do repositório; `/_test/live/trecho` traz só o… | PASS | `LayoutTests.cs`, `LiveSampleTests.cs`; CI 51919364778 do PR 38 |
| E2E-01 | "B" aparece sem recarregar, com a rolagem e o foco no lugar; um texto novo só entra depois de fechar o diálogo, depois de sair do campo e, com a aba escondida, na… | PASS | `LiveRegionTests.cs`; CI 51919364778 do PR 38 |
| E2E-02 | Volta com "Preencha o nome." ligado ao campo; com "Ana" e toque duplo, sai um POST só, o botão fica desligado e religa em 10 s e no `pageshow`; "Cancelar" e Esc não… | PASS | `LiveFormTests.cs`; CI 51919364778 do PR 38 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — uma pergunta por vez e nenhuma com a aba escondida (E2E-01); `live.js` tem 120 linhas (UT-02); sem violação de acessibilidade no axe, com o diálogo aberto e fechado (E2E-02)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Tudo funciona do iOS 16 em diante; entre o 15 e o 16, algumas ações saem sem a pergunta antes. Os testes de navegador rodam só no Chromium: conferir num iPhone de verdade no ensaio do bar, inclusive o toque durante a troca do trecho (ACH-05) e o aviso falado (ACH-06).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 38, com merge commit.

### Pendências
Nenhuma spec nova. Tudo funciona do iOS 16 em diante; entre o 15 e o 16, algumas ações saem sem a pergunta antes. Os testes de navegador rodam só no Chromium: conferir num iPhone de verdade no ensaio do bar, inclusive o toque durante a troca do trecho (ACH-05) e o aviso falado (ACH-06).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| texto | 2026-12-29 | Espera de 500 ms e foco em "Cancelar" na pergunta; a pergunta vale a partir do iOS 16; o trecho não troca com um botão apertado (ACH-07) | O texto passa a dizer o que o código já faz; nenhum comportamento muda | nenhuma | thomas, 2026-12-29 |
