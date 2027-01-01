---
id: SPEC-0054
title: Busca que aparece enquanto digita
tier: full
type: feature
user_facing: true
security: [acesso, recurso-caro]
status: implemented
created: 2026-12-30
parent: SPEC-0053
depends_on: []
consumes_contract: []
contract_version: 1
touches: ["src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "tests/Juker.Web.UnitTests/Guest/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "src/Web/Juker.Web/wwwroot/js/guest/**", "tests/Juker.Web.UnitTests/Js/**", "src/Modules/Catalog/Juker.Modules.Catalog/CatalogFacade.cs", "src/Modules/Catalog/Juker.Modules.Catalog/Features/SearchSongs/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/ICatalogModule.cs", "src/Juker.Host/Testing/E2ETestingSupport.cs", "tests/Juker.IntegrationTests/Catalog/CatalogShortcuts.cs", "tests/Juker.IntegrationTests/Catalog/SearchMissTests.cs", "tests/Juker.Fakes/**", "tests/Juker.IntegrationTests/Contracts/**", "tests/Juker.IntegrationTests/Playback/**"]
adrs: [ADR-0020, ADR-0021, ADR-0027]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-30
approved_via: chat
approved_contract: sha256:4d86250450b5508b81fbdcf3dcea1bc75947a249767cfb9ff375a44497cf459e;emendas=0
---

# SPEC-0054 — Busca que aparece enquanto digita

## 1. Visão Geral
Na tela Buscar, as músicas aparecem enquanto a pessoa digita, sem tocar em "Buscar". A busca é só no catálogo do bar. Procurar no YouTube continua num botão, porque gasta uma das buscas da comanda.

## 2. Motivação & Escopo
**Motivação:** no teste em casa, tocar no botão a cada tentativa cansou.

**Objetivos (dentro do escopo):**
- Lista que muda 400 ms depois da última tecla.
- Endereço da página acompanhando o texto, para "Voltar" e recarregar mostrarem a mesma busca.
- Texto pela metade fora da lista "Procuraram e não acharam" e do log.

**Não-objetivos (fora do escopo):**
- Procurar no YouTube ao digitar: são 100 buscas por dia para o Juker inteiro.
- Mudar quais músicas o texto acha, a ordem ou o limite de 20 (SPEC-0015).
- Completar a palavra ou sugerir textos.

## 3. Dependências
- **Implementações necessárias:** N/A — tela Buscar (SPEC-0024), busca (SPEC-0015), buscas sem resultado (SPEC-0039), karaokê (SPEC-0017) e link (SPEC-0046) já estão prontos.
- **Contratos consumidos:** N/A — tudo já implementado.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Buscar é uma página do servidor com formulário GET. O padrão de trecho é `GET /b/{slug}/fila/trecho`, com `QueueFragment.razor` e `js/live.js`.

**Decisão:** a lista vira o componente `SearchFragment.razor`, usado pela página e por uma rota nova de trecho. Um módulo pequeno, `js/guest/search.js`, pede o trecho e troca a lista.

**Justificativa:** a página e o trecho usam a mesma regra e o mesmo HTML; sem JavaScript, tudo continua como hoje.

**Desvio do padrão existente:** novo jeito de trocar um pedaço da tela, coberto pelo ADR-0027.

**Alternativas descartadas:** mandar o catálogo inteiro para o celular (repete a regra em JavaScript); usar o `live.js` (ele pergunta de tempos em tempos, e não quando a pessoa digita).

**ADRs:** ADR-0020 (telas), ADR-0021 (trecho ao vivo) e ADR-0027 (trecho que responde a quem digita).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** no máximo um pedido em andamento por celular; o novo cancela o anterior — UT-01 e E2E-01.
- **Segurança:** o trecho exige a sessão da comanda, como a página — IT-03.
- **Privacidade e dados pessoais:** nenhum dado novo; menos texto digitado vai para o log do que se cada pausa contasse — IT-02.
- **Disponibilidade e resiliência:** sem conexão, a lista anterior fica na tela com um aviso, e o botão "Buscar" continua valendo — UT-01 e E2E-02.
- **Acessibilidade (UI):** o foco não sai do campo; o leitor de tela ouve quantas músicas apareceram; sem violação do axe — UT-02 e E2E-01.
- **Custo:** nenhuma chamada ao YouTube ao digitar — IT-01.

## 6. Artefato A — Contrato
**Interface:** a tela Buscar passa a mostrar o resultado 400 ms depois da última tecla, sem mudar de página.
A lista vem pronta do servidor, por uma rota de trecho que só lê e nunca chama o YouTube.
O botão "Buscar" e a página sem JavaScript continuam iguais.
Só conta como busca sem resultado o texto enviado pelo botão ou parado por 3 s.
Os textos entre aspas são finais.

```csharp
// Juker.Modules.Catalog.Contracts, ICatalogModule: SearchAsync ganha countMiss (os dublês acompanham)
// Com countMiss falso, a busca sem resultado não vai para o log nem para "Procuraram e não acharam".
Task<IReadOnlyList<MediaItem>> SearchAsync(
    VenueId venue, string text, bool karaokeOnly, bool countMiss, CancellationToken cancellationToken);
```

```text
GET /b/{slug}/buscar/trecho?q=…&parou=1   política Guest → 200, só o SearchFragment, com Cache-Control: no-store
    parou=1 → countMiss verdadeiro; ausente ou outro valor → falso
GET /b/{slug}/buscar?q=…                  como hoje, com countMiss verdadeiro
```

**O que está no trecho:** as sugestões da casa ou a lista, o texto de nada achado e o botão do YouTube com a contagem de buscas. Texto com menos de 2 caracteres traz as sugestões, como na página. O modo karaokê, o bloqueio da comanda e o que está na fila valem como na página.

**O que fica fora do trecho:** o campo de busca, o "Modo karaokê" e o campo "Colar link do YouTube". Um link já digitado não se perde.

**No navegador (`js/guest/search.js`):**
- A cada mudança do campo, espera 400 ms. Se o texto, sem os espaços das pontas, é o mesmo que já está na tela, não pergunta.
- Só entra a resposta do último texto digitado. A lista não troca enquanto um botão dela está sendo tocado; troca depois.
- Junto com a lista, mudam o endereço (`/b/{slug}/buscar?q=…`, sem criar uma entrada nova no histórico) e o texto que o "Modo karaokê" leva.
- Se a lista veio sem música e o texto fica 3 s parado, pergunta de novo com `parou=1`, uma vez por texto.
- Resposta 401 ou redirecionamento abre `/b/{slug}/buscar?q=…`, que leva à entrada. Qualquer outra falha, ou 10 s sem resposta, mostra "Sem conexão. Toque em Buscar para tentar de novo." e mantém a lista; o aviso some na resposta boa seguinte.
- Enter e o botão "Buscar" abrem a página, como hoje.

**Para o leitor de tela:** uma linha com `role="status"`, fora do trecho, recebe "1 música", "N músicas" ou "Nenhuma música". O texto vem pronto do servidor, no atributo `data-resumo` do trecho; com as sugestões, vem vazio.

**Design:** nenhum componente visual novo. A linha do leitor de tela não aparece para quem vê.

**Arquivos/módulos afetados:** ver `touches`. Quem já chama `SearchAsync` passa `countMiss` verdadeiro. `SearchScreen`, dos E2E, ganha o jeito de digitar sem tocar no botão. No G7, o `AGENTS.md` passa a citar o ADR-0027 onde diz que não existe outro mecanismo de atualização.

**Liberdade de implementação:** nomes internos, CSS e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Aparece ao digitar | "evid", sem tocar no botão | "Evidências" na lista, foco no campo, endereço com `?q=evid` | E2E-01 |
| Mesmo resultado da página | o mesmo texto na página e no trecho, com karaokê ligado e desligado | a mesma lista | IT-01 |
| Texto curto ou apagado | "e"; campo vazio | sugestões da casa | UT-01, IT-01 |
| Texto igual | só um espaço a mais no fim | nenhuma pergunta | UT-01 |
| Resposta fora de ordem | a de "evi" chega depois da de "evidencias" | fica a de "evidencias" | UT-01, E2E-01 |
| Dedo no botão | resposta chega com "Pedir" sendo tocado | a lista não muda nesse momento | UT-01 |
| Nada achado | "wando" | o texto de hoje e o botão do YouTube, se o bar aceita | UT-02, IT-01 |
| Texto pela metade | trecho sem `parou`, sem resultado | nada no log nem em "Procuraram e não acharam" | IT-02 |
| Texto parado ou enviado | `parou=1`; página com `?q=` | conta uma vez cada | IT-02 |
| Karaokê com texto digitado | digitar e tocar em "Modo karaokê" sem buscar | a mesma busca, só com karaokê | E2E-01 |
| Sem conexão | rede fora ao digitar; depois volta | aviso e lista anterior; o aviso some | UT-01, E2E-02 |
| Sessão acabou | 401 ou redirecionamento no trecho | abre a página, que leva à entrada | UT-01, IT-03 |
| Sem JavaScript | digitar e tocar em "Buscar" | funciona como hoje | E2E-02 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | pedir o trecho sem ter entrado no bar, ou com a sessão de outro bar | 303 para a entrada, sem nenhuma música; com a sessão certa, 200 | v5.0.0-8.2.1 | IT-03 |
| AB-02 | recurso-caro | pedir o trecho com 30 textos diferentes para gastar as buscas do YouTube | nenhuma chamada sai e a comanda continua com 5 buscas; o botão ainda busca | v5.0.0-2.4.1 | IT-01 |

### 6.3 Propriedades
Nenhuma — a regra de busca não muda, e as decisões do navegador são poucas e estão todas no UT-01.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — a página Buscar já é presa pelos testes da SPEC-0024, da SPEC-0014 e da SPEC-0017, que continuam verdes sem mudar o que conferem.

### 7.2 Testes Unitários
- **UT-01** — Dado as funções puras de `search.js` no Jint, quando o texto muda de "evid" para "evid ", então não há pergunta; para "evide", há; para "e" ou vazio, a pergunta é a das sugestões. Dado uma resposta 200, então ela entra se é do último texto, é descartada se é de um texto antigo e espera se um botão da lista está sendo tocado; 0 e 401 abrem a página; 500 e rede fora mostram o aviso.
- **UT-02** — Dado `SearchFragment` no bUnit, quando há 1, 3 e nenhuma música, então `data-resumo` é "1 música", "3 músicas" e "Nenhuma música", e sem texto é vazio; sem música, aparecem o texto de nada achado e "Não achou? Procurar no YouTube" só com o bar ligado; o campo do link não está no trecho.

### 7.3 Testes de Integração
- **IT-01** — Dado "Evidências" em clipe e em karaokê, uma playlist da casa e o YouTube falso, quando a comanda 12 pede o trecho com "evidencias", com "e" e sem texto, com o modo karaokê desligado e ligado, então cada resposta traz as mesmas músicas da página, sem cabeçalho nem campo de link e com `no-store`; depois de 30 textos diferentes, nenhuma chamada chegou ao YouTube, `CountSearchesLeftAsync` é 5, e o botão "Não achou? Procurar no YouTube" ainda busca.
- **IT-02** — Dado o catálogo sem "wando", quando o trecho recebe "wan", "wand" e "wando" sem `parou`, e `parou=x`, então `ListSearchMissesAsync` fica vazia e o log não tem os textos; com `parou=1` e "wando", a conta é 1; pela página com `?q=wando`, passa a 2.
- **IT-03** — Dado o trecho do bar `rock`, quando é pedido sem sessão e com a sessão do bar `samba`, então responde 303 para a entrada do bar, sem nenhuma música; com a sessão certa, 200.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado a comanda 12 em Buscar, em Chromium, quando digita "evid" sem tocar no botão, então "Evidências" aparece, o foco continua no campo e o endereço tem `?q=evid`; com a resposta de "evi" segurada pelo teste até depois da de "evidencias", a lista final é a de "evidencias"; quando toca em "Modo karaokê", o campo tem "evidencias" e só a versão karaokê aparece; quando toca em "Pedir", vê "Pedido feito! É a 1ª da fila.". A tela passa no axe com a lista trocada.
- **E2E-02** — Dado a comanda 12 em Buscar com uma lista na tela, quando a rede cai e ela digita, então vê "Sem conexão. Toque em Buscar para tentar de novo." e a lista anterior; quando a rede volta e ela digita de novo, o aviso some. Dado o navegador sem JavaScript, quando ela digita "evidencias" e toca em "Buscar", então vê "Evidências".

### 7.6 Outros
- N/A — a busca com 5.000 músicas já tem teste de tempo na SPEC-0015 e não muda.

**Dublês e dados de teste:** módulos reais; bar e catálogo por `RunAdminAsync`; YouTube pelo servidor falso da SPEC-0014. A espera de 400 ms e a de 3 s ficam em constantes do módulo; os testes esperam pela condição na tela, nunca por tempo fixo.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela muda.
- **Compatibilidade:** página aberta antes da atualização continua com o botão.
- **Observabilidade:** o log "Busca sem resultado" continua, agora só para texto parado ou enviado.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: trecho no servidor**
- [x] Red: UT-02, IT-01, IT-02 e IT-03 com a tag `SPEC-0054:<ID>`, falhando porque a rota do trecho e `countMiss` não existem
- [x] Green: `SearchFragment`, rota do trecho, `countMiss` e dublês
- [x] Refactor e validação (G2/G3)

**Fase 2: digitar no navegador**
- [x] Red: UT-01, E2E-01 e E2E-02 falhando porque `search.js` não existe
- [x] Green: `js/guest/search.js`, linha do leitor de tela e page object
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: unit_catalog exit 0 (verde: duration: 2s 336ms); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 487ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 20 aviso(s)) — 2502d5e | 2026-12-30 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:16.63); suítes afetadas 6/14: unit_catalog exit 0 (duration: 2s 678ms); web exit 0 (duration: 11s 745ms); it_produto exit 0 (duration: 4s 787ms); e2e exit 0 (duration: 7m 36s 295ms); arquitetura exit 0 (duration: 4s 677ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 20 aviso(s)); lint exit 0 () — 352bf57 | 2026-12-30 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 220ms) — 352bf57 | 2026-12-30 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em a0b117b, 0 graves; 3 dos 5 pontos pequenos corrigidos com teste e 2 aceitos — a0b117b | 2026-12-30 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:06.39); test exit 0 (duration: 10m 02s 163ms); test_integration exit 0 (duration: 9m 38s 055ms); test_e2e exit 0 (duration: 7m 41s 772ms); arch_test exit 0 (duration: 4s 181ms); security_scan exit 0 ([90m2:22PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 9e36f5c | 2026-12-30 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-30 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2026-12-30 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 08d9a42 | 2026-12-30 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-30T16:28:28Z | review | minor | spec-lacuna | search.js, Modo karaokê: tocar antes de a lista nova chegar manda o texto antigo e perde o digitado. O mapa pede "a mesma busca". A corrigir: copiar o campo no envio do formulário. | teste:tests/Juker.E2ETests/Guest/TypingTests.cs | TypingTests: vermelho em 3cc28d6 (6 de 8), verde em a0b117b (8 de 8). (manual) | 2027-06-28 |
| ACH-02 | 2026-12-30T16:28:29Z | review | minor | spec-lacuna | search.js e InsideEndpoints: recarregar a página, ou voltar sem o cache do navegador, com um texto pela metade no endereço conta a busca sem resultado, porque GET /buscar conta como hoje. Aceito: é raro e só afeta a lista "Procuraram e não acharam". |  |  |  |
| ACH-03 | 2026-12-30T16:28:29Z | review | minor | dado-pessoal-no-log | deploy/Caddyfile, fora desta spec: com o Juker fora do ar, o log de erro do Caddy guarda o texto da busca no uri, sem endereço de rede. Já acontecia em /buscar. |  |  |  |
| ACH-04 | 2026-12-30T16:28:29Z | review | minor | regra-sem-teste | search.js: nenhum teste de navegador prende o botão segurado enquanto a lista chega nem a sessão encerrada. A corrigir com dois testes E2E. | teste:tests/Juker.E2ETests/Guest/TypingTests.cs | Testes do dedo em Pedir e da sessão encerrada: falham com #isBusy sempre falso e com open sem efeito, um defeito por vez; verdes em a0b117b. (manual) | 2027-06-28 |
| ACH-05 | 2026-12-30T16:28:29Z | review | minor | resposta-inesperada | search.js: resposta 200 sem data-resumo (página de login do Wi-Fi) dá erro de JavaScript e nenhum aviso. A corrigir: tratar como falha. | teste:tests/Juker.E2ETests/Guest/TypingTests.cs | TypingTests: vermelho em 3cc28d6 (6 de 8), verde em a0b117b (8 de 8). (manual) | 2027-06-28 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Em Buscar, as músicas do catálogo aparecem 0,4 s depois da última tecla, sem tocar em "Buscar". Com menos de 2 letras voltam as sugestões. Sem conexão, a lista fica na tela com o aviso "Sem conexão. Toque em Buscar para tentar de novo.". O botão continua funcionando, também sem JavaScript, e a busca no YouTube continua num botão à parte.

### Como foi feito
Testes em `2179327`, `7ca511d`, `2502d5e` e `3cc28d6`; esqueleto em `a521f44`; código em `bacdf12`, `352bf57` e `a0b117b`.

- `SearchFragment.razor` desenha a lista na página e na rota nova `GET /b/{slug}/buscar/trecho`.
- `js/guest/search.js` decide com duas funções puras, `textToAsk` e `nextStep`, cancela o pedido anterior e não troca a lista com o dedo num botão.
- `SearchAsync` ganhou `countMiss`: texto pela metade não vai para o log nem para "Procuraram e não acharam".
- A revisão pediu dois acertos, feitos com teste: "Modo karaokê" leva o texto digitado mesmo antes de a lista chegar, e a página de login do Wi-Fi vale como falta de conexão.
- O JavaScript do projeto foi a cerca de 1.190 linhas de código; o gatilho do ADR-0027 é 1.500.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | As funções puras de `search.js` no Jint, quando o texto muda de "evid" para "evid ", então não há pergunta; para "evide", há; para "e" ou vazio, a pergunta é a das sugestões. Dado uma… | PASS | `Js/SearchScriptTests.cs`; CI 52795071195 do PR 62 |
| UT-02 | `SearchFragment` no bUnit, quando há 1, 3 e nenhuma música, então `data-resumo` é "1 música", "3 músicas" e "Nenhuma música", e sem texto é vazio; sem música, aparecem o texto de nada… | PASS | `SearchFragmentTests.cs` (Web.UnitTests); CI 52795071195 do PR 62 |
| IT-01 | "Evidências" em clipe e em karaokê, uma playlist da casa e o YouTube falso, quando a comanda 12 pede o trecho com "evidencias", com "e" e sem texto, com o modo karaokê desligado e… | PASS | `Web/Guest/SearchFragmentTests.cs`; CI 52795071195 do PR 62 |
| IT-02 | O catálogo sem "wando", quando o trecho recebe "wan", "wand" e "wando" sem `parou`, e `parou=x`, então `ListSearchMissesAsync` fica vazia e o log não tem os textos; com `parou=1` e… | PASS | `Web/Guest/SearchFragmentTests.cs`, `SearchMissTests.cs`; CI 52795071195 do PR 62 |
| IT-03 | O trecho do bar `rock`, quando é pedido sem sessão e com a sessão do bar `samba`, então responde 303 para a entrada do bar, sem nenhuma música; com a sessão certa, 200. | PASS | `Web/Guest/SearchFragmentTests.cs`; CI 52795071195 do PR 62 |
| E2E-01 | A comanda 12 em Buscar, em Chromium, quando digita "evid" sem tocar no botão, então "Evidências" aparece, o foco continua no campo e o endereço tem `?q=evid`; com a resposta de "evi"… | PASS | `TypingTests.cs`; CI 52795071195 do PR 62 |
| E2E-02 | A comanda 12 em Buscar com uma lista na tela, quando a rede cai e ela digita, então vê "Sem conexão. Toque em Buscar para tentar de novo." e a lista anterior; quando a rede volta e ela… | PASS | `TypingTests.cs`; CI 52795071195 do PR 62 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — um pedido por vez, com o anterior cancelado (UT-01, E2E-01); nenhuma chamada ao YouTube (IT-01); axe sem violação (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — `AGENTS.md` cita o ADR-0027; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — ver Pendências

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 62, com merge commit.

### Pendências
- Recarregar a página com um texto pela metade no endereço conta como procura sem resultado (ACH-02). É raro e só afeta a lista "Procuraram e não acharam"; a pessoa confirma se aceita.
- Com o Juker fora do ar, o registro de erros do Caddy guarda o texto da busca, sem dizer de quem (ACH-03). Já acontecia antes desta entrega.
- A digitação não foi testada num iPhone de verdade. Os testes rodam no Chromium e, desde o PR 67, cinco deles também no WebKit, o motor do Safari.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0054`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
