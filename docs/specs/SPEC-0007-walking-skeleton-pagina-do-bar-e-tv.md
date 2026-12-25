---
id: SPEC-0007
title: Base das telas
tier: full
type: feature
user_facing: true
security: none
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0009]
consumes_contract: []
contract_version: 3
touches: ["src/Web/Juker.Web/**", "src/Juker.Host/Program.cs", "src/Juker.Host/Juker.Host.csproj", "src/Juker.Host/Errors/**", "tests/Juker.Web.UnitTests/**", "tests/Juker.IntegrationTests/Web/**", "tests/Juker.IntegrationTests/Security/AccessAssertions.cs", "tests/Juker.IntegrationTests/Security/ReExecuteFilter.cs", "tests/Juker.IntegrationTests/Testing/HostSettings.cs", "tests/Juker.E2ETests/Web/**", "tests/Juker.E2ETests/Pages/**", "tests/Juker.ArchitectureTests/**", "BannedSymbols.txt", "docs/testing.md"]
adrs: [ADR-0014, ADR-0020]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:fb269479e7f85b1dcb1b6701f197aa9ff143eeea7309e58ff8f82a222bea384a;emendas=3
---

# SPEC-0007 — Base das telas

## 1. Visão Geral
As telas do Juker passam a abrir rápido no 4G, com o mesmo visual em todo lugar: fundo escuro, letras grandes e botões fáceis de tocar. Endereço errado e defeito mostram uma página do Juker, em português simples. Esta parte entrega a base que o celular do cliente, o painel do gerente e a TV vão usar.

## 2. Motivação & Escopo
**Motivação:** o cliente abre a página uma vez, no 4G do bar, e desiste se demorar. Se cada tela inventasse o próprio botão, a própria cor e a própria página de erro, seriam três produtos para manter.

**Objetivos (dentro do escopo):**
- Páginas Razor desenhadas no servidor, com um documento, três layouts e sete componentes.
- Cores, fontes e ícones servidos pelo próprio site; página inicial e páginas de erro.
- Regras de arquitetura que barram o que não funciona ou não é seguro nessas páginas.

**Não-objetivos (fora do escopo):**
- Trecho que se atualiza sozinho, toque único, diálogo de confirmação e todo o JavaScript (SPEC-0048).
- Telas da TV (SPEC-0021), do painel (SPEC-0023) e do cliente, com o aviso de privacidade (SPEC-0024).
- Medir o peso das páginas (SPEC-0036), comprimir as respostas (SPEC-0035), tema claro e uso sem rede.

## 3. Dependências
- **Implementações necessárias:** SPEC-0009 (políticas de acesso, regra de origem, cabeçalhos e rotas de prova). Por ela chegam a SPEC-0032 (contratos e as versões de `Jint` e `CsCheck`) e a SPEC-0033 (JSON de erro).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** internet só na construção, uma vez, para baixar duas fontes, os ícones e as licenças. Nenhum teste usa a internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. `src/Web/Juker.Web` é uma casca, e o host não o referencia. Valem o ADR-0020 (páginas estáticas com JavaScript pequeno) e o ADR-0014 (cor e fonte só no arquivo de tokens).

**Decisão:**
- Tela é uma rota de minimal API que devolve `RazorComponentResult<T>`. Não se usa `MapRazorComponents`, `Router` nem `App.razor`.
- Só a rota chama `.Contracts`, uma chamada depois da outra, e passa um modelo pronto. Componente e layout não injetam módulo nem fazem `await`: dois deles no mesmo `DbContext` ao mesmo tempo dariam erro 500.
- Sem token de formulário: a origem é conferida pela SPEC-0009.

**Justificativa:** no 4G lento, a página pronta aparece em meio segundo, contra 15 s do Blazor WebAssembly (medições do ADR-0020). E quem mantém trabalha quase só com .NET, HTML e CSS.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** estilo por componente (`.razor.css`), que espalha cor e fonte; `HeadContent` para o CSS da área, porque só o último da página vale; fonte em `data:` dentro do CSS, que a política de segurança bloqueia.

**ADRs:** ADR-0014 e ADR-0020.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** arquivo com impressão digital e fonte ficam 1 ano no navegador — IT-04.
- **Segurança:** texto de fora sai sempre como texto — UT-03 e UT-04. Só as miniaturas vêm de outro site, `i.ytimg.com`; a página inicial não pede nada fora — E2E-01.
- **Privacidade e dados pessoais:** N/A — nenhuma página desta spec lê ou grava dado de pessoa.
- **Disponibilidade e resiliência:** defeito numa tela vira página de erro, sem derrubar o resto — IT-02.
- **Acessibilidade (UI):** WCAG 2.2 AA, a partir de 320 px, com zoom liberado — E2E-01. Tamanho de toque, foco e contraste dos componentes são conferidos no navegador pela SPEC-0048.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** cada tela é uma rota que devolve um componente Razor; cada área implementa `IWebEndpoints`, e ninguém edita lista central.
Formulário que deu certo responde 303 com `Location`; regra que recusou responde a mesma página com o erro, em 422, ou em 429 quando é limite.
Toda página funciona sem JavaScript, menos a da TV.
Rotas novas: `/`, `/erro` e os arquivos estáticos.
Os textos entre aspas são finais.

**Onde fica cada peça** (em `src/Web/Juker.Web/`)

| Arquivo | O que tem |
|---|---|
| `IWebEndpoints.cs`, `WebRegistration.cs`, `AssetLinks.cs` | `interface IWebEndpoints { void Map(IEndpointRouteBuilder routes); }`; `AddJukerWeb()`, que registra `AddRazorComponents()` e `AssetLinks`; `MapJukerWeb()`, que acha no assembly toda classe `IWebEndpoints` com construtor vazio e a põe num grupo com `.DisableAntiforgery()`; `AssetLinks["css/juker.css"]`, que devolve o endereço com impressão digital e dá erro com arquivo que não existe |
| `Shared/Page.razor` | layout mais externo, com o documento: `<!DOCTYPE html>`, `lang="pt-BR"`, `viewport` que deixa dar zoom, `css/juker.css`, `favicon.svg`, `<HeadOutlet />` e o título "Juker", que a página troca com `<PageTitle>` |
| `Guest/GuestLayout.razor`, `Admin/AdminLayout.razor`, `Tv/TvLayout.razor` | usam `@layout Page` e põem no corpo o `<link>` do CSS da área e o `<main>` |
| `Shared/`, um arquivo por componente; `Home/` | os sete componentes; `HomePage.razor`, com "Juker" e "Uma música de cada comanda por rodada. Ninguém paga para passar na frente.", `ErrorPage.razor` e as rotas `/` e `/erro` |
| `wwwroot/css/` | `juker.css` (tokens, base e componentes) e `guest.css`, `admin.css` e `tv.css`, que nascem só com um comentário |
| `wwwroot/fonts/`, `wwwroot/favicon.svg` | duas fontes e três licenças; o ícone do site |

**Padrão de rota e de página.** O `@layout` nunca vai em `_Imports.razor`, porque há componente que sai sem layout.

```csharp
internal sealed class HomeEndpoints : IWebEndpoints
{
    public void Map(IEndpointRouteBuilder routes) =>
        routes.MapGet("/", () => new RazorComponentResult<HomePage>()).AllowAnonymous();   // com dados: new RazorComponentResult<T>(new { … }) { StatusCode = 422 }
}
```

```razor
@layout GuestLayout
<PageTitle>Exemplo · Juker</PageTitle>
<h1>Exemplo</h1>
<form method="post"><Field Name="nome" Label="Nome" Error="@Error" /><Button Once="true">Enviar</Button></form>
@code { [Parameter] public string? Error { get; set; } }
```

**`Program.cs`, nesta ordem:** `UseExceptionHandler` com `ExceptionHandlingPath = "/erro"` e `CreateScopeForErrors = true`; `UseStatusCodePagesWithReExecute("/erro", null, true)`; um passo que desliga `IStatusCodePagesFeature` em `/api/**`; a trava de `/_test/**`, que já existe; `UseJukerSecurity()`; `MapStaticAssets().AllowAnonymous()`; as rotas que já existem; `MapJukerWeb()`.
- Os dois primeiros não podem ficar dentro de `UseWhen`: ali o ASP.NET não procura a rota `/erro` de novo, e a resposta sai vazia.
- O `IExceptionHandler` da SPEC-0033 (`src/Juker.Host/Errors/`) passa a responder só quando o endereço pedido é de `/api/**`. Esse endereço está em `IExceptionHandlerPathFeature.Path`; `Request.Path` já virou `/erro`. Nos outros, a `BadHttpRequestException` mantém o status dela (`StatusCodeSelector`) e segue sem registro de erro no log.
- Em `E2E` e `Testing`, `builder.WebHost.UseStaticWebAssets()` e `builder.Configuration["ReloadStaticAssetsAtRuntime"] = "false"`. Sem o primeiro, fora de `Development` e sem publicar, o arquivo responde 200 com corpo vazio. Sem o segundo, a lista de arquivos do build faz o ASP.NET trocar todo `Cache-Control` por `no-cache` e criar a rota `{**path:file}` sem `AllowAnonymous`, que reprova no IT-04 da SPEC-0009.

**Páginas de erro.** Valem fora de `/api/**`, para resposta de erro sem corpo e para exceção. O status não muda, e nenhum detalhe interno aparece. `/erro` aceita qualquer método, porque a segunda passada mantém o do pedido. `ErrorPage` recebe o texto por parâmetro e o mostra num `<h1>`; assim uma tela pode responder 404 com texto próprio.

| Status | Texto |
|---|---|
| 404, e `/erro` aberto direto | "Página não encontrada." |
| 403 | "Não deu para fazer isso a partir de outro site." |
| 429 | "Muitos toques em pouco tempo. Espere um minuto e tente de novo." |
| 500 e qualquer outro | "Algo deu errado. Tente de novo." |

**Componentes**

| Componente | Parâmetros (o primeiro `Kind` é o padrão) | O que desenha |
|---|---|---|
| `Button` | `Kind` (`Primary`, `Plain`, `Danger`), `Icon`, `Href`, `Once` | botão de envio ou, com `Href`, um link com a mesma cara; `Once` põe `data-once`, que a SPEC-0048 usa contra toque duplo |
| `Field` | `Name`, `Label`, `Value`, `Hint`, `Error` | rótulo ligado ao campo pelo `id`, que é o `Name` quando a página não passa outro; com `Error`, `aria-invalid="true"` e o texto ligado por `aria-describedby` |
| `Notice` | `Kind` (`Info`, `Warning`, `Error`) | faixa com ícone; `role="alert"` em `Error` e `role="status"` nos outros. Erro que não é de um campo sai aqui |
| `Badge` | `Kind` (`Plain`, `Primary`, `Amber`, `Green`) | selo curto |
| `SongRow` | `Title`, `Artist`, `Thumbnail` (`Uri`), `Duration` (`TimeSpan`), `Position` (`int`), `Highlight` | miniatura de 96×54 com `loading="lazy"` e `alt=""` (sem ela, o ícone `music` do mesmo tamanho), posição "2ª", duração `4:38` ou `1:02:05` e, no conteúdo, selos e botões; `Highlight` põe borda na cor primária |
| `Icon` | `Name`, `Label` | SVG da lista; com `Label`, `role="img"` e `aria-label`; sem ele, `aria-hidden="true"`; nome fora da lista dá erro ao desenhar |
| `Dialog` | `Id`, `Title`, `Confirm`, `Danger` | `<dialog>` fechado, com a pergunta, o conteúdo, o botão `Confirm` e "Cancelar"; quem o abre é a SPEC-0048 |

`Button` e `Field` repassam ao HTML qualquer outro atributo, como `id`, `name`, `value`, `type`, `inputmode`, `autocomplete` e `maxlength`. Ícones: `search`, `list-music`, `music`, `mic`, `play`, `pause`, `skip-forward`, `trash-2`, `ban`, `tv`, `wifi-off`, `volume-x`, `log-out`, `qr-code`, `undo-2`, `rotate-ccw`, `check`, `x`, `info`, `triangle-alert`, `circle-alert` e `lock`.

**Tokens,** em `juker.css`, com estes nomes:

```css
--color-bg: #131317; --color-surface-1: #1b1b1f; --color-surface-2: #1f1f23; --color-surface-3: #2a292e; --color-surface-4: #353439;
--color-text: #e5e1e7; --color-text-soft: #e2bdc4; --color-primary-soft: #ffb1c3; --color-primary: #ff4b89; --color-on-primary: #590027;
--color-amber-soft: #ffd795; --color-amber: #fbb400; --color-green: #00e475; --color-error: #ffb4ab; --color-error-bg: #93000a;
--font-title: "Oswald", sans-serif; --font-text: "Inter", sans-serif;
```

**Arquivos baixados** uma vez de `https://cdn.jsdelivr.net/npm/` e guardados em `wwwroot/fonts/`, cada um com o `LICENSE` do pacote ao lado (`inter-LICENSE.txt`, `oswald-LICENSE.txt` e `lucide-LICENSE.txt`). As fontes usam `font-display: swap` e saem com `Cache-Control: max-age=31536000, immutable`, porque a versão está no nome: sem isso a letra piscaria a cada página.
- `inter-5.3.2.woff2`, de `@fontsource-variable/inter@5.3.2/files/inter-latin-wght-normal.woff2`, sha256 `7607354f1c7c3affaa83d5efbc70b35528d5f4a9d2976f5537c21a5ffc9caa90`;
- `oswald-5.3.1.woff2`, de `@fontsource-variable/oswald@5.3.1/files/oswald-latin-wght-normal.woff2`, sha256 `bd73278ee0c50041b91b4c03d1229e35b501637f46b6409e7da2d3a758446ea5`. Soma diferente: não use o arquivo;
- o desenho de cada ícone, de `lucide-static@1.96.0/icons/{nome}.svg`, copiado para dentro de `Icon.razor`, num `@switch` por nome. Se essa versão faltar, vale a mais nova, com o número na primeira linha de `lucide-LICENSE.txt`.

**Regras de arquitetura.** Violação reprova a suíte; as de texto dizem o arquivo e a linha.
- `.razor` em `src/`: nada de `@rendermode`, `@on…=`, atributo `on…` ou `style`, `<style>`, `<script>` sem `src` ou `<AntiforgeryToken`.
- `.razor`, `.cs`, `.js` e `.css` em `src/Web/`: nada de `blazor.web.js`, `MarkupString`, `insertAdjacentHTML`, `outerHTML` nem endereço `data:` logo depois de aspas ou de `(`. `innerHTML` só em `js/live.js`; no resto do JavaScript, texto de fora entra por `textContent`. "youtube" em `.js` só em `js/tv/youtube.js`. `MarkupString` entra também em `BannedSymbols.txt`.
- ARQ-09: tipo que herda de `ComponentBase` não depende de interface de `.Contracts`.
- Tokens: em `DesignTokenPolicyTests.cs`, o arquivo de tokens da solução passa a ser `src/Web/Juker.Web/wwwroot/css/juker.css`; em `DesignTokenPolicy.cs`, a expressão das linhas 68 a 74 passa a acusar cor colada em outro texto, como numa sombra.

**Design:** tema só escuro (`color-scheme: dark`). Títulos em Oswald 600, 32/38 e 22/28 px; texto em Inter 16/24 e, no mínimo, 14/20; letra de campo com 16 px ou mais, porque abaixo disso o iPhone aproxima a tela. Cantos de 8 e 12 px. Tudo que se toca tem 44×44 px ou mais, com 8 px entre um e outro. Contorno de foco de 3 px. Borda de campo em `--color-text-soft`. `Primary` é `--color-on-primary` sobre `--color-primary`; `Danger` e o aviso de erro, `--color-error` sobre `--color-error-bg`. `--color-primary` não serve para texto sobre `--color-surface-4` (contraste 3,9). Com `prefers-reduced-motion`, nada se move.

**Arquivos/módulos afetados:** ver `touches`. `Juker.Web.csproj` ganha `<StaticWebAssetBasePath>/</StaticWebAssetBasePath>`, o `Juker.SharedKernel` e os cinco `.Contracts`, porque as próximas telas não mexem nele. `Juker.Host.csproj` referencia `Juker.Web`. `Juker.Web.UnitTests.csproj` perde `JukerAllowZeroTests` e já ganha `Jint` e `CsCheck`, que a SPEC-0045 e a SPEC-0048 usam: assim as duas não mexem no mesmo arquivo. `docs/testing.md` ganha o novo arquivo de tokens, a ARQ-09, `UseSession`, `FromSite`, `AddAccessProbes` e a conferência do corpo dos arquivos estáticos. `AGENTS.md` passa a dizer ARQ-01..ARQ-09.

**Liberdade de implementação:** nomes internos, classes de CSS, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Página inicial | `/`, sem entrar | 200 com "Juker" e a frase; fontes e cores do próprio site | IT-01, E2E-01 |
| Erro numa página | 404, 403, 429, 401, 405, 400 e exceção | o mesmo status, com o texto da tabela e sem detalhe interno | IT-02 |
| `/erro` aberto direto | GET `/erro` | 404 "Página não encontrada." | IT-02 |
| Erro em `/api/**` | 404, 405, 401 e exceção | nunca HTML; o JSON da SPEC-0009 e da SPEC-0033 continua igual | IT-03 |
| Arquivo estático | cada arquivo de `wwwroot` | 200 com o conteúdo do arquivo; 1 ano com impressão digital e nas fontes | IT-04 |
| Arquivo que não existe | `/css/nada.css`; `AssetLinks["css/nada.css"]` | 404; erro ao desenhar | IT-04 |
| Campo e botão | com e sem erro; com `Href`; com `Once` | texto ligado ao campo; link; `data-once` | UT-01 |
| Aviso, selo, ícone e diálogo | cada `Kind`; ícone com e sem `Label`; nome errado | papel certo para leitor de tela; erro ao desenhar | UT-02 |
| Linha de música | título com `<script>`; com e sem miniatura; 4:38 e 1:02:05 | sai como texto; mesmo tamanho; duração certa | UT-03 |
| Código proibido numa tela | cada item das regras de arquitetura | a suíte aponta o lugar | UT-04, IT-05 |
| Cor ou fonte fora do arquivo de tokens | cor em sombra; `href="#add"`; os casos de hoje | acusada; aceito; iguais a hoje | CH-01, UT-05 |
| Arquivo baixado | fontes e licenças no repositório | sha256 igual ao da seção 6 | UT-06 |

### 6.2 Casos de Abuso
N/A — `security: none`: nenhuma página lê ou grava dado. Acesso, origem e limite são da SPEC-0009, e texto de fora está no UT-03.

### 6.3 Propriedades
Nenhuma — esta spec desenha páginas; não há regra que valha para entrada gerada.

## 7. Artefato B — Plano de Testes (TDD)
### 7.1 Testes de Caracterização
- **CH-01** — Dado os arquivos de exemplo que o `DesignTokenPolicyTests` já usa, quando a política de tokens roda, antes e depois desta spec, então aponta as mesmas 12 linhas e continua aceitando `href="#add"`.

### 7.2 Testes Unitários
- **UT-01** — Dado `Field` com `Name="nome"` e `Label="Nome"`, quando desenhado com `Error="Preencha o nome."` e sem erro, então o rótulo aponta para o campo e só o primeiro tem `aria-invalid="true"` e `aria-describedby` com o `id` do texto; e `Button` sai como botão de envio, com `Once` tem `data-once`, com `Href="/x"` é um link para `/x`, e `id`, `name` e `value` são repassados.
- **UT-02** — Dado `Notice` nos três tipos, `Badge` nos quatro, `Icon` com e sem `Label="Karaokê"` e `Dialog` com `Id="tirar"` e `Confirm="Tirar"`, quando desenhados, então só `Error` tem `role="alert"`, o ícone sem rótulo fica escondido do leitor de tela, o diálogo nasce fechado com "Tirar" e "Cancelar", e `Icon` com `Name="foguete"` dá erro.
- **UT-03** — Dado `SongRow` com o título `<script>alert(1)</script>`, posição 2 e durações de 7 s, 4 min 38 s e 1 h 2 min 5 s, quando desenhado com e sem miniatura, então não existe elemento `script`, o texto aparece inteiro, sai "2ª", `0:07`, `4:38` e `1:02:05`, a imagem tem `width="96"`, `height="54"`, `loading="lazy"` e `alt=""`, e sem ela entra o ícone `music`.
- **UT-04** — Dado arquivos de exemplo com cada item proibido pelas regras de texto, quando elas rodam, então cada um é apontado com arquivo e linha, `<script type="module" src="…">`, `innerHTML` em `js/live.js`, "youtube" em `js/tv/youtube.js`, `<Button Once="true">` e `{ data: 1 }` são aceitos, e a solução não tem nenhum item.
- **UT-05** — Dado `shadow-[0_0_20px_#ff4b89]`, `drop-shadow-[0_0_12px_rgba(255,75,137,0.4)]`, `box-shadow: 0 0 10px #ff4b89` e `box-shadow:0 0 0 1px#ff4b89`, quando a política roda, então acusa os quatro, aceita `href="#add"`, `&#169;` e `var(--color-primary)`, e a solução passa com `juker.css` como arquivo de tokens.
- **UT-06** — Dado `wwwroot/fonts/`, quando o sha256 das duas fontes é calculado, então é o da seção 6, cada fonte tem a licença ao lado e a do Lucide está lá.

### 7.3 Testes de Integração
- **IT-01** — Dado o host em `Testing`, quando `/` é aberta sem sessão, então responde 200 em `text/html`, com `lang="pt-BR"`, título "Juker", a frase da página inicial, `viewport` sem `user-scalable` nem `maximum-scale` e nenhum endereço de outro site.
- **IT-02** — Dado as rotas de prova da SPEC-0009 e, postas pelo teste, `/quebra`, que lança exceção com o texto "segredo", e `/formulario`, que lê um número de `[FromForm]`, quando se pedem `/nada`, um POST de outro site em `/admin/_prova`, a 121ª abertura de `/b/rock/_prova` no mesmo minuto, `/_prova/sem-declaracao`, DELETE em `/`, `/quebra`, `/formulario` com `abc` e `/erro`, então os status são 404, 403, 429, 401, 405, 500, 400 e 404, cada um com o texto da tabela, sem "segredo" nem nome de classe; e só `/quebra` deixa registro de erro no log.
- **IT-03** — Dado o mesmo host, quando se pedem `/api/nada`, DELETE em `/api/v1/tv/_prova`, `/api/v1/tv/_prova` sem sessão e `/api/_prova/quebra`, posta pelo teste, então respondem 404 e 405 sem corpo, 401 com `UNAUTHENTICATED` e 500 com `UNEXPECTED`, nenhum em `text/html`.
- **IT-04** — Dado o host em `Testing`, quando a folha de estilo citada em `/` e cada arquivo de `wwwroot` são baixados, então o corpo é igual ao do arquivo no repositório; o endereço com impressão digital e as fontes têm `max-age=31536000` e `immutable`; `/css/nada.css` dá 404 e `AssetLinks["css/nada.css"]` dá erro.
- **IT-05** — Dado, no fixture de violações, um componente que recebe a interface de um `.Contracts` e outro que recebe só um tipo de dado dele, quando a ARQ-09 roda, então aponta o primeiro e aceita o segundo; e a solução passa.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado o Juker no ar, quando `/` é aberta em Chromium e em WebKit, com 390 e com 320 px de largura, então aparecem "Juker" e a frase, com Oswald e Inter carregadas, sem rolagem lateral, sem violação no axe, sem erro no console e sem pedido a outro endereço.

### 7.6 Outros
- N/A — o peso das páginas é medido no pacote, na SPEC-0036, e a compressão, na SPEC-0035.

**Dublês e dados de teste:** `AddJukerFakes()` e `AddAccessProbes()` no `JukerApiFactory`; as rotas do próprio teste entram por `IStartupFilter`, como as de prova. O HTML é comparado depois de `WebUtility.HtmlDecode`. No IT-01 e no IT-04, o host é o do build, como nos outros testes: é nele que o corpo vazio e o `no-cache` apareceriam.

**Ambiente de execução:** local com Docker (Testcontainers, AppHost e Playwright) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** erro sem corpo ou em JSON, fora de `/api/**`, passa a sair em página.
- **Observabilidade:** a exceção continua no log, com a pilha; a página não mostra nada dela.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: arquivos, tokens e regras**
- [x] CH-01 passando antes de qualquer mudança; Red: UT-04 a UT-06 e IT-05, com a tag `SPEC-0007:<ID>`, falhando porque arquivos e regras não existem
- [x] Green: fontes, licenças, `juker.css`, regras novas, `BannedSymbols.txt`, `DesignTokenPolicy.cs` e `AGENTS.md`
- [x] Refactor e validação (G2/G3)

**Fase 2: páginas, componentes e erros**
- [x] Red: UT-01 a UT-03, IT-01 a IT-04 e E2E-01, falhando porque não há página nem componente
- [x] Green: `Page`, layouts, componentes, `Home/`, `AssetLinks`, `MapJukerWeb()`, a ordem do `Program.cs` e `docs/testing.md`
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 7/14: web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); pacote exit 0 (verde: duration: 496ms); harness exit 0 (verde: duration: 1m 54s 049ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — 563cd0a | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:14.02); suítes afetadas 7/14: web exit 0 (duration: 758ms); it_produto exit 0 (duration: 5s 766ms); pacote exit 0 (duration: 384ms); harness exit 0 (duration: 1m 39s 681ms); e2e exit 0 (duration: 29s 722ms); arquitetura exit 0 (duration: 1s 924ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — db58a96 | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 1s 892ms) — db58a96 | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em db58a96 (0 blocker, 0 major, 4 minor) — db58a96 | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:45.76); test exit 0 (duration: 2m 22s 280ms); test_integration exit 0 (duration: 2m 25s 643ms); test_e2e exit 0 (duration: 27s 387ms); arch_test exit 0 (duration: 1s 910ms); security_scan exit 0 ([90m1:11PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 7e4ce36 | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — f0dc74d (árvore suja) | 2026-12-25 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T16:03:55Z | review | minor | atributo-sobrescrito | class passada a Button substitui a do componente (Button.razor:3 e 7) e o botão perde a cor e os 44×44 px; no Field o efeito é menor. Resolver antes da SPEC-0023 e da SPEC-0024 |  |  |  |
| ACH-02 | 2026-12-25T16:03:56Z | review | minor | css-hidden | o display das classes de juker.css (linhas 127, 207 e outras) vence o atributo hidden: Notice ou Button escondido continuaria visível. A SPEC-0048 tem o arquivo no touches e precisa disso |  |  |  |
| ACH-03 | 2026-12-25T16:03:56Z | review | minor | contrato-sem-teste | GuestLayout, AdminLayout, TvLayout e a troca de título com PageTitle não têm teste; o revisor os conferiu com um teste temporário. Testar na primeira spec que usar cada um (SPEC-0048, SPEC-0023 e SPEC-0021) |  |  |  |
| ACH-04 | 2026-12-25T16:03:56Z | review | minor | documentacao-desatualizada | .github/workflows/ci.yml:202 ainda diz ARQ-01..ARQ-08; fora do touches. Corrigir no fechamento do épico |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O Juker tem a base das telas: página inicial, páginas de erro em português simples, um documento, três layouts e sete componentes com o mesmo visual. As cores ficam num arquivo só, e fontes e ícones são servidos pelo próprio site. As regras de arquitetura barram código que não funciona ou não é seguro nessas páginas.

### Como foi feito
Testes em `2eec8be`, `785f988` (esqueleto), `2197836`, `27af6ce`, `5f914fa`, `0ceb25e` e `563cd0a`; código em `887ccc4` e `db58a96`.

- Cada área mapeia as próprias rotas por `IWebEndpoints`, sem lista central.
- Fora de `/api/**`, erro vira página, com o status mantido e sem detalhe interno; em `/api/**` nada mudou.
- `FontCaching` dá 1 ano de cache só às fontes, cuja versão está no nome.
- Fontes, ícones e licenças foram baixados uma vez dos endereços da seção 6; as fontes conferem com as somas de lá.
- O `touches` ganhou três apoios de teste: dois da SPEC-0009, que esperavam corpo vazio e agora exigem a página com o texto certo, e o `HostSettings`, que desliga a recarga de arquivos quando o teste sobe o host do build em Staging ou Production. O contrato não mudou.
- O host publicado em Production foi conferido à mão pelo Implementer: arquivos com o conteúdo certo e 1 ano de cache.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | Aponta as mesmas 12 linhas e continua aceitando `href="#add"` | PASS | `DesignTokenPolicyTests.cs`; CI 51812467324 do PR 29 |
| UT-01 | O rótulo aponta para o campo e só o primeiro tem `aria-invalid="true"` e `aria-describedby` com o `id` do texto; e `Button` sai como botão de envio, com `Once` tem… | PASS | `ButtonTests.cs`, `FieldTests.cs`; CI 51812467324 do PR 29 |
| UT-02 | Só `Error` tem `role="alert"`, o ícone sem rótulo fica escondido do leitor de tela, o diálogo nasce fechado com "Tirar" e "Cancelar", e `Icon` com `Name="foguete"` dá… | PASS | `BadgeTests.cs`, `DialogTests.cs`, `IconTests.cs`, `NoticeTests.cs`; CI 51812467324 do PR 29 |
| UT-03 | Não existe elemento `script`, o texto aparece inteiro, sai "2ª", `0:07`, `4:38` e `1:02:05`, a imagem tem `width="96"`, `height="54"`, `loading="lazy"` e `alt=""`, e… | PASS | `SongRowTests.cs`; CI 51812467324 do PR 29 |
| UT-04 | Cada um é apontado com arquivo e linha, `<script type="module" src="…">`, `innerHTML` em `js/live.js`, "youtube" em `js/tv/youtube.js`, `<Button Once="true">` e `{… | PASS | `ScreenCodePolicyTests.cs`; CI 51812467324 do PR 29 |
| UT-05 | Acusa os quatro, aceita `href="#add"`, `&#169;` e `var(--color-primary)`, e a solução passa com `juker.css` como arquivo de tokens | PASS | `DesignTokenPolicyTests.cs`; CI 51812467324 do PR 29 |
| UT-06 | É o da seção 6, cada fonte tem a licença ao lado e a do Lucide está lá | PASS | `DownloadedFilesTests.cs`; CI 51812467324 do PR 29 |
| IT-01 | Responde 200 em `text/html`, com `lang="pt-BR"`, título "Juker", a frase da página inicial, `viewport` sem `user-scalable` nem `maximum-scale` e nenhum endereço de… | PASS | `HomePageTests.cs`; CI 51812467324 do PR 29 |
| IT-02 | Os status são 404, 403, 429, 401, 405, 500, 400 e 404, cada um com o texto da tabela, sem "segredo" nem nome de classe; e só `/quebra` deixa registro de erro no log | PASS | `ErrorPagesTests.cs`; CI 51812467324 do PR 29 |
| IT-03 | Respondem 404 e 405 sem corpo, 401 com `UNAUTHENTICATED` e 500 com `UNEXPECTED`, nenhum em `text/html` | PASS | `ErrorPagesTests.cs`; CI 51812467324 do PR 29 |
| IT-04 | O corpo é igual ao do arquivo no repositório; o endereço com impressão digital e as fontes têm `max-age=31536000` e `immutable`; `/css/nada.css` dá 404 e… | PASS | `StaticFilesTests.cs`; CI 51812467324 do PR 29 |
| IT-05 | Aponta o primeiro e aceita o segundo; e a solução passa | PASS | `ComponentContracts.cs`; CI 51812467324 do PR 29 |
| E2E-01 | Aparecem "Juker" e a frase, com Oswald e Inter carregadas, sem rolagem lateral, sem violação no axe, sem erro no console e sem pedido a outro endereço | PASS | `HomePageTests.cs`; CI 51812467324 do PR 29 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — folha de estilo e fontes com cache de 1 ano (IT-04); página inicial sem violação no axe a 390 e 320 px e sem pedido a outro endereço (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Ficam registrados: `class` passada ao `Button` apaga a do componente (ACH-01, antes da SPEC-0023 e da SPEC-0024); `hidden` não esconde os componentes (ACH-02, na SPEC-0048); layouts sem teste próprio (ACH-03, na primeira spec que usar cada um); e o nome de um passo do CI (ACH-04, no fechamento do épico).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 29, com merge commit.

### Pendências
Nenhuma spec nova. Ficam registrados: `class` passada ao `Button` apaga a do componente (ACH-01, antes da SPEC-0023 e da SPEC-0024); `hidden` não esconde os componentes (ACH-02, na SPEC-0048); layouts sem teste próprio (ACH-03, na primeira spec que usar cada um); e o nome de um passo do CI (ACH-04, no fechamento do épico).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| escopo | 2026-10-13 | Implementa o endpoint de teste `POST /_test/venues` (bar com slug e nome) e o IT-05 | A SPEC-0025 (emenda v3) deixou o endpoint para a spec que cria a entidade `Venue`; os E2E desta spec já criam bares pela API de teste | Nenhuma | thomas — no chat em 2026-10-13 ("Aprovado") |
| 2 | 2026-09-30 | E2E-03 (smoke) passa a rodar contra o host local via `JUKER_E2E_BASE_URL`; dependência da SPEC-0006 removida; Lighthouse local em Release; rollout sem deploy nesta fase | Fundador decidiu deixar a infraestrutura/CD de fora por enquanto: testar localmente até o fim, com o CI do GitHub antes do CD | SPEC-0006 (recebe a execução pós-deploy do smoke e do Lighthouse) | thomas — autorização prévia no chat (2026-09-30: "deixar a infra de fora… optar pela recomendação"), confirmada por thomas no chat em 2026-10-13 |
| 3 | 2026-12-24 | Saem WebAssembly, service worker, Tailwind, página do bar e player da TV; entram páginas Razor estáticas, layouts, componentes, página inicial e de erro e a ARQ-09. O trecho ao vivo fica na SPEC-0048; cliente, painel e TV, na SPEC-0024, na SPEC-0023 e na SPEC-0021 | Abrir rápido no 4G (ADR-0020), voltar sozinha quando a rede cai (ADR-0021) e dar uma base só às três telas | SPEC-0048, SPEC-0045, SPEC-0021, SPEC-0023, SPEC-0024, SPEC-0035 | thomas, 2026-12-24 |
