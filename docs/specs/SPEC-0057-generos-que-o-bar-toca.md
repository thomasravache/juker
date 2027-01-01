---
id: SPEC-0057
title: Gêneros que o bar toca
tier: full
type: feature
user_facing: true
security: [acesso, recurso-caro]
status: implemented
created: 2026-12-30
parent: SPEC-0053
depends_on: [SPEC-0055, SPEC-0056]
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Venues/Juker.Modules.Venues/**", "src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Venues/**", "src/Modules/Catalog/Juker.Modules.Catalog/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "src/Web/Juker.Web/Admin/**", "src/Web/Juker.Web/wwwroot/css/admin.css", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Admin/**", "tests/Juker.E2ETests/Pages/Admin/**", "src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "tests/Juker.Web.UnitTests/Guest/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "tests/Juker.Fakes/**", "tests/Juker.IntegrationTests/Contracts/**", "tests/Juker.IntegrationTests/Playback/**"]
adrs: [ADR-0020, ADR-0022, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-30
approved_via: chat
approved_contract: sha256:b2619c27f2b25fffbb5258e074e57964984135730c3d056f7e92798ea0b1b43a;emendas=0
---

# SPEC-0057 — Gêneros que o bar toca

## 1. Visão Geral
Em Ajustes, a equipe marca os gêneros que o bar toca. Num bar de rock, o cliente só encontra rock: na busca, nas sugestões e no karaokê. Sem nenhum marcado, o bar toca de tudo, como hoje.

## 2. Motivação & Escopo
**Motivação:** um bar de rock não quer samba na fila. Hoje, o cliente pede qualquer música do catálogo, que é o mesmo para todos os bares.

**Objetivos (dentro do escopo):**
- Escolha de um, vários ou nenhum gênero, em Ajustes e no comando `venue`.
- Filtro em tudo o que o cliente pode pedir do catálogo, conferido também no pedido.
- YouTube desligado no bar com gênero escolhido, com uma caixa para aceitar assim mesmo.
- Quantas músicas há em cada gênero, e aviso quando a escolha deixa a busca vazia.

**Não-objetivos (fora do escopo):**
- Filtrar a playlist da casa na TV: o bar a escolheu, e filtrar poderia deixar a TV em silêncio.
- Descobrir o gênero de um vídeo do YouTube.
- Gênero diferente por dia ou por hora.
- Tirar da fila o que já foi pedido.

## 3. Dependências
- **Implementações necessárias:** SPEC-0056 (gênero das músicas) e SPEC-0055 (regra única do que o cliente pode pedir e `SuggestAsync`). Por ela chega também o trecho de Buscar (SPEC-0054).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. As regras do bar ficam em `VenueRules` e mudam em Ajustes. A SPEC-0055 deixou no Catalog uma função pura que diz o que o cliente pode pedir. `ExternalSwitch` diz se o bar aceita músicas do YouTube.

**Decisão:** `VenueRules` ganha os gêneros e a aceitação de vídeo de qualquer gênero. A função pura passa a comparar os gêneros da música com os do bar. A conta de "este bar tem YouTube?" vai para uma propriedade de `VenueRules`, usada pelo `ExternalSwitch` e pelo painel.

**Justificativa:** a escolha e a exceção ficam no mesmo formulário e são gravadas juntas; nenhum caminho de pedido fica fora da regra.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** desligar a caixa "Aceitar músicas do YouTube" sozinho ao salvar (são dois módulos, e uma falha no meio deixaria o YouTube ligado); mostrar música sem gênero em todo bar (o samba esquecido apareceria no bar de rock).

**ADRs:** ADR-0020 (telas), ADR-0022 (dados por bar) e ADR-0024 (YouTube).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** o filtro roda no banco, antes de as músicas serem lidas; a busca fica igual ou mais leve — IT-01.
- **Segurança:** o servidor confere o gênero em todo pedido, sem confiar na tela — IT-02.
- **Privacidade e dados pessoais:** nenhum dado novo.
- **Disponibilidade e resiliência:** a mudança vale na requisição seguinte; a TV nunca fica sem a playlist da casa por causa do gênero — IT-03.
- **Acessibilidade (UI):** caixas num `fieldset` com `legend`, alvo de 44×44 px, sem rolagem lateral em 320 px; sem violação do axe — UT-02 e E2E-01.
- **Custo:** com o YouTube desligado pelo gênero, nenhuma busca sai — IT-02.

## 6. Artefato A — Contrato
**Interface:** Ajustes ganha "Gêneros que o bar toca", com 14 caixas; nenhuma marcada é tocar de tudo.
Com algum marcado, o cliente só encontra e só pede música do catálogo com pelo menos um deles, também no karaokê.
Música sem gênero não aparece nesse bar, e a busca e o link do YouTube ficam desligados.
Uma segunda caixa deixa o bar aceitar o YouTube assim mesmo, de qualquer gênero.
A TV continua tocando a playlist da casa inteira. Os textos entre aspas são finais.

```csharp
// Juker.Modules.Venues.Contracts (os outros membros ficam iguais)
public sealed record VenueRules
{
    public Genres Genres { get; init; }                  // None: toca de tudo
    public bool ExternalSongsOfAnyGenre { get; init; }   // só importa com algum gênero escolhido
    // ExternalSearchesPerComanda > 0 e (Genres é None ou ExternalSongsOfAnyGenre)
    public bool HasExternalSongs { get; }
}
public sealed record VenueSettings
{
    public required Genres Genres { get; init; }
    public required bool ExternalSongsOfAnyGenre { get; init; }
}
// Juker.Modules.Catalog.Contracts, ICatalogModule (os dublês ganham o mesmo). O projeto passa a referenciar Venues.Contracts.
// As músicas importadas que tocam neste bar: não vetadas e no ar. A que tem dois gêneros conta nos dois.
Task<GenreCounts> CountByGenreAsync(VenueId venue, CancellationToken cancellationToken);
public sealed record GenreCounts(IReadOnlyDictionary<Genres, int> Songs, int WithoutGenre);   // os 14, também com 0
```

**O que o cliente pode pedir**, somado à regra do karaokê:

| Música | Bar sem gênero | Bar com gênero escolhido |
|---|---|---|
| do catálogo, com pelo menos um dos gêneros do bar | sim | sim |
| do catálogo, só com outros gêneros | sim | não |
| do catálogo, sem gênero | sim | não |
| do YouTube, por busca ou link | como hoje | só com "Aceitar também músicas do YouTube, de qualquer gênero" |

"Não" vale para `SearchAsync`, `SuggestAsync`, `FindAsync` (`Playable` falso), `AddByLinkAsync` e "Pedir de novo". A recusa é `MEDIA_UNAVAILABLE`, "Essa música não está disponível agora." Um link de música do catálogo segue a linha dela, mesmo com o YouTube aceito. `GetHousePlaylistAsync` e o que já está na fila não mudam.

**YouTube:** sem `HasExternalSongs`, `IsEnabledAsync` é falso: some o botão da busca, some o campo do link, e o painel "Agora" não mostra "Aceitar músicas do YouTube", como já faz quando o limite de buscas é 0. Com `HasExternalSongs`, a caixa do painel continua mandando.

**Ajustes**, no formulário "Regras da noite", depois de "Modo karaokê":
- Grupo "Gêneros que o bar toca", com a ajuda "Sem nenhum marcado, o bar toca de tudo." Uma caixa `genero` por gênero, com o nome e o número de músicas: "Rock (120)".
- Caixa `qualquerGenero` (valor `1`): "Aceitar também músicas do YouTube, de qualquer gênero", com a ajuda "O Juker não sabe o gênero dos vídeos do YouTube. Com gêneros marcados acima e esta caixa desmarcada, a busca no YouTube e o link ficam desligados."
- Com gênero em vigor e zero músicas em todos eles: "Nenhuma música do catálogo é dos gêneros marcados. A busca do cliente está vazia."
- Com gênero em vigor e músicas sem gênero: "N músicas do catálogo estão sem gênero e não aparecem na busca. Avise quem instalou o Juker." (uma: "1 música do catálogo está sem gênero e não aparece na busca. Avise quem instalou o Juker.")
- Valor de `genero` fora da lista é ignorado, porque a tela nunca o manda. O campo `visto` cobre as duas mudanças.

**Buscar:** com gênero em vigor, embaixo do campo de busca e fora do trecho: "Este bar toca: Rock · Blues e jazz", na ordem da lista. Sem gênero, nada. Procurar um gênero que o bar não toca dá os textos de nada achado de hoje, e entra em "Procuraram e não acharam", para o dono saber o que pedem.

**Comando:** `venue --genres rock,blues-jazz` ou `--genres todos` (nenhum gênero marcado), e `--external-any-genre sim|nao`. Erros: "--genres aceita todos ou rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel e blues-jazz." e "--external-any-genre aceita sim ou nao." A saída ganha "Gêneros: todos" ou "Gêneros: Rock, Blues e jazz" e, neste caso, "YouTube de qualquer gênero: sim" ou "não".

**Design:** caixas em duas colunas no celular e em três no tablet, com os tokens de `juker.css`.

**Arquivos/módulos afetados:** ver `touches`. Testes que montam `VenueSettings` passam `Genres.None` e falso.

**Liberdade de implementação:** nomes internos, colunas, SQL e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Regra do que se pede | cada linha da tabela, com um e com dois gêneros | o que a tabela diz | UT-01 |
| Bar de sempre | nenhum gênero marcado | tudo como antes, também música sem gênero e YouTube | UT-01, IT-01 |
| Bar de rock | busca de um rock, de um samba e de uma sem gênero | só o rock | IT-01, E2E-01 |
| Karaokê do gênero | modo ligado, karaokê de rock e de samba | só o de rock | IT-01, E2E-01 |
| Sugestões | playlist da casa com rock e samba | celular só com rock; TV com os dois | IT-03 |
| Pedir mesmo assim | samba pelo código, por "Pedir de novo" e por link | `MEDIA_UNAVAILABLE`, nada entra na fila | IT-02 |
| Já na fila | samba pedido antes da mudança | continua e toca | IT-02 |
| YouTube desligado pelo gênero | gênero marcado, caixa desmarcada | sem botão, sem link, sem caixa no painel; envio direto dá `EXTERNAL_OFF`, sem chamada | IT-02 |
| YouTube aceito assim mesmo | gênero marcado, caixa marcada | busca e link funcionam; samba do catálogo por link continua recusado | IT-02 |
| Dois bares | Rock com `rock`, Samba sem gênero | cada um com a sua regra | IT-01 |
| Contagem | música com dois gêneros, vetada, fora do ar e sem gênero | conta nos dois; as vetadas e as fora do ar, não; sem gênero à parte | IT-04 |
| Escolha sem músicas | só Gospel, com 0 | aviso de busca vazia | UT-02, IT-04 |
| Salvar | marcar dois; desmarcar todos; `genero=xyz` | grava os dois; volta a tocar de tudo; ignora | IT-04 |
| Página antiga | sem as caixas e com `visto` antigo | 422 com o aviso; nada muda | IT-04 |
| Comando | `--genres rock,blues-jazz`, `todos`, `roque` | grava; limpa; erro | UT-03, IT-04 |
| O bar diz o que toca | Buscar com e sem gênero | "Este bar toca: Rock · Blues e jazz"; nada | UT-02 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | no bar de rock, a comanda 12 pede um samba pelo código, copiado de outro bar | `MEDIA_UNAVAILABLE`; o rock entra na fila | v5.0.0-8.2.2 | IT-02 |
| AB-02 | acesso | a equipe do Rock salva os gêneros mandando também o `slug` do Samba | só o Rock muda | v5.0.0-8.2.2 | IT-04 |
| AB-03 | recurso-caro | com o YouTube desligado pelo gênero, enviar busca e link direto ao servidor | `EXTERNAL_OFF` e nenhuma chamada; com a caixa marcada, a busca sai | v5.0.0-2.4.1 | IT-02 |

### 6.3 Propriedades
Nenhuma — a regra é "tem algum gênero em comum", com a tabela inteira no UT-01.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — o bar sem gênero é o comportamento de hoje, preso pelos testes da SPEC-0014, da SPEC-0015, da SPEC-0024 e da SPEC-0046, que continuam verdes.

### 7.2 Testes Unitários
- **UT-01** — Dado cada linha da tabela "O que o cliente pode pedir", com karaokê ligado e desligado, quando a regra é aplicada a um bar sem gênero, a um de Rock e a um de Rock e Pop, então o resultado é o da tabela, e karaokê desligado recusa a versão karaokê em todos; `HasExternalSongs` é verdadeiro só com limite acima de 0 e sem gênero, ou com a aceitação marcada.
- **UT-02** — Dado Ajustes no bUnit, quando Rock e Blues e jazz estão em vigor, então as duas caixas estão marcadas dentro do `fieldset`, cada uma com o número, e os avisos de busca vazia e de músicas sem gênero aparecem só nas condições do contrato, com o singular em 1; Buscar mostra "Este bar toca: Rock · Blues e jazz", e nada quando não há gênero.
- **UT-03** — Dado `rock,blues-jazz`, `todos`, `roque` e vazio em `--genres`, quando são lidos, então os dois primeiros valem e os outros dão o texto do erro; a saída do comando mostra "Gêneros: todos" num bar e, no outro, "Gêneros: Rock, Blues e jazz" e "YouTube de qualquer gênero: não".

### 7.3 Testes de Integração
- **IT-01** — Dado um catálogo com um rock e um samba, cada um em clipe e em karaokê, um rock e pop e uma música sem gênero, o bar `rock` com Rock e o bar `samba` sem gênero, quando cada bar busca cada título, na busca comum e na de karaokê, então o Rock acha só os que têm Rock e o Samba acha todos; ao desmarcar tudo, o Rock acha todos na requisição seguinte.
- **IT-02** — Dado o bar `rock` com um samba já na fila, quando passa a tocar só Rock, então pedir outro samba pelo código, por "Pedir de novo" e pelo link dá 422 com "Essa música não está disponível agora.", e o que esperava continua; Buscar não tem o botão nem o campo do YouTube, "Agora" não tem a caixa, e buscar ou colar link direto dá `EXTERNAL_OFF` sem chamada ao YouTube falso; com "de qualquer gênero" marcada, a busca e um link novo funcionam, e o link do samba do catálogo continua recusado.
- **IT-03** — Dado a playlist da casa com um rock e um samba, quando o bar toca só Rock, então `SuggestAsync` traz só o rock, `GetHousePlaylistAsync` traz os dois, e a TV sem pedidos toca os dois.
- **IT-04** — Dado músicas com dois gêneros, vetada, fora do ar e sem gênero, quando `CountByGenreAsync` roda, então os números são os do contrato, com os 14 gêneros na resposta; quando a equipe do Rock salva `genero=rock`, `genero=blues-jazz`, `genero=xyz` e `slug=samba`, só o Rock muda, para os dois válidos; sem nenhum `genero`, volta a tocar de tudo; com `visto` antigo, 422 e nada muda; com só Gospel, a página mostra "Nenhuma música do catálogo é dos gêneros marcados. A busca do cliente está vazia."; o comando `venue` grava os mesmos valores.

### 7.4 Testes de Contrato
- N/A — nenhuma spec consome este contrato em paralelo.

### 7.5 Testes E2E
- **E2E-01** — Dado um bar com um rock e um samba, cada um em clipe e em karaokê, a comanda 12 em Buscar e a equipe em Ajustes, em Chromium, quando a equipe marca Rock e salva, então vê "Ajustes salvos. Já estão valendo."; quando a comanda abre Buscar, vê "Este bar toca: Rock"; digitando o nome do samba, nada é achado, também com o modo karaokê ligado; digitando o do rock, ele aparece, e "Pedir" dá "Pedido feito! É a 1ª da fila.". Ajustes e Buscar passam no axe, e Ajustes cabe em 320 px sem rolagem lateral.

### 7.6 Outros
- N/A — sem requisito de carga; a acessibilidade está no E2E-01.

**Dublês e dados de teste:** módulos reais; bar, equipe e catálogo por `RunAdminAsync`, com a coluna `genero`; YouTube pelo servidor falso da SPEC-0014. Os títulos dos E2E são inventados, para não encontrar músicas de outros testes no catálogo comum.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006. Antes de marcar gêneros num bar, importar o catálogo de novo com `--genre`.
- **Dados/schema:** uma migration no Venues, com duas colunas novas: sem gênero e sem aceitação.
- **Compatibilidade:** a versão anterior ignora as colunas e volta a mostrar tudo.
- **Observabilidade:** os números por gênero em Ajustes e a lista "Procuraram e não acharam".
- **Rollback:** reverter o merge; as colunas podem ficar. Sem reverter: desmarcar todos os gêneros.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regra do bar e do catálogo**
- [x] Red: UT-01, UT-03, IT-01, IT-02 e IT-03 com a tag `SPEC-0057:<ID>`, falhando porque o gênero do bar não filtra nada
- [x] Green: `VenueRules`, migration, comando, regra única, `HasExternalSongs`, `CountByGenreAsync` e dublês
- [x] Refactor e validação (G2/G3)

**Fase 2: telas e jornada**
- [x] Red: UT-02, IT-04 e E2E-01 falhando porque as caixas não existem
- [x] Green: caixas e avisos em Ajustes, linha em Buscar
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 7/14: unit_venues exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 848ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 23 aviso(s)) — 2046d1e | 2027-01-01 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:58.14); suítes afetadas 7/14: unit_venues exit 0 (duration: 2s 416ms); unit_catalog exit 0 (duration: 2s 461ms); web exit 0 (duration: 11s 213ms); it_produto exit 0 (duration: 4s 751ms); e2e exit 0 (duration: 8m 00s 280ms); arquitetura exit 0 (duration: 3s 884ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 25 aviso(s)); lint exit 0 () — 6c804df | 2027-01-01 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 937ms) — 6c804df | 2027-01-01 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em 6c804df, 0 blocker/major, 2 minor cobertos por testes em 7a102aa; 50 mutações, 45 pegas, e 3 das que escaparam ganharam teste — 7a102aa | 2027-01-01 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:01:00.10); test exit 0 (duration: 10m 20s 239ms); test_integration exit 0 (duration: 9m 41s 897ms); test_e2e exit 0 (duration: 7m 53s 599ms); arch_test exit 0 (duration: 3s 811ms); security_scan exit 0 ([90m3:38AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 602d743 | 2027-01-01 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2027-01-01 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2027-01-01 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 63db74f (árvore suja) | 2027-01-01 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2027-01-01T05:59:53Z | review | minor | regra-sem-teste | AddByLinkHandler.cs:56: o gênero podia sair da conferência do link e nenhum teste falhava, porque a tela é respondida pela fila, com o mesmo texto. Nada errado entra na fila. A corrigir com um teste que chama o módulo direto. | teste:tests/Juker.IntegrationTests/Catalog/VenueGenreTests.cs | Link_de_musica_do_catalogo_segue_o_genero_dela_mesmo_no_bar_que_aceita_o_YouTube: falha sem o gênero na conferência do link; verde em 7a102aa (manual) | 2027-06-30 |
| ACH-02 | 2027-01-01T05:59:54Z | review | minor | regra-sem-teste | SearchSongsHandler.cs:37 e SuggestSongsHandler.cs:19: sem o filtro de gênero no banco nenhum teste falhava, porque a regra na memória dá o mesmo resultado. A seção 5 cita o IT-01 como prova. A corrigir com um teste que olha a consulta. | teste:tests/Juker.IntegrationTests/Catalog/VenueGenreTests.cs | A_musica_que_o_bar_nao_toca_nem_chega_a_ser_lida_do_banco: falha sem o filtro na busca e sem ele nas sugestões, um por vez; verde em 7a102aa (manual) | 2027-06-30 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Em Ajustes, a equipe marca os gêneros que o bar toca, entre 14, e vê quantas músicas há em cada um. Com algum marcado, o cliente só encontra e só pede música do catálogo desses gêneros, também no karaokê e nas sugestões, e Buscar mostra "Este bar toca: ...". Música sem gênero não aparece nesse bar, e Ajustes avisa quantas são. O YouTube fica desligado, a não ser que o bar marque "Aceitar também músicas do YouTube, de qualquer gênero". Sem nenhum gênero marcado, o bar toca de tudo, como antes. A TV continua tocando a playlist da casa inteira, e o que já está na fila toca. O comando `juker admin venue` ganha `--genres` e `--external-any-genre`.

### Como foi feito
Testes em `de01877` a `2046d1e`, `6c804df` e `7a102aa`; esqueleto em `a012ebd`; código em `b7b1b66`, `8f03a4f`, `38987fa` e `be72c8d`.

- `RequestRule.Allows` continua sendo a única regra do que o cliente pode pedir, agora com `KnownSong`, que junta a música, o gênero e se ela veio de fora.
- O banco já deixa de fora a música de outro gênero, antes de ler e antes do limite de 20.
- `VenueRules.HasExternalSongs` responde sozinho se o bar tem YouTube; a busca, o link e o painel usam a mesma resposta.
- Uma migration que só acrescenta: `rules_genres` e `rules_external_songs_of_any_genre`, sem gênero e desmarcada por padrão.
- Um samba do catálogo que aparece numa busca do YouTube continua recusado no bar de rock, mesmo com o YouTube aceito.
- Um teste antigo (SPEC-0040:IT-04) proibia a palavra "Forró" em Ajustes, que agora mostra "Forró e piseiro": passou a conferir a lista inteira das músicas vetadas.
- A revisão quebrou o código de 50 jeitos, e os testes pegaram 45. Dos 5 que escaparam, 3 ganharam teste em `7a102aa` (o gênero no link e o filtro no banco, na busca e nas sugestões), e 2 não mudam nada, porque o banco já filtrou.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | O resultado é o da tabela, e karaokê desligado recusa a versão karaokê em todos; `HasExternalSongs` é verdadeiro só com limite acima de 0 e sem gênero, ou com a… | PASS | `GenreRuleTests.cs`, `VenueRulesTests.cs`; CI 53098512672 do PR 65 |
| UT-02 | As duas caixas estão marcadas dentro do `fieldset`, cada uma com o número, e os avisos de busca vazia e de músicas sem gênero aparecem só nas condições do contrato,… | PASS | `SettingsGenresTests.cs`, `VenueGenresTests.cs`; CI 53098512672 do PR 65 |
| UT-03 | Os dois primeiros valem e os outros dão o texto do erro; a saída do comando mostra "Gêneros: todos" num bar e, no outro, "Gêneros: Rock, Blues e jazz" e "YouTube de… | PASS | `CommandOutputTests.cs`, `OptionLimitsTests.cs`; CI 53098512672 do PR 65 |
| IT-01 | O Rock acha só os que têm Rock e o Samba acha todos; ao desmarcar tudo, o Rock acha todos na requisição seguinte | PASS | `VenueGenreTests.cs`, `FakeGenreTests.cs`, `VenueGenreTests.cs`; CI 53098512672 do PR 65 |
| IT-02 | Pedir outro samba pelo código, por "Pedir de novo" e pelo link dá 422 com "Essa música não está disponível agora.", e o que esperava continua; Buscar não tem o botão… | PASS | `VenueGenreTests.cs`, `FakeGenreTests.cs`, `ExternalSongsTests.cs`, `VenueGenreTests.cs`; CI 53098512672 do PR 65 |
| IT-03 | `SuggestAsync` traz só o rock, `GetHousePlaylistAsync` traz os dois, e a TV sem pedidos toca os dois | PASS | `VenueGenreTests.cs`, `FakeGenreTests.cs`, `VenueGenreTests.cs`; CI 53098512672 do PR 65 |
| IT-04 | Os números são os do contrato, com os 14 gêneros na resposta; quando a equipe do Rock salva `genero=rock`, `genero=blues-jazz`, `genero=xyz` e `slug=samba`, só o Rock… | PASS | `GenreCountTests.cs`, `FakeGenreTests.cs`, `FakeSettingsTests.cs`, `GenresOptionTests.cs`, `VenueCommandTests.cs`, `SettingsGenresTests.cs`, `SettingsLogTests.cs`; CI 53098512672 do PR 65 |
| E2E-01 | Vê "Ajustes salvos. Já estão valendo."; quando a comanda abre Buscar, vê "Este bar toca: Rock"; digitando o nome do samba, nada é achado, também com o modo karaokê… | PASS | `VenueGenresTests.cs`; CI 53098512672 do PR 65 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — filtro no banco, com uma consulta só ao catálogo (IT-01); o servidor recusa por código, "Pedir de novo" e link (IT-02); nenhuma chamada ao YouTube com ele desligado pelo gênero (IT-02); mudança vale na requisição seguinte (IT-01); caixas num `fieldset` com `legend`, 44×44 px, axe sem violação e sem rolagem lateral em 320 px (UT-02, E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — as opções novas aparecem em `juker admin venue --help`; `docs/operations.md` e `docs/testing.md` vão no PR de versão do épico; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Duas leituras do contrato, para a pessoa conferir: com o YouTube desligado pelo gênero, o link de um samba do catálogo dá o aviso de YouTube desligado, que vem antes na ordem da SPEC-0046; e o número de músicas por gênero conta também as que passam da duração máxima e as versões karaokê de um bar sem karaokê.

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 65, com merge commit.

### Pendências
Duas leituras do contrato, para a pessoa conferir: com o YouTube desligado pelo gênero, o link de um samba do catálogo dá o aviso de YouTube desligado, que vem antes na ordem da SPEC-0046; e o número de músicas por gênero conta também as que passam da duração máxima e as versões karaokê de um bar sem karaokê.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0057`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
