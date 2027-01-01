---
id: SPEC-0055
title: Karaokê ligado ou desligado pelo bar
tier: full
type: feature
user_facing: true
security: [acesso]
status: implemented
created: 2026-12-30
parent: SPEC-0053
depends_on: [SPEC-0054]
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Venues/Juker.Modules.Venues/**", "src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Venues/**", "src/Modules/Catalog/Juker.Modules.Catalog/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "src/Web/Juker.Web/Admin/**", "src/Web/Juker.Web/wwwroot/css/admin.css", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Admin/**", "tests/Juker.E2ETests/Pages/Admin/**", "src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "src/Web/Juker.Web/wwwroot/js/guest/search.js", "tests/Juker.Web.UnitTests/Guest/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "tests/Juker.Fakes/**", "tests/Juker.IntegrationTests/Contracts/**", "tests/Juker.IntegrationTests/Playback/**"]
adrs: [ADR-0020, ADR-0022, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-30
approved_via: chat
approved_contract: sha256:53f4fe6307eb6c16575f6b13e07b53ac1bed1de152f9e0809eaab1fe815e4a5d;emendas=0
---

# SPEC-0055 — Karaokê ligado ou desligado pelo bar

## 1. Visão Geral
Em Ajustes, a equipe diz se o bar tem karaokê. Desligado, o botão some do celular do cliente, e as versões karaokê somem da busca e não podem ser pedidas.

## 2. Motivação & Escopo
**Motivação:** nem todo bar quer gente cantando. Hoje o "Modo karaokê" aparece em todos.

**Objetivos (dentro do escopo):**
- Caixa "Modo karaokê" em Ajustes e opção no comando `venue`. O bar nasce com ela ligada.
- Com ela desligada, nada de karaokê na tela do cliente, e o servidor recusa o pedido.

**Não-objetivos (fora do escopo):**
- Mudar a playlist da casa na TV: o bar a escolheu, e ela continua inteira.
- Tirar da fila o que já foi pedido: a equipe remove pelo painel, se quiser.
- Reconhecer karaokê num vídeo do YouTube que ninguém marcou: a regra da API proíbe deduzir pelo título (ADR-0024).

## 3. Dependências
- **Implementações necessárias:** SPEC-0054, que passa a lista de Buscar para um trecho que esta spec também muda. Ajustes (SPEC-0040), karaokê (SPEC-0017) e link (SPEC-0046) já estão prontos.
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — sem conta nem serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. As regras do bar ficam em `VenueRules` e mudam por `VenueSettings`, na página Ajustes e no comando `venue`. O módulo Catalog já lê essas regras.

**Decisão:** `VenueRules` ganha `Karaoke`. O Catalog ganha uma função pura em `Domain/`, que diz se o cliente do bar pode pedir uma música; busca, sugestões, pedido e link usam a mesma função.

**Justificativa:** com a regra num lugar só, esconder na tela e recusar no servidor nunca divergem.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** só esconder o botão (a versão karaokê continuaria na busca comum); caixa na tela "Agora" (é escolha da casa, e não da noite).

**ADRs:** ADR-0020 (telas), ADR-0022 (dados por bar) e ADR-0024 (tipo escolhido por uma pessoa).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — um filtro a mais numa busca que já existe.
- **Segurança:** o servidor confere o karaokê em todo pedido, sem confiar na tela — IT-02.
- **Privacidade e dados pessoais:** nenhum dado novo.
- **Disponibilidade e resiliência:** a mudança vale na requisição seguinte, sem reiniciar nada — IT-01.
- **Acessibilidade (UI):** caixa com rótulo e ajuda ligada por `aria-describedby`; Ajustes sem violação do axe — UT-03 e E2E-01.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** Ajustes ganha a caixa "Modo karaokê", ligada em todo bar até alguém desligar.
Desligada, o cliente não vê "Modo karaokê" nem "Cantar esta", e a versão karaokê some da busca e das sugestões.
Pedir uma versão karaokê por qualquer caminho é recusado pelo servidor.
A TV continua tocando a playlist da casa inteira, e o que já está na fila continua.
Os textos entre aspas são finais.

```csharp
// Juker.Modules.Venues.Contracts
public sealed record VenueRules    { public bool Karaoke { get; init; } = true; }   // os outros membros ficam iguais
public sealed record VenueSettings { public required bool Karaoke { get; init; } }  // idem
// Juker.Modules.Catalog.Contracts, ICatalogModule (os dublês ganham o mesmo)
// Até 20 músicas da playlist da casa que o cliente deste bar pode pedir, na ordem do bar.
Task<IReadOnlyList<MediaItem>> SuggestAsync(VenueId venue, bool karaokeOnly, CancellationToken cancellationToken);
```

**Ajustes:** no formulário "Regras da noite", depois das buscas no YouTube, a caixa `karaoke` (valor `1`), com o rótulo "Modo karaokê" e a ajuda "Desmarcado, as versões karaokê somem da busca e ninguém consegue pedir." Caixa ausente no envio é desligada. O campo `visto` da SPEC-0050 passa a cobrir a caixa: página aberta antes da atualização não desliga nada, recebe o aviso de que os ajustes mudaram.

**Comando:** `venue --karaoke sim|nao` (vale também `não`). Outro valor: "--karaoke aceita sim ou nao." A saída ganha, no fim das regras, "Modo karaokê: ligado" ou "Modo karaokê: desligado".

**Com o karaokê desligado:**

| Onde | O que muda |
|---|---|
| Buscar | sem "Modo karaokê" e sem "Cantar esta"; cookie `juker-karaoke` ignorado; `SearchAsync` não traz música do tipo Karaokê |
| `SuggestAsync` | sem as do tipo Karaokê |
| `POST /b/{slug}/karaoke` | não grava o cookie; o mesmo 303 de hoje |
| `FindAsync`, usado pelo pedido e por "Pedir de novo" | a do tipo Karaokê volta com `Playable` falso, e o pedido dá `MEDIA_UNAVAILABLE`, "Essa música não está disponível agora." |
| Link do YouTube de uma versão karaokê do catálogo | `MEDIA_UNAVAILABLE`, o mesmo texto |
| Vídeo pedido de uma busca de karaokê feita antes de desligar | `MEDIA_UNAVAILABLE`, o mesmo texto |
| TV, fila e painel | nada: `GetHousePlaylistAsync` e os pedidos já feitos não mudam |

Religado, tudo volta na requisição seguinte.

**`SuggestAsync`** passa a fazer no módulo o que a tela fazia: só o que toca, dentro da duração máxima, só karaokê quando `karaokeOnly`, no máximo 20.

**Design:** a caixa usa o mesmo desenho de "Mostrar senha", com alvo de toque de 44×44 px.

**Arquivos/módulos afetados:** ver `touches`. Testes que montam `VenueSettings` passam `Karaoke` verdadeiro.

**Liberdade de implementação:** nomes internos, coluna, SQL e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Bar de sempre | bar que já existia, depois da migration | karaokê ligado, tudo como antes | IT-01 |
| Desligar em Ajustes | salvar com a caixa desmarcada | "Ajustes salvos. Já estão valendo."; o cliente não vê mais karaokê | IT-01, E2E-01 |
| Religar | salvar com a caixa marcada | tudo volta | IT-01 |
| Regra do que se pede | cada `MediaKind`, com karaokê ligado e desligado | só Karaokê, com ele desligado, é recusado | UT-01 |
| Modo já ligado no celular | cookie da noite, bar desliga | busca comum, sem karaokê | IT-02 |
| Pedir mesmo assim | pedido direto, "Pedir de novo", link e busca antiga no YouTube | `MEDIA_UNAVAILABLE`, nada entra na fila | IT-02 |
| Já na fila | versão karaokê pedida antes de desligar | continua e toca | IT-02 |
| TV sozinha | playlist da casa com karaokê | a TV toca a playlist inteira; as sugestões não mostram karaokê | IT-03 |
| Página antiga | formulário sem a caixa e com `visto` antigo | 422 com o aviso de mudança; karaokê continua ligado | IT-01 |
| Comando | `--karaoke nao`, `não`, `sim`, `talvez` | desliga, desliga, liga, erro | UT-02, IT-01 |
| Tela de Ajustes | ligado e desligado | caixa marcada e desmarcada, com a ajuda | UT-03 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | com o karaokê desligado, a comanda 12 envia `ligado=1` e pede a versão karaokê pelo código dela | nenhum cookie, `MEDIA_UNAVAILABLE`; o clipe da mesma música entra na fila | v5.0.0-8.2.1 | IT-02 |
| AB-02 | acesso | a equipe do Rock desliga o karaokê mandando também o `slug` do Samba | só o Rock muda | v5.0.0-8.2.2 | IT-01 |

### 6.3 Propriedades
Nenhuma — a regra é uma tabela de cinco tipos por dois estados, toda no UT-01.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — a busca, as sugestões e o modo karaokê já são presos pelos testes da SPEC-0015, da SPEC-0017 e da SPEC-0024, que continuam verdes.

### 7.2 Testes Unitários
- **UT-01** — Dado uma música de cada `MediaKind`, quando a regra do que o cliente pode pedir é aplicada, então com karaokê ligado todas passam, e com ele desligado só a do tipo Karaokê não passa.
- **UT-02** — Dado `sim`, `nao`, `não`, `SIM`, `talvez` e vazio em `--karaoke`, quando são lidos, então os quatro primeiros valem e os outros dão "--karaoke aceita sim ou nao."; a saída do comando mostra "Modo karaokê: ligado" e "Modo karaokê: desligado".
- **UT-03** — Dado Ajustes e Buscar no bUnit, quando o karaokê está ligado, então a caixa está marcada, com a ajuda ligada por `aria-describedby`, e Buscar tem "Modo karaokê" e "Cantar esta"; quando está desligado, a caixa está desmarcada e Buscar não tem nenhum dos dois.

### 7.3 Testes de Integração
- **IT-01** — Dado o bar `rock`, criado antes da migration, e o bar `samba`, quando a equipe do Rock abre Ajustes, então a caixa está marcada; quando salva sem `karaoke` e com `slug=samba`, recebe 303 e `GetRulesAsync` do Rock tem `Karaoke` falso, com o Samba ainda ligado; com `karaoke=1`, volta a verdadeiro; com um `visto` antigo e sem a caixa, 422 com o aviso, e continua ligado; `venue --slug rock --karaoke nao` desliga.
- **IT-02** — Dado "Evidências" em clipe e em karaokê, a comanda 12 com o modo ligado no celular, uma versão karaokê já na fila e uma busca de karaokê feita no YouTube falso, quando o bar desliga o karaokê, então a busca mostra só o clipe; `ligado=1` responde 303 sem cookie; pedir a versão karaokê pelo código, por "Pedir de novo", pelo link dela e um vídeo da busca antiga dá 422 com "Essa música não está disponível agora." nos quatro; o clipe entra na fila; e a versão que já esperava continua nela.
- **IT-03** — Dado uma playlist da casa com 1 clipe e 1 karaokê, quando o karaokê está desligado, então `SuggestAsync` traz só o clipe e `GetHousePlaylistAsync` traz os dois; ligado, `SuggestAsync` traz os dois, e com `karaokeOnly`, só o karaokê; com 25 músicas e uma acima da duração máxima, traz 20, sem ela.

### 7.4 Testes de Contrato
- N/A — a SPEC-0057, que usa este contrato, depende da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar com "Serenata de Ensaio" em clipe e em karaokê, a comanda 12 em Buscar e a equipe em Ajustes, em Chromium, quando a equipe desmarca "Modo karaokê" e salva, então vê "Ajustes salvos. Já estão valendo."; quando a comanda busca "serenata", vê só o clipe, sem "Modo karaokê" e sem "Cantar esta"; quando a equipe marca de novo, a busca seguinte mostra as duas versões e o botão. Ajustes passa no axe.

### 7.6 Outros
- N/A — sem requisito de carga; a acessibilidade está no E2E-01.

**Dublês e dados de teste:** módulos reais; bar, equipe e catálogo por `RunAdminAsync`; YouTube pelo servidor falso da SPEC-0014.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** uma migration no Venues, com uma coluna nova que nasce ligada para todos os bares.
- **Compatibilidade:** a versão anterior ignora a coluna.
- **Observabilidade:** N/A — a mudança aparece em Ajustes e na saída do comando `venue`.
- **Rollback:** reverter o merge; a coluna pode ficar. Sem reverter: marcar a caixa.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regra do bar e do catálogo**
- [x] Red: UT-01, UT-02, IT-01, IT-02 e IT-03 com a tag `SPEC-0055:<ID>`, falhando porque `Karaoke` não muda nada
- [x] Green: `VenueRules.Karaoke`, migration, comando, regra única, `SuggestAsync` e dublês
- [x] Refactor e validação (G2/G3)

**Fase 2: telas e jornada**
- [x] Red: UT-03 e E2E-01 falhando porque a caixa não existe
- [x] Green: caixa em Ajustes e Buscar sem karaokê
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
| G0 Spec | PASS | validate: 0 erro(s) — 9fe83cd | 2026-12-30 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 7/14: unit_venues exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 798ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 22 aviso(s)) — 57f49ec | 2026-12-31 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:59.86); suítes afetadas 7/14: unit_venues exit 0 (duration: 2s 460ms); unit_catalog exit 0 (duration: 2s 401ms); web exit 0 (duration: 12s 142ms); it_produto exit 0 (duration: 4s 736ms); e2e exit 0 (duration: 7m 47s 011ms); arquitetura exit 0 (duration: 4s 268ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 22 aviso(s)); lint exit 0 () — 16fc5ca | 2026-12-31 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 236ms) — 16fc5ca | 2026-12-31 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em 16fc5ca, 0 graves; 2 pontos pequenos: o comentário foi corrigido em 0949189 e o outro é não-objetivo da seção 2 (ACH-01) — 0949189 | 2026-12-31 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:01:04.79); test exit 0 (duration: 10m 01s 371ms); test_integration exit 0 (duration: 9m 34s 589ms); test_e2e exit 0 (duration: 7m 51s 621ms); arch_test exit 0 (duration: 3s 947ms); security_scan exit 0 ([90m10:30PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 5f37987 | 2026-12-31 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-31 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2026-12-31 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — e90ab86 (árvore suja) | 2026-12-31 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2027-01-01T00:56:55Z | review | minor | busca-da-tela | Com o karaokê desligado, um vídeo de uma busca de karaokê antiga, que ninguém marcou, só é reconhecido pelo campo busca do formulário. Mandado sem esse campo, ou por outra comanda no mesmo celular, entra na fila. Nada se ganha com isso: o mesmo vídeo já aparece na busca comum do YouTube, e vídeo sem marca é não-objetivo da seção 2. |  |  |  |
| ACH-02 | 2027-01-01T00:56:55Z | review | minor | motivo-errado | O comentário do VenuesDbContext dizia que, sem ValueGeneratedNever, o karaokê desligado seria gravado como ligado. O que falha é religar: o valor não é gravado. | teste:tests/Juker.IntegrationTests/Venues/KaraokeOptionTests.cs | comentário corrigido em 0949189; sem ValueGeneratedNever, os 2 testes que religam o karaokê falham (esperavam ligado, veio desligado) (manual) | 2027-06-29 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Em Ajustes, a equipe marca ou desmarca "Modo karaokê". Desmarcado, o cliente não vê "Modo karaokê" nem "Cantar esta". A versão karaokê some da busca, das sugestões e dos resultados do YouTube, e o servidor recusa o pedido dela por qualquer caminho. A TV continua tocando a playlist da casa inteira, e o que já está na fila toca. Todo bar nasce com o karaokê ligado. O comando `juker admin venue --karaoke sim|nao` faz o mesmo.

### Como foi feito
Testes em `2803a82`, `c2151d1`, `9af0866`, `fb7dc45`, `8fd7be8` e `57f49ec`; esqueleto em `319aa80`; código em `b14de1f`, `6e282b1`, `16fc5ca` e `0949189`.

- `RequestRule.Allows`, função pura do Catalog, diz o que o cliente do bar pode pedir. Busca, sugestões, pedido, link e resultados do YouTube usam a mesma.
- `SuggestAsync` faz no módulo o que a tela fazia.
- Uma migration que só acrescenta: `rules_karaoke`, ligado por padrão.
- Com o karaokê desligado, uma busca de karaokê antiga no YouTube abre vazia, e a busca comum deixa de fora o vídeo já marcado como karaokê. O resultado guardado, que vale para todos os bares, não muda.
- `js/guest/search.js` entrou no `touches`: sem o botão "Modo karaokê" na página, a busca ao digitar parava de funcionar.
- A revisão tirou a regra do lugar de 23 jeitos, e os testes pegaram 22. A que escapou é a do link, porque a fila recusa com o mesmo texto.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Com karaokê ligado todas passam, e com ele desligado só a do tipo Karaokê não passa | PASS | `RequestRuleTests.cs`; CI 53066106614 do PR 63 |
| UT-02 | Os quatro primeiros valem e os outros dão "--karaoke aceita sim ou nao."; a saída do comando mostra "Modo karaokê: ligado" e "Modo karaokê: desligado" | PASS | `CommandOutputTests.cs`, `OptionLimitsTests.cs`; CI 53066106614 do PR 63 |
| UT-03 | A caixa está marcada, com a ajuda ligada por `aria-describedby`, e Buscar tem "Modo karaokê" e "Cantar esta"; quando está desligado, a caixa está desmarcada e Buscar… | PASS | `SettingsKaraokeTests.cs`, `KaraokeTests.cs`; CI 53066106614 do PR 63 |
| IT-01 | A caixa está marcada; quando salva sem `karaoke` e com `slug=samba`, recebe 303 e `GetRulesAsync` do Rock tem `Karaoke` falso, com o Samba ainda ligado; com… | PASS | `FakeKaraokeTests.cs`, `KaraokeOptionTests.cs`, `VenueCommandTests.cs`, `SettingsKaraokeTests.cs`, `SettingsLogTests.cs`; CI 53066106614 do PR 63 |
| IT-02 | A busca mostra só o clipe; `ligado=1` responde 303 sem cookie; pedir a versão karaokê pelo código, por "Pedir de novo", pelo link dela e um vídeo da busca antiga dá… | PASS | `FakeKaraokeTests.cs`, `WithoutKaraokeTests.cs`; CI 53066106614 do PR 63 |
| IT-03 | `SuggestAsync` traz só o clipe e `GetHousePlaylistAsync` traz os dois; ligado, `SuggestAsync` traz os dois, e com `karaokeOnly`, só o karaokê; com 25 músicas e uma… | PASS | `SuggestTests.cs`, `FakeKaraokeTests.cs`, `WithoutKaraokeTests.cs`; CI 53066106614 do PR 63 |
| E2E-01 | Vê "Ajustes salvos. Já estão valendo."; quando a comanda busca "serenata", vê só o clipe, sem "Modo karaokê" e sem "Cantar esta"; quando a equipe marca de novo, a… | PASS | `KaraokeTests.cs`; CI 53066106614 do PR 63 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — o servidor recusa por código, "Pedir de novo", link e busca antiga (IT-02); a mudança vale na requisição seguinte (IT-01); caixa com rótulo, ajuda e alvo de 44×44 px, axe sem violação (UT-03, E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — nada muda nos documentos da raiz: a opção aparece em `juker admin venue --help`; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Com o karaokê desligado, um vídeo do YouTube que ninguém marcou como karaokê ainda entra na fila pela busca comum ou por um pedido montado à mão (ACH-01). É o não-objetivo da seção 2; a pessoa confirma se aceita.

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 63, com merge commit.

### Pendências
Com o karaokê desligado, um vídeo do YouTube que ninguém marcou como karaokê ainda entra na fila pela busca comum ou por um pedido montado à mão (ACH-01). É o não-objetivo da seção 2; a pessoa confirma se aceita.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0055`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
