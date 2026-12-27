---
id: SPEC-0017
title: Modo karaokê
tier: full
type: feature
user_facing: true
security: [acesso, recurso-caro]
status: implemented
created: 2026-09-30
parent: SPEC-0037
depends_on: [SPEC-0014]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Catalog/Juker.Modules.Catalog/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "tests/Juker.Web.UnitTests/Guest/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "tests/Juker.Fakes/FakeCatalog.cs", "tests/Juker.Fakes/FakeExternalCatalog.cs"]
adrs: [ADR-0007, ADR-0020, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:cee27c076044fd4747e3657eb25391ec8f42228d258f871e20a71fab9546245e;emendas=1
---

# SPEC-0017 — Modo karaokê

## 1. Visão Geral
Quem quer cantar liga o "Modo karaokê" no alto da busca e passa a ver só versões karaokê, até a noite acabar. Em cada clipe aparece "Cantar esta", que procura a versão para cantar daquela música. Se o bar não tiver, dá para procurar no YouTube. A fila continua uma só: sem fila de cantores, sem microfone e sem pontuação.

## 2. Motivação & Escopo
**Motivação:** hoje quem quer cantar procura no meio dos clipes, e quem acha o clipe não descobre que existe a versão para cantar.

**Objetivos (dentro do escopo):**
- Botão "Modo karaokê" no topo de Buscar, lembrado no aparelho durante a noite.
- Botão "Cantar esta" em cada clipe da busca.
- Busca no YouTube pela versão karaokê, com o tipo Karaokê gravado quando a pessoa pede.

**Não-objetivos (fora do escopo):**
- Fila de cantores, microfone, pontuação e letra própria: decisão do fundador. A letra é a do vídeo.
- Descobrir pelo título que um vídeo é karaokê: a regra da API do YouTube proíbe; só a escolha de uma pessoa vale.
- Selo "Karaokê" na busca, na fila, na TV e no painel: já existe e só repete o tipo gravado.

## 3. Dependências
- **Implementações necessárias:** SPEC-0014 (`IExternalCatalog`, página de resultados do YouTube e servidor falso dos testes). Por ela chegam a tela Buscar (SPEC-0024), o catálogo (SPEC-0015) e a fila (SPEC-0018).
- **Contratos consumidos:** N/A — tudo o que esta spec usa vem de specs já implementadas.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Buscar é uma página do servidor (ADR-0020) e mostra clipe e karaokê juntos. `ICatalogModule.SearchAsync` já sabe trazer só karaokê (`karaokeOnly`), mas nenhuma tela usa.

**Decisão:** o modo passa a ser um estado do aparelho, num cookie que o servidor lê ao desenhar Buscar. O módulo Catalog guarda se cada busca no YouTube foi de karaokê, e só com isso aceita marcar como Karaokê um vídeo que a comanda pediu dali.

**Justificativa:** o cookie funciona sem JavaScript e sobrevive à troca de tela; a marca nasce da escolha de quem pediu, e não do título.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** guardar o modo por comanda no banco (dois celulares da mesma comanda podem querer coisas diferentes); marcar como Karaokê todos os vídeos achados (ninguém os escolheu); abrir uma fila só de karaokê (contraria a decisão do fundador).

**ADRs:** ADR-0007 (fonte de vídeo trocável), ADR-0020 (telas) e ADR-0024 (cota e tipo escolhido por uma pessoa).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — usa as mesmas buscas, com um filtro que já existe.
- **Segurança:** o modo não dá busca a mais no YouTube, e uma comanda não muda o tipo do vídeo que outra achou — IT-03 e IT-04.
- **Privacidade e dados pessoais:** o cookie guarda só a data da noite e some ao fechar o navegador — IT-01.
- **Disponibilidade e resiliência:** sem YouTube, o modo continua valendo para o catálogo do bar — IT-02.
- **Acessibilidade (UI):** botão com `role="switch"` e `aria-checked`, que funciona pelo teclado e sem JavaScript; Buscar com o modo ligado passa no axe — UT-03 e E2E-01.
- **Custo:** as buscas de karaokê saem da mesma cota da SPEC-0014 — IT-03.

## 6. Artefato A — Contrato
**Interface:** "Modo karaokê" é um estado do aparelho, guardado num cookie, que muda o que a tela Buscar mostra.
Ligado, a busca, as sugestões da casa e a busca no YouTube trazem só karaokê; desligado, tudo fica como antes desta spec.
"Cantar esta" leva de um clipe para a busca da versão karaokê da mesma música, já com o modo ligado.
O vídeo que a pessoa pede de uma busca de karaokê no YouTube entra na fila com o tipo Karaokê, porque foi ela que escolheu.
A fila, os limites da comanda e a cota do YouTube são os mesmos: cantar não passa na frente nem ganha busca a mais.

```csharp
// Juker.Modules.Catalog.Contracts
public sealed record ExternalResults(Guid SearchId, string Text, IReadOnlyList<MediaItem> Items, int SearchesLeft, bool Karaoke);
public interface IExternalCatalog    // SearchAsync muda, MarkKaraokeAsync é novo; os outros membros ficam iguais
{
    Task<Result<ExternalResults>> SearchAsync(GuestIdentity guest, string text, bool karaoke, CancellationToken cancellationToken);
    // A comanda pediu esta música de uma busca de karaokê: o tipo dela passa a ser Karaokê.
    Task MarkKaraokeAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken);
}
```

**Rota:** `POST /b/{slug}/karaoke` (`ligado=1|0`, `q`), política `Guest` → 303 `/b/{slug}/buscar?q={q}`, ou sem `?q=` quando `q` vem vazio. Outro valor em `ligado` não muda o modo e responde o mesmo 303.

**Cookie `juker-karaoke`:** o valor é a data da noite do bar (`VenueRules.NightOf`), como `2030-01-01`. HttpOnly, SameSite=Lax, Path `/b/{slug}`, sem validade (some ao fechar o navegador) e Secure, menos em HTTP, que só existe em `localhost`. O modo está ligado se o valor é a noite atual do bar; qualquer outro valor é modo desligado. `ligado=0` apaga o cookie.

**Tela Buscar**
- O botão "Modo karaokê" fica acima do campo de busca: `role="switch"`, `aria-checked` com o estado, num formulário próprio que leva o texto da busca que está na tela.
- O pedido recusado redesenha a busca com o modo do cookie.
- Com o modo ligado, a busca chama `ICatalogModule.SearchAsync` com `karaokeOnly`, e "Sugestões da casa" traz só as de karaokê (sem nenhuma, a seção não aparece).
- "Cantar esta" aparece com o modo desligado, em cada item do tipo Clipe da busca e das sugestões. Envia `ligado=1` e o título limpo em `q`. Comanda bloqueada não vê o botão.
- Nada achado com o modo ligado: "Ainda não temos a versão karaokê dessa música. Para ver os clipes, desligue o Modo karaokê.", no lugar do texto de nada achado.
- Com o modo ligado, o botão que procura fora se chama "Procurar karaokê no YouTube", com as mesmas condições e a mesma contagem de buscas da SPEC-0014.

**Título limpo:** saem os trechos entre `(` e `)` e entre `[` e `]`, com os sinais; sem o sinal que fecha, sai até o fim. Espaços repetidos viram um, os das pontas saem e o resultado é cortado em 80 caracteres. Se não sobra nada, vale o título inteiro, com o mesmo corte.

| Título do clipe | Texto de "Cantar esta" |
|---|---|
| "Evidências (Ao Vivo)" | "Evidências" |
| "Boate Azul [Clipe Oficial] (2019)" | "Boate Azul" |
| "Fio de Cabelo (Ao Vivo" | "Fio de Cabelo" |
| "Amor (Remix (2020)) Final" | "Amor Final" |
| "(Ao Vivo)" | "(Ao Vivo)" |

**Busca no YouTube com `karaoke` verdadeiro**
- Depois do corte em 80, o texto ganha " karaokê" no fim, a não ser que já tenha a palavra "karaokê", sem contar acento, maiúscula nem pontuação: "Evidências" → "Evidências karaokê"; "KARAOKE evidências" e "evidências (karaokê)" ficam iguais; "karaokezinho" → "karaokezinho karaokê". `Text` continua sendo o que a pessoa digitou.
- O resultado guardado é separado por modo e vale para o texto que foi enviado: com o modo ligado, "Evidências" e "evidencias karaoke" usam o mesmo.
- As regras e os limites da SPEC-0014 não mudam: as 5 buscas da comanda somam os dois modos.
- `Karaoke` diz de que modo foi a busca, também em `FindSearchAsync`. A página de resultados segue a busca, não o cookie: desligar o modo não muda uma busca já feita.

**Pedir um vídeo dessa busca:** `POST /b/{slug}/pedidos` com `busca` de uma busca de karaokê chama `MarkKaraokeAsync` antes de `IQueueModule.AddAsync`, que copia o tipo para o pedido. `MarkKaraokeAsync` só muda vídeo que veio de fora, do tipo Outro, trazido por uma busca de karaokê desta comanda, neste bar e nesta noite; nos outros casos não faz nada, e não é erro. A marca fica no vídeo, e uma consulta nova ao YouTube não a desfaz.

**Design:** o botão usa os tokens e o tamanho dos outros botões; ligado, tem a cor primária e um sinal que não depende só da cor. Em 320 px, botão e campo cabem sem rolagem lateral.

**Arquivos/módulos afetados:** ver `touches`. `FakeExternalCatalog` acompanha o contrato. Os testes que já chamam `IExternalCatalog.SearchAsync` passam `karaoke` falso.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Modo desligado | comanda que nunca tocou em karaokê | Buscar e a busca no YouTube como antes, com "Cantar esta" a mais nos clipes | CH-01, UT-03 |
| Ligar | `ligado=1`, `q=evidencias` | 303 para a mesma busca, cookie gravado, botão ligado e só versões karaokê | IT-01 |
| Desligar | `ligado=0` | cookie apagado; as duas versões voltam | IT-01 |
| Valor estranho | `ligado=x`; cookie com outro texto | 303 e nada muda; modo desligado | IT-01 |
| Lembrado durante a noite | outra tela e de volta a Buscar; depois da virada | continua ligado; desligado | IT-01 |
| Sugestões no modo karaokê | playlist com e sem karaokê | só as de karaokê; seção some | IT-01, UT-03 |
| "Cantar esta" | cada título da tabela | o texto da segunda coluna, com o modo ligado | UT-01, IT-02, E2E-01 |
| Onde "Cantar esta" aparece | cada tipo de vídeo, com o modo ligado e desligado; comanda bloqueada | só em Clipe, com o modo desligado e a comanda livre | UT-03 |
| Bar não tem a versão | nada achado no modo karaokê | o texto e "Procurar karaokê no YouTube"; com o YouTube desligado, só o texto | UT-03, IT-02 |
| Buscar karaokê no YouTube | "Evidências"; texto que já tem a palavra | "Evidências karaokê" enviado; palavra não se repete | UT-02, IT-03 |
| Mesmo texto nos dois modos | "Evidências" ligado e desligado | duas buscas; repetir em cada modo não gasta | IT-03 |
| Limite somado | 6ª busca, em qualquer modo | `EXTERNAL_LIMIT_REACHED`, sem chamada | IT-03 |
| Pedir da busca de karaokê | vídeo de fora | entra na fila com o tipo Karaokê | IT-04 |
| Pedir a versão karaokê do bar | "Pedir" com o modo ligado | a TV recebe a versão karaokê | E2E-01 |
| Vídeo que não muda de tipo | busca normal, música importada, outra comanda | o tipo continua o mesmo | IT-04 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | enviar `ligado=1` sem ter entrado no bar | 303 `/b/rock` e nenhum cookie; com entrada válida, o modo liga | v5.0.0-8.2.1 | IT-01 |
| AB-02 | acesso | a comanda 7 marca como karaokê um vídeo que só a comanda 12 achou | o tipo não muda; a comanda 12 consegue | v5.0.0-8.2.2 | IT-04 |
| AB-03 | recurso-caro | ligar e desligar o modo para ganhar mais buscas no YouTube | a 6ª é recusada sem chamada nos dois modos; a comanda 7 ainda busca | v5.0.0-2.4.1 | IT-03 |

### 6.3 Propriedades
Nenhuma — são regras curtas de texto e de estado, e as tabelas do UT-01, UT-02 e UT-03 cobrem todas as bordas.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- **CH-01** — Dado "Evidências" em clipe e em karaokê, uma playlist da casa com os dois tipos e o YouTube falso, quando a comanda 12 abre Buscar sem texto, busca "evidencias" e procura "Boate Azul" no YouTube sem ligar o modo, então vê as sugestões dos dois tipos, as duas versões com selo e "Pedir", e o `q` enviado é "Boate Azul" (guarda: passa antes da mudança).

### 7.2 Testes Unitários
- **UT-01** — Dado cada título da tabela da seção 6, um de 100 letras sem sinais e um com três espaços seguidos, quando é limpo, então dá o texto da segunda coluna, as 80 primeiras letras e um espaço só.
- **UT-02** — Dado "Evidências", "evidencias karaoke", "KARAOKÊ evidências", "evidências (karaokê)", "karaokezinho" e um texto de 80 letras, quando o texto da busca de karaokê é montado, então o primeiro e os dois últimos ganham " karaokê" no fim e os outros ficam iguais.
- **UT-03** — Dado Buscar no bUnit com um item de cada `MediaKind`, quando o modo está desligado, então o botão tem `aria-checked="false"` e só o Clipe tem "Cantar esta"; quando está ligado, `aria-checked="true"` e nenhum tem. Com a comanda bloqueada, nenhum tem. Sem resultado no modo ligado, aparece "Ainda não temos a versão karaokê dessa música. Para ver os clipes, desligue o Modo karaokê.", com "Procurar karaokê no YouTube" só se a busca de fora está ligada; sem sugestão de karaokê, a seção some.

### 7.3 Testes de Integração
- **IT-01** — Dado o bar `rock` com "Evidências" em clipe e em karaokê, uma playlist da casa com 3 clipes e 1 karaokê e um cliente HTTP em `https://localhost`, quando a comanda 12 envia `ligado=1` com `q=evidencias`, então recebe 303 `/b/rock/buscar?q=evidencias` e o cookie com `2030-01-01`, HttpOnly, Secure, SameSite=Lax, Path `/b/rock` e sem validade; a busca mostra só a versão karaokê; Buscar aberto de novo, sem texto, só a sugestão de karaokê; `ligado=x` não muda nada; `ligado=0` apaga o cookie e as duas versões voltam. Com o cookie de 2030-01-01 numa entrada feita às 06:00 de 2030-01-02, e com o valor `sim`, o modo está desligado. Sem sessão, 303 `/b/rock` e nenhum cookie.
- **IT-02** — Dado só o clipe "Fio de Cabelo (Ao Vivo)" e um host com `YouTube:ApiKey`, quando a comanda 12 busca "fio de cabelo" e envia o formulário de "Cantar esta" como veio na página, então chega a Buscar com "Fio de Cabelo" no campo, o modo ligado, "Ainda não temos a versão karaokê dessa música. Para ver os clipes, desligue o Modo karaokê." e "Procurar karaokê no YouTube"; com `SetEnabledAsync` falso, o texto continua e o botão some.
- **IT-03** — Dado o YouTube falso, quando a comanda 12 busca "Evidências" com `karaoke` verdadeiro, então o `q` enviado é "Evidências karaokê", `Text` é "Evidências" e `Karaoke` é verdadeiro, também em `FindSearchAsync`; "evidencias karaoke" no mesmo modo não gera chamada nem gasta; "Evidências" com `karaoke` falso gera outra chamada, com `q` "Evidências"; depois de mais três textos, a 6ª busca dá `EXTERNAL_LIMIT_REACHED` nos dois modos, sem chamada, e a comanda 7 ainda busca.
- **IT-04** — Dado uma busca de karaokê da comanda 12 com três vídeos, quando ela pede o primeiro pela página de resultados, então o pedido está na fila com o tipo Karaokê e os outros dois vídeos continuam Outro; uma busca normal que traz o primeiro de novo o mantém Karaokê. Quando `MarkKaraokeAsync` é chamado pela comanda 7 para o segundo vídeo e pela 12 para um vídeo pedido de uma busca normal e um clipe importado, então nenhum muda de tipo; pela 12 para o segundo, muda.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando com "Serenata de Ensaio (Ao Vivo)" em clipe (`E2Eclipe001`) e "Serenata de Ensaio" em karaokê (`E2Ekaraoke1`), sem playlist da casa, e a comanda 12 dentro, em Chromium, quando ela busca "serenata" e toca em "Cantar esta" no clipe, então o campo tem "Serenata de Ensaio", "Modo karaokê" aparece ligado e a lista tem só a versão karaokê; quando toca em "Pedir" e a TV de mentira fala, então a TV recebe o vídeo `E2Ekaraoke1`; Buscar com o modo ligado passa no axe.

### 7.6 Outros
- N/A — sem requisito de carga; a acessibilidade está no E2E-01.

**Dublês e dados de teste:** módulos reais; bar e catálogo por `RunAdminAsync` (`venue` e `import-catalog --file -`). O YouTube falso dos testes de integração é o servidor WireMock.Net que a SPEC-0014 deixou em `tests/Juker.IntegrationTests/Catalog/`. Os textos das páginas são comparados depois de `WebUtility.HtmlDecode`, com `AllowAutoRedirect` desligado para ver o 303. No E2E, os títulos são só deste teste, porque o catálogo é um só para todos os bares; a TV é o `TestTv`, e o Playwright responde às miniaturas de `i.ytimg.com` com uma imagem local.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI; o E2E roda em Chromium.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** migration aditiva no Catalog: as buscas guardadas ganham a marca de karaokê, com padrão "não".
- **Compatibilidade:** `SearchAsync` ganha um parâmetro; o único uso é a página da SPEC-0014, que muda junto.
- **Observabilidade:** N/A — a chamada ao YouTube já é registrada pela SPEC-0014.
- **Rollback:** reverter o merge (a migration aditiva pode ficar).
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: contrato e módulo Catalog**
- [x] Red: CH-01 passando antes de qualquer mudança; UT-02, IT-03 e IT-04 com a tag `SPEC-0017:<ID>`, falhando porque `SearchAsync` não conhece karaokê e `MarkKaraokeAsync` não existe
- [x] Green: contrato, migration, texto enviado, resultado por modo, marca do tipo, pedido a partir da busca e `FakeExternalCatalog`
- [x] Refactor e validação (G2/G3)

**Fase 2: tela Buscar**
- [x] Red: UT-01, UT-03, IT-01 e IT-02 falhando porque a rota e os botões não existem
- [x] Green: rota, cookie, "Modo karaokê", "Cantar esta" e textos
- [x] Refactor e validação (G2/G3)

**Fase 3: jornada**
- [x] Red: E2E-01 com o page object de Buscar, falhando porque "Cantar esta" não existe
- [x] Green: ajustes de disposição e foco em 320 px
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 735ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 18 aviso(s)) — b496aae | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:52.83); suítes afetadas 6/14: unit_catalog exit 0 (duration: 2s 593ms); web exit 0 (duration: 11s 047ms); it_produto exit 0 (duration: 4s 687ms); e2e exit 0 (duration: 6m 52s 662ms); arquitetura exit 0 (duration: 4s 003ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 17 aviso(s)); lint exit 0 () — 34be6d0 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 872ms) — 34be6d0 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 89fc833 e d215016 (ACH-01 a ACH-03, minor, sem mudança no código) — 34be6d0 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:56.65); test exit 0 (duration: 7m 16s 313ms); test_integration exit 0 (duration: 6m 43s 671ms); test_e2e exit 0 (duration: 6m 50s 896ms); arch_test exit 0 (duration: 3s 929ms); security_scan exit 0 ([90m11:10AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 0e5e083 | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — cd8889b (árvore suja) | 2026-12-27 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T13:29:26Z | review | minor | caso-de-borda-da-spec | Clipe cujo título limpo fica com 1 letra ("É (Ao Vivo)") faz "Cantar esta" abrir Buscar sem busca, porque Buscar exige 2 caracteres: não aparece o texto de nada achado nem o botão do YouTube. O código segue a seção 6; a saída (valer o título inteiro com menos de 2 caracteres) pede emenda |  |  |  |
| ACH-02 | 2026-12-27T13:29:26Z | review | minor | limite-de-entrada | `q` vai inteiro para o Location do 303 de /karaoke. Sem risco real medido: corpo acima de 64 KB dá 413, o endereço começa sempre por /b/{slug}/buscar e a quebra de linha sai codificada |  |  |  |
| ACH-03 | 2026-12-27T13:46:57Z | review | minor | teste-acoplado | O teste do botão ligado (UT-03) exige o ícone check; a seção 6 pede só um sinal que não dependa da cor. Fica como está |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Buscar ganhou o botão "Modo karaokê", lembrado no aparelho até o fim da noite do bar. Ligado, a busca, as sugestões da casa e a busca no YouTube trazem só versões para cantar. Com o modo desligado, cada clipe tem o botão "Cantar esta", que procura a versão karaokê da mesma música. O vídeo pedido de uma busca de karaokê no YouTube entra na fila com o tipo Karaokê. A fila, os limites e as 5 buscas por comanda continuam os mesmos, somando os dois modos.

### Como foi feito
Testes em `e300e1e`, `b496aae` e `d215016`; esqueleto em `9264b19`; código em `2f62409`, `606697f`, `ef47bf9` e `89fc833`.

- O modo é um cookie do aparelho com a data da noite do bar, lido pelo servidor. Funciona sem JavaScript.
- Uma coluna nova, por migration aditiva: `external_searches.karaoke`, com padrão falso. O que já estava guardado vale como busca normal, e a versão anterior continua funcionando com o banco novo.
- O resultado guardado é separado por modo. A palavra "karaokê" entra na chave depois do corte em 80 letras.
- A marca de Karaokê é um UPDATE com condição, na mesma vez das importações: só muda vídeo de fora, do tipo Outro, achado por uma busca de karaokê da própria comanda, no bar e na noite.
- Ligado, o botão ganha um ✓, além da cor.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | Vê as sugestões dos dois tipos, as duas versões com selo e "Pedir", e o `q` enviado é "Boate Azul" (guarda: passa antes da mudança) | PASS | `KaraokeOffTests.cs`; CI 52120635393 do PR 49 |
| UT-01 | Dá o texto da segunda coluna, as 80 primeiras letras e um espaço só | PASS | `KaraokeTests.cs`; CI 52120635393 do PR 49 |
| UT-02 | O primeiro e os dois últimos ganham " karaokê" no fim e os outros ficam iguais | PASS | `KaraokeTextTests.cs`; CI 52120635393 do PR 49 |
| UT-03 | O botão tem `aria-checked="false"` e só o Clipe tem "Cantar esta"; quando está ligado, `aria-checked="true"` e nenhum tem. Com a comanda bloqueada, nenhum tem. Sem… | PASS | `KaraokeTests.cs`; CI 52120635393 do PR 49 |
| IT-01 | Recebe 303 `/b/rock/buscar?q=evidencias` e o cookie com `2030-01-01`, HttpOnly, Secure, SameSite=Lax, Path `/b/rock` e sem validade; a busca mostra só a versão… | PASS | `KaraokeModeTests.cs`; CI 52120635393 do PR 49 |
| IT-02 | Chega a Buscar com "Fio de Cabelo" no campo, o modo ligado, "Ainda não temos a versão karaokê dessa música. Para ver os clipes, desligue o Modo karaokê." e "Procurar… | PASS | `KaraokeSearchTests.cs`; CI 52120635393 do PR 49 |
| IT-03 | O `q` enviado é "Evidências karaokê", `Text` é "Evidências" e `Karaoke` é verdadeiro, também em `FindSearchAsync`; "evidencias karaoke" no mesmo modo não gera chamada… | PASS | `ExternalKaraokeTests.cs`, `FakeExternalCatalogTests.cs`, `KaraokeSearchTests.cs`; CI 52120635393 do PR 49 |
| IT-04 | O pedido está na fila com o tipo Karaokê e os outros dois vídeos continuam Outro; uma busca normal que traz o primeiro de novo o mantém Karaokê. Quando… | PASS | `ExternalKaraokeTests.cs`, `FakeExternalCatalogTests.cs`, `KaraokeSearchTests.cs`; CI 52120635393 do PR 49 |
| E2E-01 | O campo tem "Serenata de Ensaio", "Modo karaokê" aparece ligado e a lista tem só a versão karaokê; quando toca em "Pedir" e a TV de mentira fala, então a TV recebe o… | PASS | `KaraokeTests.cs`; CI 52120635393 do PR 49 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — 12 buscas simultâneas nos dois modos dão 5 chamadas ao YouTube falso (sonda da revisão); sem rolagem lateral em 320, 390 e 1280 px e axe sem violação nas telas de Buscar (E2E-01 e conferência do Implementer)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Decidir, numa emenda a aprovar, o que "Cantar esta" faz quando o título limpo fica com 1 letra, como "É (Ao Vivo)" (ACH-01): hoje abre as sugestões de karaokê, sem buscar. Um pedido recusado também deixa o vídeo marcado como Karaokê, porque a spec manda marcar antes de pedir. A jornada em iPhone (WebKit) não roda nesta máquina.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 49, com merge commit.

### Pendências
Decidir, numa emenda a aprovar, o que "Cantar esta" faz quando o título limpo fica com 1 letra, como "É (Ao Vivo)" (ACH-01): hoje abre as sugestões de karaokê, sem buscar. Um pedido recusado também deixa o vídeo marcado como Karaokê, porque a spec manda marcar antes de pedir. A jornada em iPhone (WebKit) não roda nesta máquina.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Saem KaraokeResolver e canais preferidos. Entram POST /b/{slug}/karaoke, cookie juker-karaoke, "Cantar esta", karaoke em SearchAsync, ExternalResults.Karaoke e MarkKaraokeAsync. | O tipo do vídeo não pode mais ser deduzido do título, e o modo passa a viver na página Buscar do servidor, com a busca da SPEC-0014. | nenhuma | thomas, 2026-12-24 |
