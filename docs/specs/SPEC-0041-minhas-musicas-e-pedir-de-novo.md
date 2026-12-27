---
id: SPEC-0041
title: Minhas músicas e pedir de novo
tier: full
type: feature
user_facing: true
security: [acesso, dados-usuario]
status: implemented
created: 2026-12-24
parent: SPEC-0037
depends_on: [SPEC-0024, SPEC-0036]
consumes_contract: []
contract_version: 1
touches: [src/Modules/Queue/Juker.Modules.Queue/**, src/Modules/Queue/Juker.Modules.Queue.Contracts/**, tests/Juker.Modules.Queue.UnitTests/**, tests/Juker.IntegrationTests/Queue/**, src/Web/Juker.Web/Guest/**, src/Web/Juker.Web/wwwroot/css/guest.css, tests/Juker.Web.UnitTests/Guest/**, tests/Juker.IntegrationTests/Web/Guest/**, tests/Juker.E2ETests/Guest/**, tests/Juker.E2ETests/Pages/Guest/**, tests/Juker.Fakes/FakeQueue.cs, tests/Juker.IntegrationTests/Playback/ObservedQueue.cs, tests/Juker.IntegrationTests/Contracts/ModuleFakesTests.cs]
adrs: [ADR-0020, ADR-0022]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:7b7f49f9a8a5f1ac6cc1ce6fd30af95c46e705e9d61a150be1d62f5535768f71;emendas=1
---

# SPEC-0041 — Minhas músicas e pedir de novo

## 1. Visão Geral
O cliente ganha a aba "Minhas", com tudo o que aquele celular já pediu no bar nos últimos 30 dias. Quem gostou de uma música toca em "Pedir de novo" e ela entra na fila, sem procurar outra vez. Os limites da comanda continuam os mesmos.

## 2. Motivação & Escopo
**Motivação:** quem volta ao bar pede quase sempre as mesmas músicas. Hoje precisa lembrar o nome e buscar tudo de novo, de pé, no 4G.

**Objetivos (dentro do escopo):**
- Página "Minhas", com as músicas pedidas por este aparelho neste bar.
- Botão "Pedir de novo" em cada música de "Minhas".
- Recusa mostrada na própria "Minhas".

**Não-objetivos (fora do escopo):**
- Lista da comanda ou de vários aparelhos juntos: cada aparelho vê só o que ele pediu.
- Guardar por mais de 30 dias, favoritar ou apagar uma linha.
- Lembrar do aparelho por mais tempo: o código dele vence 30 dias depois de criado (SPEC-0024), e aí a lista recomeça vazia.
- Regras novas de limite ou de repetição: quem decide é o pedido comum.
- O botão em "Já passaram", na Fila: a música que acabou de tocar ainda seria recusada.

## 3. Dependências
- **Implementações necessárias:** SPEC-0036 (a primeira noite ensaiada) e SPEC-0024 (telas do cliente, cookie do aparelho e rota do pedido). Por elas chegam a SPEC-0018 (pedidos guardados com o aparelho e a cópia da música) e a SPEC-0015 (catálogo).
- **Contratos consumidos:** N/A — tudo o que esta spec usa vem de specs já implementadas.
- **Pré-requisitos externos:** N/A — nenhuma conta, chave ou serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O módulo Queue já guarda cada pedido por 30 dias, com o código do aparelho e uma cópia dos dados da música. As telas são páginas do servidor com formulário comum (ADR-0020), e o aparelho é um código aleatório num cookie de 30 dias (ADR-0022).

**Decisão:** `IQueueModule` ganha uma leitura por aparelho. A página "Minhas" mostra essa lista, e "Pedir de novo" envia o mesmo formulário de "Pedir", com um campo que diz que ele saiu de "Minhas".

**Justificativa:** nenhum dado novo é guardado, e um pedido repetido passa pelas mesmas regras de qualquer outro.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** guardar a lista no navegador (some ao limpar os dados e exigiria JavaScript); lista por comanda (o número da comanda é de outra pessoa na noite seguinte); rota própria para pedir de novo (duplicaria a do pedido).

**ADRs:** ADR-0020 (telas) e ADR-0022 (aparelho e sessão).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** a lista tem no máximo 50 músicas, seja qual for o histórico do aparelho — IT-01.
- **Segurança:** o aparelho e o bar vêm sempre da sessão, nunca do endereço ou do formulário — IT-02 e IT-03.
- **Privacidade e dados pessoais:** nenhum dado novo; pedido com mais de 30 dias não aparece, mesmo antes da limpeza diária — IT-02.
- **Disponibilidade e resiliência:** toque repetido em "Pedir de novo" não cria dois pedidos — IT-04.
- **Acessibilidade (UI):** cada botão tem nome com o título da música — UT-01; a página não tem violação do axe — E2E-01.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** `IQueueModule` ganha `ListByDeviceAsync`, existe a página `/b/{slug}/minhas` e o formulário de pedido ganha o campo opcional `origem`.
"Minhas" mostra o que este aparelho pediu neste bar nos últimos 30 dias, uma linha por música, a mais recente primeiro, até 50.
"Pedir de novo" é um pedido comum: mesmos limites, mesmos erros e a mesma resposta de "Pedir".
A recusa volta em "Minhas", com o texto do erro no alto.
Os textos entre aspas são finais e aparecem na tela letra por letra.

```csharp
// Juker.Modules.Queue.Contracts — IQueueModule ganha:
//   As músicas que este aparelho pediu neste bar nos últimos 30 dias, uma vez cada, a pedida por último primeiro.
Task<IReadOnlyList<MediaItem>> ListByDeviceAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken);
```

**`ListByDeviceAsync`**
- Entra todo pedido feito por este aparelho neste bar há 30 dias ou menos, de qualquer noite, comanda e fim: também o que ainda espera, o que toca, o que a própria pessoa tirou e o que esperava na virada da noite.
- Pedidos da mesma música (`MediaId`) viram uma linha só. Valem a hora e a cópia dos dados do pedido mais novo, com o `Playable` daquele dia, que a página não usa.
- Pedido feito por outro aparelho da mesma comanda não entra. Aparelho sem pedidos recebe lista vazia.

| Método | Rota | Acesso | Deu certo | Recusou |
|---|---|---|---|---|
| GET | `/b/{slug}/minhas` | `Guest` | 200, página "Minhas" | — |
| POST | `/b/{slug}/pedidos` (os campos de hoje e `origem`) | `Guest` | 303 `/b/{slug}/fila?novo={id}`, como hoje | com `origem=minhas`, 422 e "Minhas" com o texto do erro no alto, em `role="alert"` |

Sem `origem`, ou com outro valor, nada muda: a recusa aparece onde já aparecia.

**Página "Minhas"**
- O alto (nome do bar, comanda e "Sair") é o das outras páginas. A navegação de baixo passa a ter "Buscar", "Fila" e "Minhas" em todas as páginas de quem entrou.
- Título "Minhas músicas" e, abaixo, "O que este aparelho pediu aqui nos últimos 30 dias."
- No topo do conteúdo, as mesmas faixas de Buscar, com as mesmas regras.
- Cada música é um item igual ao de Buscar (miniatura, título, artista, duração e selo), com "Pedir de novo" no lugar de "Pedir". Música que já espera mostra "Na fila" e a que toca mostra "Tocando agora", as duas sem botão.
- Comanda bloqueada vê a lista sem nenhum botão.
- Nenhuma música: "Você ainda não pediu nada aqui."
- No fim, o crédito "Vídeos do YouTube". A página não se atualiza sozinha.

O nome acessível do botão é "Pedir de novo “{título}”". A lista não confere se a música ainda pode tocar. Quem responde é o pedido: por exemplo, "Essa música já passou pela TV há pouco. Tente de novo mais tarde." logo depois de tocar, ou "Essa música não está disponível agora." quando o bar a vetou.

**Design:** os componentes que Buscar e Fila já usam (`SongRow`, `Button`, `Notice`, `Badge`); nenhum componente visual novo. "Pedir de novo" usa `data-once`, da SPEC-0048. De 320 a 430 px sem rolagem lateral, com os três itens da navegação lado a lado.

**Arquivos/módulos afetados:** ver `touches`. O dublê da fila, em `tests/Juker.Fakes`, ganha o membro novo.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Pedido comum | formulário sem `origem`, recusado | a busca com o erro, como antes | CH-01 |
| Lista do aparelho | A, B e A de novo | A e B, uma linha cada, A primeiro | IT-01 |
| Todo pedido entra | esperando, tocando, tocado, pulado, falhou, tirado pelo bar e tirado pela pessoa | os sete aparecem | IT-01 |
| Lista cheia | 51 músicas diferentes | as 50 mais recentes | IT-01 |
| Prazo | pedido de 29 dias, que esperava na virada; de 31 dias | aparece; não aparece | IT-02 |
| Só este aparelho e este bar | outro aparelho da mesma comanda; outro bar; outra comanda no mesmo aparelho | não entra; não entra; entra | IT-02 |
| Página "Minhas" | músicas livres, uma na fila e uma tocando | "Pedir de novo", "Na fila" e "Tocando agora" | UT-01, IT-03 |
| Sem pedidos | aparelho novo | "Você ainda não pediu nada aqui." | UT-01, E2E-01 |
| Comanda bloqueada | abre "Minhas" | lista sem botões e o texto de bloqueio | UT-01, IT-03 |
| Pedir de novo | música livre | 303 para a Fila com "Pedido feito! É a 1ª da fila." | IT-04, E2E-01 |
| Toque repetido | o mesmo envio duas vezes | dois 303 com o mesmo `{id}` e um pedido na fila | IT-04 |
| Recusa | pedidos pausados; música vetada; tocada há pouco; quarta da comanda | 422, "Minhas" com o texto do módulo | IT-04, E2E-01 |
| `origem` desconhecida | `origem=xyz` | 422, a busca com o texto | IT-04 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | abrir `/b/rock/minhas` sem ter entrado, ou com a sessão do bar `samba` | 303 `/b/rock`, sem nenhuma música na resposta; com entrada válida, 200 | v5.0.0-8.2.1 | IT-05 |
| AB-02 | acesso | a comanda bloqueada envia "Pedir de novo" direto | 422 com o texto de bloqueio e a fila igual; desbloqueada, o pedido entra | v5.0.0-8.2.1 | IT-04 |
| AB-03 | acesso | passar do limite da comanda pedindo de novo | o quarto pedido é recusado; com uma vaga aberta, entra | v5.0.0-2.2.1 | IT-04 |
| AB-04 | dados-usuario | ver o que outro aparelho pediu, com `deviceId` dele no endereço | parâmetro ignorado: vem só a lista do próprio aparelho | v5.0.0-8.2.2 | IT-02, IT-03 |
| AB-05 | dados-usuario | título de música com `<script>` | aparece como texto | v5.0.0-1.2.1 | IT-03 |
| AB-06 | dados-usuario | achar na lista um pedido de mais de 30 dias | não aparece, mesmo que a limpeza ainda não tenha rodado; o de 29 dias aparece | regra do produto | IT-02 |

### 6.3 Propriedades
Nenhuma — a lista é um filtro com uma linha por música, e os casos do IT-01 e do IT-02 cobrem todas as bordas.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- **CH-01** — Dado a busca `evidencias` na tela, quando o pedido sem `origem` é recusado por cada motivo, então a resposta é 422 com a mesma busca e o texto do módulo (guarda: passa antes da mudança). O teste já existe (o do pedido recusado, na SPEC-0024) e ganha também a tag `SPEC-0041:CH-01`.

### 7.2 Testes Unitários
- **UT-01** — Dado uma música de cada `MediaKind`, uma que espera e uma que toca, quando "Minhas" é desenhada, então as livres têm "Pedir de novo" com o nome acessível "Pedir de novo “{título}”", as outras duas mostram "Na fila" e "Tocando agora" sem botão, e o selo é o do tipo (nenhum em `Other`). Para comanda bloqueada não há botão nenhum. Sem músicas, aparece "Você ainda não pediu nada aqui."

### 7.3 Testes de Integração
- **IT-01** — Dado um aparelho que pediu A, B e de novo A, com o título de A trocado no catálogo entre os dois pedidos, quando `ListByDeviceAsync` é lida com limite 50, então traz A, com o título novo, e B. Dado sete músicas, uma em cada situação (esperando, tocando, tocada, pulada, falhou, tirada pelo bar e tirada pela própria pessoa), então as sete aparecem. Dado 51 músicas diferentes, então vêm as 50 mais recentes; com limite 2, as duas mais recentes.
- **IT-02** — Dado um pedido do aparelho A de 31 dias, sem a limpeza diária ter rodado, e outro de 29 dias, feito com a comanda 30 e ainda esperando quando a noite virou, quando A entra hoje com a comanda 12, então a lista traz só o de 29 dias. O pedido do aparelho B, também da comanda 12, e o pedido de A no bar `samba` não aparecem; B recebe só o dele.
- **IT-03** — Dado três músicas pedidas pelo aparelho A, uma livre com `<script>alert(1)</script>` no título, uma na fila e uma tocando, outra música pedida pelo aparelho B da mesma comanda e os pedidos pausados, quando A abre `/b/rock/minhas?deviceId={id do aparelho B}`, então vê só as próprias três, da mais nova para a mais antiga, com "Pedir de novo", "Na fila" e "Tocando agora", o título como texto, a faixa "O bar pausou os pedidos por enquanto.", os três itens da navegação e "Vídeos do YouTube". Com a comanda bloqueada, a página traz o texto de bloqueio e nenhum botão de pedir.
- **IT-04** — Dado uma música que o aparelho já pediu e que pode tocar, quando ele envia o pedido duas vezes com `origem=minhas`, então recebe dois 303 `/b/rock/fila?novo={id}` com o mesmo id, e a fila tem um pedido. Quando o pedido é recusado (pedidos pausados, comanda bloqueada, música vetada, tocada há pouco, quarta da comanda), então `origem=minhas` responde 422 com "Minhas músicas" e o texto do módulo em `role="alert"`, `origem=xyz` responde 422 com a busca, e a fila fica igual. Depois de desbloquear a comanda e de abrir uma vaga, o pedido entra.
- **IT-05** — Dado os bares `rock` e `samba` e uma sessão em `samba`, quando `/b/rock/minhas` é aberta sem sessão, com a sessão de `samba` e com uma sessão de `rock`, então as respostas são 303 `/b/rock`, 303 `/b/rock` e 200.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando com `--repeat-minutes 5`, "Evidências" no catálogo, sem playlist da casa, e a TV de mentira, quando a comanda 12, em Chromium, entra e abre "Minhas", então vê "Você ainda não pediu nada aqui." Ela pede "Evidências", a TV toca e avisa o fim; em "Minhas", "Pedir de novo" mostra, na própria página, "Essa música já passou pela TV há pouco. Tente de novo mais tarde."; com o relógio 5 min adiante, ela toca outra vez em "Pedir de novo" e vê "Pedido feito! É a 1ª da fila." O axe não acha violação em "Minhas" com a lista.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade além do axe do E2E-01.

**Dublês e dados de teste:** nenhum módulo falso; bar, regras e catálogo por `RunAdminAsync` (`venue` e `import-catalog --file -`), pedidos por `IQueueModule.AddAsync`, veto por `ICatalogModule.SetBannedAsync` e bloqueio por `IComandaBlocks`. Os pedidos antigos são feitos primeiro, com pelo menos um minuto entre um e outro, e o relógio falso só anda para a frente. Para passar de 3 pedidos, o teste tira cada um com `RemoveOwnAsync` antes do seguinte. Os textos são comparados depois de `WebUtility.HtmlDecode`, com `AllowAutoRedirect` desligado. No E2E cada caso cria o próprio bar e importa "Evidências" com um artista de nome único, porque o catálogo é um só para todos os bares. A TV é o `TestTv`: o teste chama `AdvanceClockAsync` com 5 s antes de avisar o fim, porque o servidor ignora fim antes disso, e o Playwright responde às miniaturas de `i.ytimg.com` com uma imagem local.

**Ambiente de execução:** local com Docker e CI; o E2E roda em Chromium.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** nenhuma tabela nova; no máximo um índice, em migration aditiva.
- **Compatibilidade:** o formulário de pedido sem `origem` continua igual, e a lista já nasce com os pedidos dos últimos 30 dias.
- **Observabilidade:** N/A — o host já registra requisição e erro.
- **Rollback:** reverter o merge; a migration aditiva pode ficar.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: a lista do aparelho**
- [x] Red: IT-01 e IT-02 com a tag `SPEC-0041:<ID>`, falhando porque `ListByDeviceAsync` não existe
- [x] Green: a leitura no módulo Queue e o membro novo no dublê
- [x] Refactor e validação (G2/G3)

**Fase 2: página e botão**
- [x] CH-01: pôr a tag `SPEC-0041:CH-01` no teste que já existe e vê-lo passar antes da mudança
- [x] Red: UT-01, IT-03, IT-04 e IT-05 falhando pelo motivo certo
- [x] Green: página "Minhas", navegação com três itens e campo `origem`
- [x] Refactor e validação (G2/G3)

**Fase 3: jornada**
- [x] Red: E2E-01 com o page object de "Minhas", falhando no primeiro passo que falta
- [x] Green: ajustes de foco, contraste e largura até passar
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 5/14: unit_queue exit 0 (verde: duration: 4s 817ms); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 910ms) — e9a5e75 | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:53.00); suítes afetadas 6/14: unit_queue exit 0 (duration: 5s 068ms); web exit 0 (duration: 11s 233ms); it_produto exit 0 (duration: 4s 679ms); e2e exit 0 (duration: 6m 47s 100ms); arquitetura exit 0 (duration: 3s 794ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 17 aviso(s)); lint exit 0 () — b6b0f01 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 773ms) — b6b0f01 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em b6b0f01 (nenhum achado em aberto) — 79863f6 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:52.72); test exit 0 (duration: 7m 13s 654ms); test_integration exit 0 (duration: 6m 46s 460ms); test_e2e exit 0 (duration: 6m 46s 978ms); arch_test exit 0 (duration: 3s 710ms); security_scan exit 0 ([90m7:07AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 0c9a590 | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 68c1b40 (árvore suja) | 2026-12-27 |

### Histórico de reprovações
- G1 FAIL 2026-12-27 — verify G1: PASS; suítes afetadas 6/14: unit_queue exit 0 (verde: duration: 4s 544ms); web exit 0 (verde: duration: 10s 827ms); it_produto exit 0 (verde: duration: 4s 739ms); e2e exit 0 (verde: duration: 6m 46s 115ms); arquitetura exit 0 (verde: duration: 4s 702ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 16 aviso(s)); HEAD já verde: rode com --at 8884be3 (último commit red) — ec5b475
- G1 PASS 2026-12-27 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|
| IMP-01 | 2026-12-27 | G1 | spec | O verify cobra um teste SPEC-0041:IT-06 que não existe no plano: ele lê todo ID da seção 7, e o CH-01 cita SPEC-0024:IT-06. A seção 7 faz parte do contrato aprovado; trocar a citação pede uma emenda. Texto proposto: 'O teste já existe (o do pedido recusado, na SPEC-0024) e ganha também a tag SPEC-0041:CH-01.' Nenhuma regra, teste ou código muda. | verify com todos os testes commitados (e9a5e75): é o único FAIL. Não pus uma tag falsa nem mudei o verificador. | thomas | Emenda de 2026-12-27 — texto do CH-01, aprovada por thomas no chat | 2026-12-27 |

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T05:51:07Z | review | major | teste-que-nao-prova | Nenhum teste segura o filtro de aparelho na subconsulta do pedido mais novo (ListByDeviceHandler.cs:23): sem ele, a música some de Minhas quando outro celular pede a mesma. O código está certo. | teste:tests/Juker.IntegrationTests/Queue/DeviceSongsTests.cs | O_pedido_mais_novo_de_outro_aparelho_ou_de_outro_bar_nao_tira_a_musica_da_lista (8884be3): falha com a subconsulta sobre todos os pedidos (manual) | 2027-06-25 |
| ACH-02 | 2026-12-27T05:51:08Z | review | minor | teste-que-nao-prova | Nenhum teste prova que o limite da lista vale depois de juntar os pedidos da mesma música (ListByDeviceHandler.cs:23-25). O código está certo. | teste:tests/Juker.IntegrationTests/Queue/DeviceSongsTests.cs | O_limite_conta_musicas_e_nao_pedidos (8884be3): falha com o limite antes de juntar (manual) | 2027-06-25 |
| ACH-03 | 2026-12-27T09:26:58Z | ci | major | teste-faltando | Cobertura das linhas novas em 60% (mínimo 80%): nenhum teste usa a lista do aparelho do FakeQueue (tests/Juker.Fakes/FakeQueue.cs, 107-120) | teste:tests/Juker.IntegrationTests/Contracts/ModuleFakesTests.cs | b6b0f01: FakeQueue_lista_as_musicas_do_aparelho_neste_bar_uma_vez_cada_por_30_dias passa e falha em cada uma de 7 quebras feitas no dublê (ordem, aparelho, bar, 30 dias, borda dos 30 dias, repetida, limite); releitura independente APPROVED (manual) | 2027-06-25 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O cliente ganhou a aba "Minhas", com as músicas que aquele celular pediu no bar nos últimos 30 dias, até 50, uma linha por música. "Pedir de novo" põe a música na fila sem procurar outra vez, com os mesmos limites de um pedido comum. A recusa aparece na própria "Minhas". Cada aparelho vê só o que ele mesmo pediu.

### Como foi feito
Testes em `a2e8c83`, `e9a5e75`, `02d4a4b`, `8884be3` e `b6b0f01`; esqueleto em `d9cefbc`; código em `96e58e0` e `e87f9c4`.

- `ListByDeviceAsync` faz uma consulta só: fica o pedido mais novo de cada música, com ordem e limite no banco. O bar e o aparelho vêm sempre da sessão.
- A página reusa os componentes de Buscar, e o formulário é o mesmo do pedido, com o campo `origem`.
- Sem índice novo e sem migration: a consulta leva cerca de 2 ms com 12 mil pedidos, a página não se atualiza sozinha, e a limpeza de 30 dias limita a tabela.
- Emenda de texto no CH-01: a citação de um teste da SPEC-0024 fazia o verificador cobrar um teste que não existe (IMP-01).

A primeira CI do PR 47 reprovou a cobertura das linhas novas (60%, mínimo 80%): nenhum teste usava a lista do aparelho no `FakeQueue`. O teste entrou em `b6b0f01` (ACH-03).

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | A resposta é 422 com a mesma busca e o texto do módulo (guarda: passa antes da mudança). O teste já existe (o do pedido recusado, na SPEC-0024) e ganha também a tag… | PASS | `RequestTests.cs`; CI 52092537411 do PR 47 |
| UT-01 | As livres têm "Pedir de novo" com o nome acessível "Pedir de novo “{título}”", as outras duas mostram "Na fila" e "Tocando agora" sem botão, e o selo é o do tipo… | PASS | `MySongsPageTests.cs`; CI 52092537411 do PR 47 |
| IT-01 | Traz A, com o título novo, e B. Dado sete músicas, uma em cada situação (esperando, tocando, tocada, pulada, falhou, tirada pelo bar e tirada pela própria pessoa),… | PASS | `ModuleFakesTests.cs`, `DeviceSongsTests.cs`; CI 52092537411 do PR 47 |
| IT-02 | A lista traz só o de 29 dias. O pedido do aparelho B, também da comanda 12, e o pedido de A no bar `samba` não aparecem; B recebe só o dele | PASS | `ModuleFakesTests.cs`, `DeviceSongsTests.cs`; CI 52092537411 do PR 47 |
| IT-03 | Vê só as próprias três, da mais nova para a mais antiga, com "Pedir de novo", "Na fila" e "Tocando agora", o título como texto, a faixa "O bar pausou os pedidos por… | PASS | `MySongsTests.cs`; CI 52092537411 do PR 47 |
| IT-04 | Recebe dois 303 `/b/rock/fila?novo={id}` com o mesmo id, e a fila tem um pedido. Quando o pedido é recusado (pedidos pausados, comanda bloqueada, música vetada,… | PASS | `MySongsTests.cs`; CI 52092537411 do PR 47 |
| IT-05 | As respostas são 303 `/b/rock`, 303 `/b/rock` e 200 | PASS | `MySongsTests.cs`; CI 52092537411 do PR 47 |
| E2E-01 | Vê "Você ainda não pediu nada aqui." Ela pede "Evidências", a TV toca e avisa o fim; em "Minhas", "Pedir de novo" mostra, na própria página, "Essa música já passou… | PASS | `MySongsTests.cs`; CI 52092537411 do PR 47 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — lista de no máximo 50 músicas (IT-01 e IT-03); 2,1 ms no Postgres com 12 mil pedidos e um aparelho com mil (medida da revisão, num clone); sem rolagem lateral em 320, 390 e 430 px (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Música de fora que já saiu do catálogo continua na lista com o botão, e pedir responde "Não achamos essa música.", como o contrato diz. A jornada em iPhone (WebKit) não roda nesta máquina.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 47, com merge commit.

### Pendências
Música de fora que já saiu do catálogo continua na lista com o botão, e pedir responde "Não achamos essa música.", como o contrato diz. A jornada em iPhone (WebKit) não roda nesta máquina.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 1 | 2026-12-27 | Só o texto do CH-01: a citação do teste da SPEC-0024 passa a ser por extenso. Nenhuma regra, teste ou código muda | O verify lê todo ID da seção 7 como teste desta spec e cobrava um IT-06 que não existe (IMP-01) | nenhuma | thomas, 2026-12-27 |
