---
id: SPEC-0046
title: Colar o link do YouTube
tier: full
type: feature
user_facing: true
security: [acesso, integracao, recurso-caro]
status: implemented
created: 2026-12-24
parent: SPEC-0037
depends_on: [SPEC-0014]
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Catalog/Juker.Modules.Catalog/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "tests/Juker.Web.UnitTests/Guest/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "tests/Juker.TestKit.E2E/**", "tests/Juker.Fakes/FakeExternalCatalog.cs", "tests/Juker.IntegrationTests/Contracts/**", "tests/Juker.IntegrationTests/Web/Admin/**"]
adrs: [ADR-0007, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:5441311fd1a2009adde86fb1db82dce2ee56b2c954683da270fc521ca1a38b29;emendas=1
---

# SPEC-0046 — Colar o link do YouTube

## 1. Visão Geral
O cliente que já tem o link do vídeo no celular cola na tela Buscar e a música entra na fila, sem gastar as buscas da comanda. Só vale link de vídeo do YouTube. Cada comanda tem 10 links por noite.

## 2. Motivação & Escopo
**Motivação:** muita gente chega com a música aberta no próprio celular. Colar o link acerta de primeira, sem depender de busca, e gasta 100 vezes menos da cota gratuita do YouTube.

**Objetivos (dentro do escopo):**
- Campo "Colar link do YouTube" na tela Buscar, que pede a música direto.
- Leitor de links que só aceita vídeo do YouTube e nunca abre o endereço colado.
- Limite de 10 links por comanda por noite, que sobrevive a reinício do servidor, e limpeza diária junto com a das buscas.

**Não-objetivos (fora do escopo):**
- Link de playlist, de canal ou de outro site.
- Pôr no catálogo do bar o que veio por link: o catálogo continua escolhido por pessoas, por planilha.
- Mudar os limites ou os textos da busca (SPEC-0014).

## 3. Dependências
- **Implementações necessárias:** SPEC-0014 (`IExternalCatalog`, filtro de vídeo, marca de música de fora, limpeza diária e servidores falsos do YouTube nos testes). Por ela chegam as telas Buscar e Fila (SPEC-0024), o catálogo (SPEC-0015), o cliente da API (SPEC-0016) e a fila (SPEC-0018).
- **Contratos consumidos:** N/A — tudo o que esta spec usa vem de specs já implementadas.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet, contra um servidor falso.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. A SPEC-0014 já tem o `IExternalCatalog`, o `videos.list` e o filtro do que pode tocar.

**Decisão:** `IExternalCatalog` ganha `AddByLinkAsync`. O link é lido como texto por uma função pura, que devolve o código do vídeo ou nada; só o código vai para a API. A vaga do link é gravada no banco antes de a chamada sair, como a da busca.

**Justificativa:** o Juker nunca faz requisição para o endereço colado, então link malicioso não leva a lugar nenhum.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** abrir o link para descobrir o vídeo (o servidor passaria a visitar endereço escolhido por estranho); contar link como busca (o link gasta 1 unidade de uma cota de 10.000, e a busca gasta 1 das 100 do dia); uma tela só para o link (mais um toque para a mesma coisa).

**ADRs:** ADR-0007 (fonte de vídeo trocável) e ADR-0024 (cota, dado por 30 dias e tipo escolhido por uma pessoa).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** o cliente espera no máximo 5 s pelo YouTube; vídeo que o Juker já conhece responde sem sair do servidor — IT-01.
- **Segurança:** link colado nunca é aberto, só lido como texto — UT-01 e IT-01.
- **Privacidade e dados pessoais:** o YouTube recebe só o código do vídeo; a ligação entre comanda e link some até um dia depois da noite — IT-04.
- **Disponibilidade e resiliência:** falha do YouTube não gasta a vez da comanda — IT-02.
- **Acessibilidade (UI):** erro do link ligado ao campo por `aria-describedby`; tela sem violação do axe — IT-03 e E2E-01.
- **Custo:** 1 unidade das 10.000 gratuitas por dia para cada link novo — IT-01.

## 6. Artefato A — Contrato
**Interface:** `IExternalCatalog` ganha `AddByLinkAsync`, e a tela Buscar ganha o campo "Colar link do YouTube".
Link aceito vira pedido na hora: o cliente cai na fila, como em qualquer outra música.
Cada comanda tem 10 links por noite; link de vídeo que o Juker já conhece não gasta nenhum.
O endereço colado nunca é aberto: o Juker lê só o código do vídeo e o confere na API.
O campo aparece e some junto com o botão da busca no YouTube: com o bar desligado ou a comanda bloqueada, não há campo. Os textos entre aspas são finais.

```csharp
// Juker.Modules.Catalog.Contracts, IExternalCatalog (o dublê FakeExternalCatalog ganha o mesmo)
Task<Result<MediaItem>> AddByLinkAsync(GuestIdentity guest, string link, CancellationToken cancellationToken);
```

**`AddByLinkAsync`, nesta ordem:**
1. Bar desligado → `EXTERNAL_OFF`. Comanda bloqueada → `COMANDA_BLOCKED`.
2. Link fora da tabela de aceitos → `LINK_INVALID`.
3. Vídeo que o Juker já conhece, importado ou de fora com dados de até 30 dias → responde sem consulta e sem gastar link.
4. 10 links já usados nesta noite → `LINK_LIMIT_REACHED`.
5. Grava a vaga e consulta o vídeo, com o mesmo `videos.list`, o mesmo limite de 5 s e a mesma nova tentativa da SPEC-0014. Falha ou falta de cota → `EXTERNAL_UNAVAILABLE`, e a vaga volta.
6. Vídeo que não existe, reprovado no filtro da SPEC-0014, que falhou na TV ou que o bar vetou → `MEDIA_UNAVAILABLE`; acima da duração máxima do bar → `MEDIA_TOO_LONG`. Também valem para o vídeo do passo 3.

| Código | Tipo | Texto |
|---|---|---|
| `EXTERNAL_OFF` | Forbidden | "O bar não está aceitando músicas do YouTube." |
| `COMANDA_BLOCKED` | Forbidden | "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar." |
| `LINK_INVALID` | Validation | "Esse link não é de um vídeo do YouTube." |
| `LINK_LIMIT_REACHED` | TooManyRequests | "Sua comanda já usou os 10 links desta noite." |
| `EXTERNAL_UNAVAILABLE` | Unavailable | "Não deu para conferir esse link agora. Procure no catálogo ou tente de novo daqui a pouco." (texto próprio do link; o da busca não muda) |
| `MEDIA_UNAVAILABLE` | BusinessRule | "Essa música não está disponível agora." |
| `MEDIA_TOO_LONG` | BusinessRule | "Essa música passa do limite de duração do bar." |

- **O que é gravado:** o mesmo da SPEC-0014: título e canal sem alteração, tipo Outro, origem "de fora". Música importada mantém os dados e o tipo dela.
- **O que gasta:** 1 link quando o YouTube respondeu, mesmo com vídeo que não serve. Não gastam: link inválido, vídeo já conhecido, recusa antes de sair e falha, inclusive resposta com dados estragados. Se o servidor cair no meio da consulta, a vaga volta em 1 minuto, como nas buscas. Sair, entrar de novo, trocar de aparelho ou "Recomeçar a fila" não devolvem nada: a conta é da comanda, no bar, na noite.
- **Cota da busca fechada** (403 `quotaExceeded` no `search.list`): os links continuam, porque o `videos.list` tem cota separada.
- **Ao mesmo tempo:** dois links do mesmo vídeo novo são duas consultas, e cada comanda gasta o seu; as duas recebem a mesma música, com o mesmo `MediaId`.
- **Links:** valem só cinco endereços: `youtube.com`, `www.youtube.com`, `m.youtube.com`, `music.youtube.com` e `youtu.be`. Com `v` repetido no link, vale o último código válido.

| Link colado (exemplos com o vídeo `abcDEF123_-`; o que começa com `/` vem depois de `https://www.youtube.com`) | Resultado |
|---|---|
| `https://www.youtube.com/watch?v=abcDEF123_-` · com `http://`, sem `https://` ou sem `www.` · `/watch?list=PL1&v=abcDEF123_-&t=42s` | aceito |
| `https://m.youtube.com/watch?v=abcDEF123_-` · `https://music.youtube.com/watch?v=abcDEF123_-&si=x` · `https://youtu.be/abcDEF123_-?si=x` · `https://www.youtube.com/shorts/abcDEF123_-/` · `HTTPS://WWW.YOUTUBE.COM/watch?v=abcDEF123_-` com espaços nas pontas | aceito |
| `/playlist?list=PL1` · `/@canal` · `/channel/UC1` · `/results?search_query=x` · `/live/abcDEF123_-` · `/embed/abcDEF123_-` · `/watch` sem `v` | `LINK_INVALID` |
| código que não tem 11 caracteres entre letras, números, `_` e `-` · código sozinho · texto junto do link · vazio · mais de 500 caracteres | `LINK_INVALID` |
| `https://youtube.com.evil.com/watch?v=abcDEF123_-` · `https://www.youtube.com@evil.com/watch?v=abcDEF123_-` · `https://evil.com/youtu.be/abcDEF123_-` | `LINK_INVALID` |
| `https://www.youtube-nocookie.com/embed/abcDEF123_-` · `https://www.youtube.com:8080/watch?v=abcDEF123_-` · `ftp:` ou `javascript:` · `http://169.254.169.254/` | `LINK_INVALID` |

**Tela Buscar,** com a política `Guest`. O campo fica no fim da página, com ou sem texto pesquisado.

```text
GET /b/{slug}/buscar — com o bar ligado e a comanda sem bloqueio, ganha: campo "Colar link do YouTube" e botão "Pedir pelo link" (com data-once)
POST /b/{slug}/link (link) → AddByLinkAsync e, com o vídeo, IQueueModule.AddAsync → 303 /b/{slug}/fila?novo={id}
  | Buscar, com o link ainda no campo e o erro: LINK_INVALID ligado ao campo; os outros, inclusive os do pedido, no alto, em role="alert"
  status 429 quando o tipo é TooManyRequests, senão 422
GET /privacidade, seção "YouTube", ganha no fim: "O link que você cola também vai para o Google, do mesmo jeito, e some junto."
```

**Limpeza diária:** a tarefa da SPEC-0014 passa a apagar também os links ligados a comandas de noites que já acabaram. Vídeo que veio por link segue a regra das músicas de fora: 30 dias sem consulta e ele some.

**Design:** usa as peças que Buscar já tem (`Field`, `Button`, `Notice`); nenhum componente visual novo.

**Arquivos/módulos afetados:** ver `touches`. O leitor de links da planilha (SPEC-0015) serve de base, mas aqui o código sozinho não vale. Com o campo na tela, "Pedir pelo link" aparece em toda página Buscar dos E2E: os page objects de `tests/Juker.E2ETests/Pages/Guest/` passam a procurar "Pedir" pelo nome exato.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Link aceito | cada formato aceito da tabela | o vídeo certo é consultado | UT-01, IT-01, E2E-01 |
| Vídeo já conhecido | link de "Evidências", importada; vídeo de fora já consultado | a música volta sem consulta e sem gasto | IT-01, IT-02 |
| Link recusado | cada formato recusado da tabela | `LINK_INVALID`, sem chamada e sem gasto | UT-01, IT-01, IT-03, E2E-01 |
| Vídeo do link não serve | privado, removido, vetado ou que falhou na TV; 12 min com limite de 10 | `MEDIA_UNAVAILABLE`; `MEDIA_TOO_LONG` | IT-01 |
| Limite de links | 11º link novo da comanda na noite, mesmo depois de reiniciar | `LINK_LIMIT_REACHED`; vídeo conhecido ainda funciona; na noite seguinte, 10 de novo | IT-02, IT-03, IT-04 |
| Link sem resposta | 503 duas vezes; cota do `videos.list` no fim | `EXTERNAL_UNAVAILABLE` com o texto do link; nada gasto | IT-01, IT-02 |
| Busca sem cota | 403 `quotaExceeded` no `search.list` | o link continua funcionando | IT-01 |
| Mesmo vídeo ao mesmo tempo | duas comandas colam o mesmo link novo | as duas recebem a mesma música | IT-02 |
| Pedir pelo link | link válido; música que outra comanda já pediu | 303 para a fila com o pedido; Buscar com o texto do pedido recusado | IT-03, E2E-01 |
| Comanda bloqueada; bar desligado; sem chave | tela Buscar e envio direto | sem campo; `COMANDA_BLOCKED` ou `EXTERNAL_OFF`, sem chamada | UT-02, IT-03 |
| Aviso de privacidade | `/privacidade` | mostra a frase nova depois das da SPEC-0014 | IT-03 |
| Limpeza | 1 e 31 dias depois | some a ligação com a comanda; somem os dados do vídeo; o veto continua | IT-04 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | visitante sem sessão envia um link para `/b/rock/link` | 303 para `/b/rock` e nenhuma chamada; com sessão, o pedido entra | v5.0.0-8.2.1 | IT-03 |
| AB-02 | integracao | link que parece do YouTube e aponta para outro servidor ou para a rede interna | `LINK_INVALID` e nenhuma chamada sai; o link verdadeiro é aceito | v5.0.0-2.2.1 | UT-01, IT-01 |
| AB-03 | recurso-caro | a comanda 12 cola 30 links novos ao mesmo tempo | 10 consultas saem e 20 recebem `LINK_LIMIT_REACHED`; a comanda 7 continua colando | v5.0.0-2.4.1 | IT-02 |

### 6.3 Propriedades
Nenhuma — os formatos de link são uma lista fechada, provada caso a caso no UT-01.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — a tela Buscar e a busca no YouTube já são presas pelos testes da SPEC-0024 e da SPEC-0014, que continuam verdes sem mudar o que conferem.

### 7.2 Testes Unitários
- **UT-01** — Dado cada link da tabela da seção 6, quando é lido, então os aceitos devolvem `abcDEF123_-` e os recusados não devolvem nada.
- **UT-02** — Dado a tela Buscar no bUnit, quando o bar está ligado, com e sem texto pesquisado, então aparecem o campo "Colar link do YouTube" e o botão "Pedir pelo link"; com o bar desligado ou a comanda bloqueada, não aparecem.

### 7.3 Testes de Integração
- **IT-01** — Dado "Evidências" importada, quando a comanda 12 cola o link dela, então volta a música sem consulta; com um vídeo novo, há uma consulta e volta o vídeo com tipo Outro; privado, inexistente, vetado e marcado por `MarkUnplayableAsync` dão `MEDIA_UNAVAILABLE`; o de 12 minutos, `MEDIA_TOO_LONG`; 503 duas vezes e 403 `quotaExceeded` no `videos.list`, `EXTERNAL_UNAVAILABLE` com o texto do link; depois de um 403 `quotaExceeded` numa busca, um link novo ainda é consultado; `https://www.youtube.com@evil.com/watch?v=abcDEF123_-` e `http://169.254.169.254/` dão `LINK_INVALID` sem nenhuma chamada.
- **IT-02** — Dado a comanda 12 com 10 links livres, quando ela cola 2 inválidos, o de "Evidências", um que falha com 503 e depois 30 vídeos novos ao mesmo tempo, então dos 30 saem 10 consultas e 20 recebem `LINK_LIMIT_REACHED`; o de "Evidências" ainda funciona para ela, a comanda 7 cola um novo normalmente, e num segundo host sobre o mesmo banco a 12 continua sem links. Com a resposta presa até as duas chamadas chegarem, as comandas 20 e 21 colam o mesmo vídeo novo: as duas recebem a mesma música, com o mesmo `MediaId`.
- **IT-03** — Dado a comanda 12, quando envia `https://youtu.be/abcDEF123_-`, então recebe 303 para a fila com o pedido; `https://vimeo.com/1` volta com 422, o erro ligado ao campo por `aria-describedby` e o link ainda no campo; uma música que a comanda 7 já pediu volta com 422 e "Outra comanda já pediu essa música. Ela está na fila."; o 11º link responde 429 com o texto. Bloqueada, ou com o bar desligado por `SetEnabledAsync`, recebe 422 com o texto de cada caso, sem chamada. Sem sessão, 303 para `/b/rock` e nenhuma chamada. `/privacidade` traz a frase nova, inteira.
- **IT-04** — Dado 10 links da comanda 12, um deles de vídeo vetado no bar, quando `RunDailyJobsAsync` roda 1 e 31 dias depois, então no 1º nenhuma linha das tabelas do Catalog tem a comanda 12 e ela cola um link novo; no 31º, `FindAsync` devolve nulo para os 10 primeiros vídeos; colado de novo, o vetado dá `MEDIA_UNAVAILABLE`.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado a comanda 12 dentro do bar, em Chromium, quando cola `https://vimeo.com/1`, então vê "Esse link não é de um vídeo do YouTube."; quando cola `https://youtu.be/E2Evideo003?si=x`, vê "Pedido feito! É a 1ª da fila."; e a tela Buscar passa no axe com o erro à vista.

### 7.6 Outros
- N/A — a carga é limitada pelo número de links, e a acessibilidade está no E2E-01.

**Dublês e dados de teste:** módulos reais; bar, equipe e catálogo por `RunAdminAsync`. Nos IT, o servidor falso que a SPEC-0014 deixou em `tests/Juker.IntegrationTests/Catalog/`, programado por teste. Nos E2E, o de `tests/Juker.TestKit.E2E/FakeVideoApi/` passa a responder em `videos` também por `E2Evideo003` ("Canção de Fora Três", 4:39).

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006. Sem `YouTube:ApiKey`, nada muda para o cliente.
- **Dados/schema:** uma migration aditiva no Catalog, para os links da noite.
- **Compatibilidade:** `IExternalCatalog` só ganha um membro.
- **Observabilidade:** a chamada ao YouTube já é registrada pela SPEC-0014, sem o link nem a comanda.
- **Rollback:** reverter o merge (a migration aditiva pode ficar); para desligar sem reverter, a caixa do painel.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: leitor de links e módulo Catalog**
- [x] Red: UT-01, IT-01, IT-02 e IT-04 com a tag `SPEC-0046:<ID>`, falhando porque `AddByLinkAsync` ainda não faz nada
- [x] Green: leitor de links, migration, `AddByLinkAsync`, limpeza e `FakeExternalCatalog`
- [x] Refactor e validação (G2/G3)

**Fase 2: tela e jornada**
- [x] Red: UT-02, IT-03 e E2E-01 falhando porque o campo e a rota não existem
- [x] Green: campo, rota, frase em `/privacidade`, page objects e o vídeo novo no servidor falso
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 7/14: unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 44s 708ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 174ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 19 aviso(s)) — 609b4a8 | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:50.24); suítes afetadas 7/14: unit_catalog exit 0 (duration: 2s 375ms); web exit 0 (duration: 11s 262ms); it_produto exit 0 (duration: 5s 009ms); harness exit 0 (duration: 1m 45s 599ms); e2e exit 0 (duration: 7m 19s 430ms); arquitetura exit 0 (duration: 4s 151ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 19 aviso(s)); lint exit 0 () — 379de71 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 718ms) — 379de71 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 6e626a4 e cb159e3 (ACH-01 a ACH-03, minor, sem mudança no código) — 379de71 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:01:04.12); test exit 0 (duration: 7m 57s 102ms); test_integration exit 0 (duration: 7m 22s 037ms); test_e2e exit 0 (duration: 7m 13s 816ms); arch_test exit 0 (duration: 4s 180ms); security_scan exit 0 ([90m6:31PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 8dfd444 | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — d0649e6 (árvore suja) | 2026-12-27 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T19:53:35Z | review | minor | caso-de-borda-da-spec | Link com v repetido: vale o último código válido. A spec não diz qual vale; sem risco, sai sempre um código só de 11 caracteres |  |  |  |
| ACH-02 | 2026-12-27T19:53:36Z | review | minor | rollback-incompleto | Voltar à versão anterior deixa as linhas de pasted_links daquela noite (comanda e hora) até a versão nova voltar. O plano de rollback precisa mandar esvaziar a tabela |  |  |  |
| ACH-03 | 2026-12-27T21:06:41Z | review | minor | regra-fora-da-spec | Dois testes fixam regras que a seção 6 não diz: a vaga sem resposta volta em 1 minuto (a mesma das buscas) e resposta com dados estragados não gasta o link. Estão no Relatório de Entrega; escrever numa emenda |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
A tela Buscar ganhou o campo "Colar link do YouTube". O cliente cola o endereço de um vídeo e ele entra na fila como qualquer outra música. Cada comanda tem 10 links por noite; link de música que o Juker já conhece não gasta nenhum, e falha do YouTube devolve a vez. O campo some com o bar desligado ou a comanda bloqueada. `/privacidade` avisa que o link também vai para o Google.

### Como foi feito
Testes em `ed68be9`, `19b32ef`, `609b4a8`, `3bc4b0c` e `cb159e3`; esqueleto em `897cc04`; código em `9f51e91` e `6e626a4`.

- O endereço colado nunca é aberto: o Juker lê só o código do vídeo e o confere pela mesma consulta da busca no YouTube, com 5 s e uma nova tentativa.
- A vaga é reservada numa transação curta, antes da consulta, e devolvida se falhar. Nenhuma transação fica aberta enquanto o YouTube responde.
- Uma tabela nova, por migration aditiva: `catalog.pasted_links`, com bar, noite, comanda, hora e se houve resposta. Não guarda o link nem o vídeo.
- A gravação de vídeos de fora agora é uma só, usada pela busca e pelo link.
- Escolhas que a spec não dizia: resposta do YouTube com dados estragados conta como falha e não gasta o link; se o servidor cair no meio da consulta, a vaga volta em 1 minuto, como nas buscas.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Os aceitos devolvem `abcDEF123_-` e os recusados não devolvem nada | PASS | `YouTubeVideoLinkTests.cs`; CI 52174591119 do PR 52 |
| UT-02 | Aparecem o campo "Colar link do YouTube" e o botão "Pedir pelo link"; com o bar desligado ou a comanda bloqueada, não aparecem | PASS | `PastedLinkTests.cs`; CI 52174591119 do PR 52 |
| IT-01 | Volta a música sem consulta; com um vídeo novo, há uma consulta e volta o vídeo com tipo Outro; privado, inexistente, vetado e marcado por `MarkUnplayableAsync` dão… | PASS | `FakeExternalCatalogTests.cs`, `LinkFailureTests.cs`, `LinkTests.cs`; CI 52174591119 do PR 52 |
| IT-02 | Dos 30 saem 10 consultas e 20 recebem `LINK_LIMIT_REACHED`; o de "Evidências" ainda funciona para ela, a comanda 7 cola um novo normalmente, e num segundo host sobre… | PASS | `FakeExternalCatalogTests.cs`, `LinkFailureTests.cs`, `LinkLimitTests.cs`; CI 52174591119 do PR 52 |
| IT-03 | Recebe 303 para a fila com o pedido; `https://vimeo.com/1` volta com 422, o erro ligado ao campo por `aria-describedby` e o link ainda no campo; uma música que a… | PASS | `PastedLinkTests.cs`; CI 52174591119 do PR 52 |
| IT-04 | No 1º nenhuma linha das tabelas do Catalog tem a comanda 12 e ela cola um link novo; no 31º, `FindAsync` devolve nulo para os 10 primeiros vídeos; colado de novo, o… | PASS | `LinkCleanupTests.cs`; CI 52174591119 do PR 52 |
| E2E-01 | Vê "Esse link não é de um vídeo do YouTube."; quando cola `https://youtu.be/E2Evideo003?si=x`, vê "Pedido feito! É a 1ª da fila."; e a tela Buscar passa no axe com o… | PASS | `PastedLinkTests.cs`; CI 52174591119 do PR 52 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — 30 links novos ao mesmo tempo dão 10 consultas e 20 recusas (IT-02); resposta do YouTube limitada a 5 s (IT-01); sem rolagem lateral em 320, 390 e 1280 px (conferência do Implementer) e axe sem violação com o erro à vista (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — A spec não diz o que vale num link com `v` repetido; hoje, com dois, vale o segundo (ACH-01). Completar o plano de volta à versão anterior: esvaziar `catalog.pasted_links` ao reverter (ACH-02). Depois de um link recusado, Buscar volta sem o texto que estava pesquisado, porque o formulário do link só leva o link. A jornada em iPhone (WebKit) não roda nesta máquina.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 52, com merge commit.

### Pendências
A spec não diz o que vale num link com `v` repetido; hoje, com dois, vale o segundo (ACH-01). Completar o plano de volta à versão anterior: esvaziar `catalog.pasted_links` ao reverter (ACH-02). Depois de um link recusado, Buscar volta sem o texto que estava pesquisado, porque o formulário do link só leva o link. A jornada em iPhone (WebKit) não roda nesta máquina.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| texto | 2026-12-29 | Com `v` repetido vale o último código válido (ACH-01); vaga sem resposta volta em 1 minuto e resposta com dados estragados não gasta o link (ACH-03) | O texto passa a dizer o que o código já faz; nenhum comportamento muda | nenhuma | thomas, 2026-12-29 |
