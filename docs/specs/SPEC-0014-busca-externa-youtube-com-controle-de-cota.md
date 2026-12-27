---
id: SPEC-0014
title: Buscar no YouTube
tier: full
type: feature
user_facing: true
security: [acesso, integracao, recurso-caro]
status: implemented
created: 2026-09-30
parent: SPEC-0037
depends_on: [SPEC-0016, SPEC-0023, SPEC-0024, SPEC-0036]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Catalog/Juker.Modules.Catalog/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "tests/Juker.Modules.Catalog.UnitTests/**", "tests/Juker.IntegrationTests/Catalog/**", "src/Modules/Venues/Juker.Modules.Venues/**", "src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Venues/**", "src/Web/Juker.Web/Guest/**", "src/Web/Juker.Web/Admin/**", "src/Web/Juker.Web/wwwroot/css/guest.css", "src/Web/Juker.Web/wwwroot/css/admin.css", "tests/Juker.Web.UnitTests/Guest/**", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/Guest/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.E2ETests/Guest/**", "tests/Juker.E2ETests/Pages/Guest/**", "tests/Juker.TestKit.E2E/**", "tests/Juker.Fakes/**", "tools/recordings/**", "tests/Juker.IntegrationTests/Contracts/ModuleFakesTests.cs", "docs/testing.md"]
adrs: [ADR-0007, ADR-0018, ADR-0022, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:67f22112ca0c53923b1514f247fc48e1b2a0dc4133bf77420fd3772d2ab6bb72;emendas=1
---

# SPEC-0014 — Buscar no YouTube

## 1. Visão Geral
Quando a música não está no catálogo do bar, o cliente procura no YouTube, e ela entra na fila como qualquer outra. Cada comanda tem 5 buscas por noite, para as buscas gratuitas do YouTube não acabarem no meio da festa. O bar liga e desliga isso com um toque no painel.

## 2. Motivação & Escopo
**Motivação:** o catálogo do bar nunca terá tudo, e quem não acha a música desiste. O YouTube dá só 100 buscas grátis por dia para o Juker inteiro; por isso a busca de fora é um complemento com limite, e não o caminho principal.

**Objetivos (dentro do escopo):**
- Buscar no YouTube a partir da tela Buscar, com resultado guardado por 7 dias.
- Limites por comanda, por hora e por dia, que sobrevivem a reinício do servidor.
- Caixa "Aceitar músicas do YouTube" no painel, opção `--external-searches` no comando `venue` e limpeza diária do que veio de fora.

**Não-objetivos (fora do escopo):**
- Pôr no catálogo do bar o que veio de fora: o catálogo continua escolhido por pessoas, por planilha.
- Deduzir o tipo do vídeo pelo título: a regra da API do YouTube proíbe.
- Colar o link de um vídeo (SPEC-0046), busca de karaokê (SPEC-0017) e conferência diária dos vídeos (SPEC-0038).

## 3. Dependências
- **Implementações necessárias:** SPEC-0036 (a primeira noite ensaiada), SPEC-0016 (cliente da API do YouTube, com `YouTube:ApiKey` e `YouTube:BaseUrl`), SPEC-0024 (telas Buscar e Fila) e SPEC-0023 (painel). Por elas chegam o catálogo (SPEC-0015), a fila e o bloqueio (SPEC-0018), as regras do bar (SPEC-0011) e os contratos (SPEC-0032).
- **Contratos consumidos:** N/A — tudo o que esta spec usa vem de specs já implementadas.
- **Pré-requisitos externos:** N/A — construída e testada sem chave e sem internet, contra um servidor falso.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Só `Juker.Modules.Catalog.Infrastructure` conhece o YouTube (ADR-0007, ARQ-07). As telas são páginas do servidor com formulário comum.

**Decisão:** o módulo Catalog ganha `IExternalCatalog`, numa classe separada da que implementa `ICatalogModule`: ela pergunta à Queue (`IComandaBlocks`) se a comanda está bloqueada, e a Queue já usa `ICatalogModule`; juntas, uma dependeria da outra e o host não subiria. Pelo mesmo motivo, a classe de `ICatalogModule` não recebe `IExternalCatalog`: a conta de ligado ou desligado fica numa peça interna que as duas usam. `Juker.Modules.Catalog.Contracts` passa a referenciar `Juker.Modules.Sessions.Contracts`, por causa de `GuestIdentity`. As tabelas novas têm o `VenueId` do bar que fez a chamada; só a contagem da cota e o resultado guardado valem para o servidor inteiro e são lidos com `IgnoreQueryFilters(["Tenant"])`.

**Justificativa:** a cota é uma só para todos os bares, então a conta fica no banco e é feita antes de a chamada sair.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** contar na memória (reiniciar no meio da noite zeraria a conta); gravar os achados no catálogo do bar (vídeo nunca conferido apareceria para todos); segunda página de resultados (gasta outra busca da cota).

**ADRs:** ADR-0007 (fonte de vídeo trocável), ADR-0018 (5 s de limite e 1 nova tentativa), ADR-0022 (leitura sem o filtro do bar) e ADR-0024 (cota, dado por 30 dias e tipo escolhido por uma pessoa).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** o cliente espera no máximo 5 s pelo YouTube — IT-04; texto já guardado responde sem sair do servidor — IT-02.
- **Segurança:** a chave não aparece em página, erro ou log — IT-04; título de vídeo sai como texto — IT-06.
- **Privacidade e dados pessoais:** o YouTube recebe só o texto e o código dos vídeos, nunca a comanda nem o aparelho; a ligação entre comanda e busca some até um dia depois da noite — IT-06 e IT-08.
- **Disponibilidade e resiliência:** sem YouTube, o catálogo, a fila e a TV continuam; falha não gasta a vez da comanda — IT-04.
- **Acessibilidade (UI):** caixa do painel com `role="checkbox"` e `aria-checked`; telas sem violação do axe — UT-04 e E2E-01.
- **Custo:** cabe na cota gratuita: até 95 buscas por dia, das 100 — IT-05.

## 6. Artefato A — Contrato
**Interface:** `IExternalCatalog` busca no YouTube, sempre em nome de uma comanda; as telas Buscar e Agora ganham os controles.
O que vem de fora nunca aparece na busca comum nem nas sugestões: só na tela de quem buscou.
Cada comanda tem 5 buscas por noite; o servidor inteiro envia no máximo 25 buscas em 60 minutos e 95 por dia de cota.
A vaga é gravada no banco antes de a chamada sair, então reiniciar o servidor não zera nada.
Texto igual nos últimos 7 dias usa o resultado guardado e não gasta nada.

```csharp
// Juker.Modules.Catalog.Contracts: o que uma busca trouxe para uma comanda. SearchId é só dela; Text é o texto como ela digitou.
public sealed record ExternalResults(Guid SearchId, string Text, IReadOnlyList<MediaItem> Items, int SearchesLeft);
// Músicas que não estão no catálogo do bar.
public interface IExternalCatalog
{
    bool IsConfigured { get; }    // há chave da API; sem ela, nada de fora aparece em tela nenhuma
    // Se este bar está ligado: há chave, o bar aceita e ExternalSearchesPerComanda é maior que 0.
    Task<bool> IsEnabledAsync(VenueId venue, CancellationToken cancellationToken);
    // O bar aceita ou não. Nasce aceitando e não muda na virada da noite.
    Task SetEnabledAsync(VenueId venue, bool enabled, CancellationToken cancellationToken);
    // Quantas buscas a comanda ainda tem nesta noite; nunca menos que 0.
    Task<int> CountSearchesLeftAsync(GuestIdentity guest, CancellationToken cancellationToken);
    Task<Result<ExternalResults>> SearchAsync(GuestIdentity guest, string text, CancellationToken cancellationToken);
    // Uma busca já feita, sem gastar; null se não é desta comanda, neste bar e nesta noite, ou se o bar está desligado.
    Task<ExternalResults?> FindSearchAsync(GuestIdentity guest, Guid searchId, CancellationToken cancellationToken);
}
// Juker.Modules.Venues.Contracts: VenueRules ganha
public int ExternalSearchesPerComanda { get; init; } = 5;    // 0 desliga as músicas de fora neste bar
```

**`SearchAsync`, nesta ordem:**
1. Bar desligado → `EXTERNAL_OFF`. Comanda bloqueada → `COMANDA_BLOCKED`.
2. O texto perde os espaços das pontas e é cortado em 80 caracteres. Com menos de 2 depois da normalização da busca do catálogo (sem acento, maiúscula nem pontuação), devolve `Items` vazio e `SearchId` zerado, sem gravar nem gastar nada.
3. Há resultado de até 7 dias para o mesmo texto normalizado, de qualquer comanda ou bar → devolve esse, mesmo que a comanda não tenha mais buscas. A mesma comanda repetindo o texto na mesma noite recebe o mesmo `SearchId`.
4. A comanda já usou o limite do bar → `EXTERNAL_LIMIT_REACHED`.
5. O servidor já enviou 25 buscas nos últimos 60 minutos ou 95 no dia de cota, ou o YouTube já avisou que a cota do dia acabou → `EXTERNAL_UNAVAILABLE`, sem chamada.
6. Reserva a vaga da comanda, a da hora e a do dia numa operação só, chama o YouTube, guarda e devolve o resultado, mesmo vazio. Falhou → `EXTERNAL_UNAVAILABLE`, e a vaga da comanda volta.

| Código | Tipo | Texto |
|---|---|---|
| `EXTERNAL_OFF` | Forbidden | "O bar não está aceitando músicas do YouTube." |
| `COMANDA_BLOCKED` | Forbidden | "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar." |
| `EXTERNAL_LIMIT_REACHED` | TooManyRequests | "Sua comanda já usou as 5 buscas desta noite. Procure no catálogo do bar." (o número é o limite do bar; com limite 1, "já usou a busca desta noite") |
| `EXTERNAL_UNAVAILABLE` | Unavailable | "A busca no YouTube está indisponível agora. Procure no catálogo do bar." |

**Chamadas ao YouTube.** As duas da busca cabem juntas em 5 s, medidos pelo `TimeProvider`. Resposta 5xx ou conexão recusada ganha 1 nova tentativa, depois de uma espera sorteada de até 500 ms, dentro dos mesmos 5 s; 4xx não repete. Só essa espera corre no relógio do sistema: com o relógio parado dos testes ela não acabaria.

```text
GET {YouTube:BaseUrl}search?part=snippet&type=video&videoEmbeddable=true&regionCode=BR&relevanceLanguage=pt&maxResults=20&q={texto digitado}
    lê items[].id.videoId · uma página só (nextPageToken é ignorado) · sem nenhum item, não há segunda chamada
GET {YouTube:BaseUrl}videos?part=snippet,contentDetails,status&id={os ids da busca}
    lê items[] { id, snippet { title, channelTitle, liveBroadcastContent: none|live|upcoming },
      contentDetails { duration: "PT3M25S", contentRating { ytRating: ausente | "ytAgeRestricted" }, regionRestriction { allowed: ["BR"] | blocked: ["BR"] } },
      status { privacyStatus: public|unlisted|private, embeddable, madeForKids } }     · id que não volta = vídeo removido
erro: { "error": { "code": 403, "errors": [{ "reason": "quotaExceeded" }] } }
```

- **Filtro:** passa o vídeo público ou não listado, incorporável, sem restrição de idade (`contentDetails.contentRating.ytRating` diferente de `ytAgeRestricted`: com ela o vídeo não toca fora do YouTube), liberado no Brasil, com duração maior que zero, que não é feito para crianças nem transmissão ao vivo. A ordem do YouTube é mantida. Na leitura saem também os vetados neste bar, os que falharam na TV e os acima da duração máxima do bar.
- **O que é gravado:** título e canal do `videos.list`, sem alteração; tipo Outro; origem "de fora", só no banco. Música importada que aparece numa busca mantém os dados e o tipo dela. Importar por planilha um vídeo que veio de fora o põe no catálogo.
- **O que gasta da comanda:** 1 busca quando o YouTube respondeu, mesmo sem achar nada. Não gastam: texto guardado, texto curto, recusa antes de sair e falha. Sair, entrar de novo, trocar de aparelho ou "Recomeçar a fila" não devolvem nada: a conta é da comanda, no bar, na noite.
- **O que gasta do servidor:** cada `search.list` enviado conta 1 na hora e no dia, inclusive a nova tentativa, que só sai se houver vaga. O dia de cota começa à meia-noite de `America/Los_Angeles` (05:00 em São Paulo no inverno dos EUA, 04:00 no verão). Erro 403 com motivo `quotaExceeded` ou `dailyLimitExceeded` no `search.list` fecha a busca até essa virada.
- **Ao mesmo tempo:** fechar a página não cancela a chamada: ela termina e o resultado fica guardado. Duas buscas iguais no mesmo instante são duas chamadas, e cada comanda gasta a sua; as duas recebem as mesmas músicas, com o mesmo `MediaId`.

**Telas do cliente,** com a política `Guest`. Recusa volta na mesma página, com o texto no alto, em `role="alert"`: status 429 quando o tipo é TooManyRequests, senão 422.

```text
GET /b/{slug}/buscar — com o bar ligado e a comanda sem bloqueio, ganha no fim da página:
  com texto pesquisado, tendo achado algo ou não: botão "Não achou? Procurar no YouTube" (com data-once) e "Restam 4 de 5 buscas nesta noite." (com uma,
    "Resta 1 de 5 buscas nesta noite."; com zero, o botão continua, porque texto guardado ainda responde)
POST /b/{slug}/youtube (q) → 303 /b/{slug}/youtube/{searchId} | Buscar, com o mesmo texto e o erro | SearchId zerado: 303 /b/{slug}/buscar?q={q}
GET /b/{slug}/youtube/{searchId} — recarregar não gasta; FindSearchAsync nulo → 303 /b/{slug}/buscar
  título "“{texto}” no YouTube"; itens e botões iguais aos de Buscar; quantas buscas restam; link "Voltar para a busca" (/b/{slug}/buscar?q={texto})
  nada achado: "Não achamos “{texto}” no YouTube. Tente só o nome da música ou do artista." · crédito "Vídeos do YouTube"
POST /b/{slug}/pedidos ganha o campo opcional busca={searchId}: com ele, a recusa redesenha essa página de resultados; busca que FindSearchAsync não acha é ignorada
GET /privacidade, seção "YouTube", ganha no fim: "O texto que você procura no YouTube vai para o Google sem o número da comanda e sem o código do aparelho. O Juker apaga o
  registro de quem procurou até um dia depois da noite; nas cópias de segurança, ele some em até 30 dias."
```

- **Painel:** em Agora, ao lado de "Pausar pedidos", só com `IsConfigured` verdadeiro e limite maior que 0: caixa "Aceitar músicas do YouTube", um botão de formulário com `role="checkbox"`, que muda com um toque e sem JavaScript. POST /admin/youtube (`aceitar=1|0`), com a política `Staff` → 303 /admin; outro valor não muda nada. Desligar vale na hora: busca nova recebe `EXTERNAL_OFF`, e `ICatalogModule.FindAsync` devolve `Playable = false` para música de fora, então pedir uma já achada dá `MEDIA_UNAVAILABLE`. O que está na fila continua. Pedidos pausados não desligam a busca: quem recusa é o pedido.
- **Comando:** `juker admin venue --slug rock --external-searches 0..50` (ao criar, 5), conferida depois de `--night-cutoff`. O estado mostrado ganha, logo abaixo de "Virada da noite", a linha "Buscas no YouTube por comanda: 5". Fora da faixa ou com texto: "--external-searches vai de 0 a 50.", saída 1 e nada muda.
- **Limpeza diária** (tarefa do módulo Catalog): apaga as buscas ligadas a comandas de noites que já acabaram; os resultados com mais de 7 dias; e título, canal e duração de música de fora sem consulta ao YouTube há mais de 30 dias, que deixa de existir para as leituras do catálogo (`FindAsync` devolve nulo). O veto do bar e a marca de falha na TV ficam presos ao vídeo e valem se ele voltar por outra busca.

**Design:** usa as peças que Buscar e Agora já têm (`SongRow`, `Button`, `Field`, `Notice`); nenhum componente visual novo.

**Arquivos/módulos afetados:** ver `touches`. `tests/Juker.Fakes` ganha `FakeExternalCatalog`, posto no lugar por `AddJukerFakes()`. `tools/recordings/refresh-youtube.sh` passa a pedir a busca com os parâmetros acima; regravar exige chave e não faz parte desta spec. Os testes SPEC-0011:UT-04 e SPEC-0011:IT-01, que comparam a saída de `venue` com o texto, ganham a linha nova.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Busca no YouTube | comanda 12 busca "Boate Azul" com 5 livres | uma `search.list` e uma `videos.list` com os parâmetros da seção 6; itens na ordem do YouTube; restam 4 | IT-01, E2E-01 |
| Vídeo que não pode tocar | não incorporável, com restrição de idade, infantil, bloqueado no Brasil, ao vivo, privado, sem duração | fica fora do resultado | UT-01, IT-01 |
| Fora da busca comum | "boate azul" em Buscar e as sugestões, depois da busca | nada do que veio de fora aparece, até ser importado por planilha | IT-01, E2E-01 |
| Texto repetido | mesmo texto com outra caixa e acento | até 7 dias, resultado guardado sem chamada e sem gasto; depois, chamada nova | IT-02 |
| Quem desiste ou busca junto | a comanda 12 fecha a página com a chamada em curso; duas comandas buscam o mesmo texto no mesmo instante | o resultado fica guardado; as duas recebem as mesmas músicas, e cada uma gasta a sua | IT-02 |
| Texto curto ou longo | 1 caractere; 90 caracteres | volta a Buscar sem gastar; é cortado em 80 | IT-02, IT-06 |
| Limite da comanda | 6ª busca da comanda 12 na noite | `EXTERNAL_LIMIT_REACHED` com o número do bar; na noite seguinte, 5 de novo | IT-03, IT-06 |
| Teto do servidor | 26ª busca em 60 min; 96ª no dia, mesmo depois de reiniciar | `EXTERNAL_UNAVAILABLE` sem chamada; volta quando a hora passa ou o dia de cota vira | UT-02, UT-03, IT-05 |
| Cota avisada pelo YouTube | 403 `quotaExceeded` na busca | busca fechada até a virada do dia de cota | IT-05 |
| YouTube falhou ou demorou | 503 e depois 200; 5xx duas vezes, 4xx, resposta inválida ou mais de 5 s | resultado normal, com 2 buscas contadas no servidor; `EXTERNAL_UNAVAILABLE`, e a comanda continua com as mesmas buscas | IT-04 |
| Página de resultados | aberta duas vezes; pedido recusado a partir dela | nenhuma chamada nova; a mesma página com o erro e status 422 | IT-06 |
| Comanda bloqueada | busca | `COMANDA_BLOCKED`, sem chamada; a tela não mostra o botão | UT-04, IT-06 |
| Bar desligado | caixa desmarcada ou limite 0 | o botão some; `EXTERNAL_OFF`; música de fora ainda não pedida dá `MEDIA_UNAVAILABLE` | UT-04, IT-07 |
| Servidor sem chave | sem `YouTube:ApiKey` | Buscar fica como era antes desta spec; a caixa do painel não aparece | CH-01, UT-04 |
| Caixa do painel e opção do comando | equipe marca e desmarca; `--external-searches` 3, 0 e 51 | vale na hora, só naquele bar; muda, desliga e é recusada | IT-03, IT-07 |
| Aviso de privacidade | `/privacidade` | mostra as duas frases novas, inteiras | IT-06 |
| Limpeza | 1, 8 e 31 dias depois | somem a ligação com a comanda, o resultado e os dados do vídeo; o veto continua | IT-08 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | a comanda 7 abre o endereço da busca da comanda 12 | 303 para Buscar, sem o texto nem os vídeos; a comanda 12 abre e vê | v5.0.0-8.2.2 | IT-06 |
| AB-02 | acesso | visitante sem sessão da equipe envia `aceitar=0` para `/admin/youtube` | 303 `/admin/entrar` e nada muda; com sessão, a caixa muda | v5.0.0-8.2.1 | IT-07 |
| AB-03 | recurso-caro | a comanda 12 dispara 40 buscas diferentes ao mesmo tempo | 5 saem e 35 recebem `EXTERNAL_LIMIT_REACHED`; a comanda 7 continua buscando | v5.0.0-2.4.1 | IT-03 |
| AB-04 | recurso-caro | várias comandas tentam gastar a cota do dia | a 26ª em 60 min e a 96ª no dia não saem do servidor; 61 minutos depois a busca volta | v5.0.0-2.4.1 | IT-05 |
| AB-05 | integracao | vídeo com título `<script>alert(1)</script>` | aparece como texto na página de resultados | v5.0.0-1.2.1 | IT-06 |
| AB-06 | integracao | alguém procura a chave da API na mensagem ou no log de uma falha | a chave não aparece | v5.0.0-13.3.1 | IT-04 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | nunca saem mais de 25 buscas em 60 minutos nem mais de 95 num dia de cota, e nenhuma comanda tem mais buscas respondidas numa noite do que o limite do bar | contrato (cota do YouTube) e regra de negócio | sequências de até 300 buscas, com 1 a 40 comandas, limites de 1 a 50, textos repetidos, falhas e novas tentativas, atravessando a virada da noite e a do dia de cota, no inverno e no verão | UT-03 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- **CH-01** — Dado o servidor sem `YouTube:ApiKey` e "Evidências" no catálogo e na playlist da casa, quando a comanda 12 abre Buscar sem texto, com "evidencias" e com "boate azul", então vê as sugestões, a música com "Pedir" e "Não achamos “boate azul” no catálogo do bar. Tente só o nome da música ou do artista.", sem o botão do YouTube (guarda: passa antes da mudança).

### 7.2 Testes Unitários
- **UT-01** — Dado vídeos com `embeddable` falso, `ytAgeRestricted`, `madeForKids` verdadeiro, `blocked` com BR, `allowed` sem BR, `allowed` com BR, `live`, `upcoming`, `private`, `unlisted` e duração `P0D`, quando o filtro roda, então passam só o de `allowed` com BR e o não listado.
- **UT-02** — Dado os instantes 2030-01-02 07:59:59 e 08:00:00 UTC e 2030-07-02 06:59:59 e 07:00:00 UTC, quando o dia de cota é calculado, então são 1 e 2 de janeiro e 1 e 2 de julho.
- **UT-03** — Dado sequências de buscas geradas pelo CsCheck, quando a regra que decide se uma chamada pode sair é aplicada a cada uma, então INV-01 vale em todos os momentos.
- **UT-04** — Dado a tela Buscar no bUnit, quando o bar está ligado e há texto pesquisado, com 4 e com 1 de 5 buscas, então aparece o botão com "Restam 4 de 5 buscas nesta noite." e com "Resta 1 de 5 buscas nesta noite."; sem texto pesquisado, com o bar desligado ou com a comanda bloqueada, nada. A caixa do painel tem o `aria-checked` certo e some sem chave ou com limite 0.

### 7.3 Testes de Integração
- **IT-01** — Dado o YouTube falso com 4 vídeos para "Boate Azul", um deles não incorporável, quando a comanda 12 busca, então sai uma `search.list` com exatamente os parâmetros da seção 6, fora a chave, e uma `videos.list` com os 4 códigos; voltam 3 itens na ordem recebida, com título e canal sem alteração, tipo Outro e 4 buscas restantes; `FindAsync` acha os três, e a busca comum não mostra nenhum até um deles ser importado por planilha.
- **IT-02** — Dado "Boate Azul" buscado pela comanda 12, quando a comanda 7 busca " BOATE AZÚL " 6 dias depois, então não há chamada e ela continua com 5; 7 dias e 1 minuto depois da primeira, há chamada nova. Com a resposta presa no servidor falso, a comanda 12 busca "Fio de Cabelo" e fecha a página: solta a resposta, a comanda 7 busca o mesmo texto e recebe os itens sem chamada nova. Com a resposta presa até as duas chamadas chegarem, as comandas 7 e 20 buscam "Chitãozinho": as duas recebem as mesmas músicas, com o mesmo `MediaId`, e cada uma gasta a sua. Com 90 caracteres, o `q` enviado tem 80.
- **IT-03** — Dado a comanda 12 com 5 buscas, quando 40 buscas diferentes chegam ao mesmo tempo, então 5 chamadas saem e 35 recebem `EXTERNAL_LIMIT_REACHED`; um texto já guardado ainda responde; a comanda 7 busca normalmente; na noite seguinte a 12 tem 5. Num bar com `--external-searches 3`, a 4ª recebe "Sua comanda já usou as 3 buscas desta noite. Procure no catálogo do bar."
- **IT-04** — Dado o YouTube falso respondendo 503 e depois 200, 503 duas vezes, 400, um corpo que não é JSON, 503 duas vezes no `videos.list` e uma resposta presa enquanto o relógio falso avança 6 s, quando a comanda 12 busca, então o primeiro caso dá resultado com 2 chamadas `search.list` e os outros dão `EXTERNAL_UNAVAILABLE` com as mesmas buscas de antes; o 400 não é repetido; a chave de teste não aparece no erro nem no log.
- **IT-05** — Dado um bar com 50 buscas por comanda, às 09:00 de São Paulo de 2030-01-01, quando saem 25 buscas, então a 26ª não gera chamada e 61 minutos depois volta a gerar; com 95 no dia, a 96ª não sai, nem num segundo host sobre o mesmo banco, nem às 04:59 do dia seguinte; às 05:00 sai. Em outro banco, depois de um 403 `quotaExceeded`, a busca seguinte não gera chamada até as 05:00 do dia seguinte.
- **IT-06** — Dado a comanda 12 na tela, quando envia "Boate Azul", então recebe 303, e a página de resultados, aberta duas vezes, sai com uma chamada só e mostra o título `<script>alert(1)</script>` como texto; a comanda 7 nesse endereço recebe 303 para Buscar; pedir dali uma música que outra comanda já pediu redesenha a página com o erro e status 422; a 6ª busca responde 429 com o texto; "a" volta a Buscar sem gastar; bloqueada, recebe 422 sem chamada; e `/privacidade` traz as duas frases novas, inteiras.
- **IT-07** — Dado os bares `rock` e `samba` com chave, quando a equipe do `rock` envia `aceitar=0`, então o botão some só no `rock`, a busca recebe "O bar não está aceitando músicas do YouTube." e pedir um vídeo de uma busca anterior recebe "Essa música não está disponível agora."; `aceitar=1` desfaz; sem sessão da equipe, 303 `/admin/entrar` e nada muda. Com `--external-searches 0` a caixa e os controles somem; com 51, saída 1 e o limite continua igual.
- **IT-08** — Dado uma busca da comanda 12, com um dos vídeos vetado no bar, quando `RunDailyJobsAsync` roda 1, 8 e 31 dias depois, então no 1º nenhuma linha das tabelas do Catalog tem a comanda 12; no 8º, nenhuma tem o texto buscado; no 31º, `FindAsync` devolve nulo para os vídeos de fora e a música importada continua; buscado de novo, o vídeo vetado fica fora do resultado.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando e a comanda 12 dentro, em Chromium, quando ela procura um texto único que o catálogo não tem, toca em "Não achou? Procurar no YouTube", recarrega a página de resultados e toca em "Pedir" em "Canção de Fora Um", então vê "Restam 4 de 5 buscas nesta noite." antes e depois de recarregar e "Pedido feito! É a 1ª da fila."; "canção de fora" em Buscar não mostra esse vídeo; as duas telas passam no axe.

### 7.6 Outros
- N/A — a carga é limitada pela própria cota, e a acessibilidade está nos E2E.

**Dublês e dados de teste:** módulos reais; bar, equipe e catálogo por `RunAdminAsync`. Nos IT, o YouTube falso é um servidor WireMock.Net em `tests/Juker.IntegrationTests/Catalog/`, com respostas escritas à mão no formato da seção 6, programadas por teste, contagem de chamadas e resposta que fica presa até o teste soltar (o `FakeHttpServer` só devolve gravações fixas); o host recebe `YouTube:ApiKey` e `YouTube:BaseUrl` por configuração, e o segundo host do IT-05, a mesma `ConnectionStrings:juker`. O IT-06 fica em `tests/Juker.IntegrationTests/Web/Guest/` e o IT-07, em `tests/Juker.IntegrationTests/Web/Admin/`. Nos E2E, o `SharedAppHost` sobe um servidor falso (`tests/Juker.TestKit.E2E/FakeVideoApi/`) e passa `YouTube__ApiKey` e `YouTube__BaseUrl` ao host: qualquer texto devolve `E2Evideo001` ("Canção de Fora Um", 3:25) e `E2Evideo002` ("Canção de Fora Dois", 4:10). O texto do E2E-01 é único por execução porque o resultado guardado vale para todos os bares.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006. Sem `YouTube:ApiKey`, nada muda para o cliente.
- **Dados/schema:** migrations aditivas no Catalog (buscas, contagem e origem da música) e no Venues (coluna do limite, padrão 5).
- **Compatibilidade:** `VenueRules` e o comando `venue` só ganham um campo com padrão.
- **Observabilidade:** uma linha de log por chamada ao YouTube, com a operação, a duração e o resultado, sem chave, texto nem comanda.
- **Rollback:** reverter o merge (as migrations aditivas podem ficar); para desligar sem reverter, `--external-searches 0` ou a caixa do painel.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regras puras e módulo Catalog**
- [x] Red: CH-01 passando antes de qualquer mudança; UT-01 a UT-03, IT-01 a IT-05 e IT-08 com a tag `SPEC-0014:<ID>`, falhando porque `IExternalCatalog` não existe
- [x] Green: filtro, regra da cota, contrato, migrations, busca, limpeza, `--external-searches` e `FakeExternalCatalog`
- [x] Refactor e validação (G2/G3)

**Fase 2: telas do cliente e painel**
- [x] Red: UT-04, IT-06 e IT-07 falhando porque as rotas não existem
- [x] Green: botão, página de resultados, caixa do painel e as frases em `/privacidade`
- [x] Refactor e validação (G2/G3)

**Fase 3: jornada**
- [x] Red: E2E-01 com page objects em `tests/Juker.E2ETests/Pages/Guest/`, falhando porque o host do E2E não tem YouTube falso
- [x] Green: servidor falso no `SharedAppHost` e a jornada passando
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 8/14: unit_venues exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_catalog exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 36s 028ms); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 596ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 15 aviso(s)) — 61e0eee | 2026-12-26 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:53.46); suíte completa (tools/recordings/refresh-youtube.sh sem suíte): test exit 0 (duration: 7m 02s 924ms); lint exit 0 () — 0a7b670 | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 3s 774ms) — 0a7b670 | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 5288def (nenhum blocker ou major; ACH-01 a ACH-05 minor) — fbad80d | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:49.29); test exit 0 (duration: 7m 03s 572ms); test_integration exit 0 (duration: 6m 34s 074ms); test_e2e exit 0 (duration: 6m 40s 879ms); arch_test exit 0 (duration: 3s 585ms); security_scan exit 0 ([90m10:53PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — a3c6ebd | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 3eb9afb (árvore suja) | 2026-12-26 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T01:02:47Z | review | minor | rollback-dados | Seção 8, Rollback: reverter o merge e deixar as migrations não basta depois de uma noite de uso. A versão anterior mostra na busca comum as músicas de fora (is_external), a importação dela não limpa a marca, e ela não tem a limpeza que apaga a ligação entre comanda e busca. |  |  |  |
| ACH-02 | 2026-12-27T01:02:47Z | review | minor | consulta-que-cresce | OldExternalsJob.cs:38-47: a linha esvaziada do vídeo de fora fica para sempre, mesmo sem veto nem falha; a busca comum varre a tabela inteira (8 ms com 100 mil linhas, 30 ms com 300 mil). | teste:tests/Juker.IntegrationTests/Catalog/ExternalCleanupTests.cs | Video_sem_veto_nem_falha_some_inteiro_e_o_marcado_guarda_so_a_marca: vermelho em 44b2a77, verde em 5288def (manual) | 2027-06-24 |
| ACH-03 | 2026-12-27T01:02:47Z | review | minor | entrada-externa | SearchLedger.cs:155-171: título ou canal com caractere nulo vindo do YouTube dá erro 500 em vez de busca indisponível, e cada tentativa gasta da cota do servidor. | teste:tests/Juker.IntegrationTests/Catalog/ExternalSearchTests.cs | Caractere_nulo_no_titulo_ou_no_canal_vira_espaco: vermelho em 44b2a77 (Postgres 22021), verde em 5288def (manual) | 2027-06-24 |
| ACH-04 | 2026-12-27T01:02:47Z | review | minor | teste-faltando | Sem teste: limpeza com dois bares de viradas diferentes, quotaExceeded na nova tentativa e no videos.list, chave e texto fora da telemetria do HttpClient. | teste:tests/Juker.IntegrationTests/Catalog/ExternalQuotaTests.cs | casos 9 a 12 em 1adac74 (ExternalCleanupTests, ExternalQuotaTests e ExternalFailureTests); cada um falhou com a quebra temporária correspondente (manual) | 2027-06-24 |
| ACH-05 | 2026-12-27T01:30:18Z | review | minor | teste-faltando | SetBannedHandler.cs:18-29: nenhum teste falha se o veto deixar de esperar a vez da limpeza; sem a espera, um veto gravado durante a limpeza das 05:15 pode sumir em cascata. O código está certo; falta o teste. | teste:tests/Juker.IntegrationTests/Catalog/ExternalCleanupTests.cs | Veto_espera_a_vez_da_limpeza_e_depois_e_gravado, em c543ae4 (branch da SPEC-0038): falhou com a espera do SetBannedHandler retirada (manual) | 2027-06-24 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Quem não acha a música no catálogo do bar procura no YouTube pelo celular e pede dali mesmo, sem digitar de novo. Cada comanda tem 5 buscas por noite, número que o bar muda ou zera, e o servidor nunca passa da cota gratuita. O gerente liga e desliga pelo painel. Só aparece vídeo que toca na TV e cabe no limite do bar. Sem a chave do YouTube, as telas ficam como antes.

### Como foi feito
Testes em `2ca3a8b`, `ad3af28` (esqueleto), `eee5336`, `34a57d7`, `ffe65f3`, `c2c193d`, `1adac74` e `44b2a77`; código em `84c7a44`, `f09ad23`, `d835748` e `5288def`.

- `SearchLedger` lê o resultado guardado e reserva a vaga da comanda, a da hora e a do dia numa transação curta, com uma trava única no Postgres. Nada fica aberto durante a chamada ao YouTube.
- As regras são puras: `SearchQuota` (cota) e `ExternalFilter` (o que pode tocar num bar).
- A chamada usa o `YouTubeClient` da SPEC-0016, com 5 s divididos entre as duas consultas e uma nova tentativa, que também gasta da cota.
- Vaga de comanda sem resposta há mais de 1 minuto, caso de processo que caiu, volta para a comanda; a cota do servidor continua gasta.
- A limpeza das 05:15 apaga a linha do vídeo vencido quando não há veto nem falha na TV; com um dos dois, guarda só a marca. Vetar, importar, buscar e limpar esperam a mesma vez.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| CH-01 | Vê as sugestões, a música com "Pedir" e "Não achamos “boate azul” no catálogo do bar. Tente só o nome da música ou do artista.", sem o botão do YouTube (guarda: passa… | PASS | `WithoutExternalSearchTests.cs`, `WithoutExternalSearchTests.cs`; CI 52040725869 do PR 44 |
| UT-01 | Passam só o de `allowed` com BR e o não listado | PASS | `ExternalFilterTests.cs`; CI 52040725869 do PR 44 |
| UT-02 | São 1 e 2 de janeiro e 1 e 2 de julho | PASS | `SearchQuotaTests.cs`; CI 52040725869 do PR 44 |
| UT-03 | INV-01 vale em todos os momentos | PASS | `SearchQuotaPropertyTests.cs`; CI 52040725869 do PR 44 |
| UT-04 | Aparece o botão com "Restam 4 de 5 buscas nesta noite." e com "Resta 1 de 5 buscas nesta noite."; sem texto pesquisado, com o bar desligado ou com a comanda… | PASS | `ExternalSongsTests.cs`, `ExternalSearchTests.cs`; CI 52040725869 do PR 44 |
| IT-01 | Sai uma `search.list` com exatamente os parâmetros da seção 6, fora a chave, e uma `videos.list` com os 4 códigos; voltam 3 itens na ordem recebida, com título e… | PASS | `ExternalSearchTests.cs`; CI 52040725869 do PR 44 |
| IT-02 | Não há chamada e ela continua com 5; 7 dias e 1 minuto depois da primeira, há chamada nova. Com a resposta presa no servidor falso, a comanda 12 busca "Fio de Cabelo"… | PASS | `ExternalSavedTests.cs`; CI 52040725869 do PR 44 |
| IT-03 | 5 chamadas saem e 35 recebem `EXTERNAL_LIMIT_REACHED`; um texto já guardado ainda responde; a comanda 7 busca normalmente; na noite seguinte a 12 tem 5. Num bar com… | PASS | `ExternalLimitTests.cs`, `FakeExternalCatalogTests.cs`; CI 52040725869 do PR 44 |
| IT-04 | O primeiro caso dá resultado com 2 chamadas `search.list` e os outros dão `EXTERNAL_UNAVAILABLE` com as mesmas buscas de antes; o 400 não é repetido; a chave de teste… | PASS | `ExternalFailureTests.cs`; CI 52040725869 do PR 44 |
| IT-05 | A 26ª não gera chamada e 61 minutos depois volta a gerar; com 95 no dia, a 96ª não sai, nem num segundo host sobre o mesmo banco, nem às 04:59 do dia seguinte; às… | PASS | `ExternalQuotaTests.cs`; CI 52040725869 do PR 44 |
| IT-06 | Recebe 303, e a página de resultados, aberta duas vezes, sai com uma chamada só e mostra o título `<script>alert(1)</script>` como texto; a comanda 7 nesse endereço… | PASS | `ExternalSearchTests.cs`; CI 52040725869 do PR 44 |
| IT-07 | O botão some só no `rock`, a busca recebe "O bar não está aceitando músicas do YouTube." e pedir um vídeo de uma busca anterior recebe "Essa música não está… | PASS | `FakeExternalCatalogTests.cs`, `ExternalSearchesOptionTests.cs`, `ExternalSongsTests.cs`, `OptionLimitsTests.cs`; CI 52040725869 do PR 44 |
| IT-08 | No 1º nenhuma linha das tabelas do Catalog tem a comanda 12; no 8º, nenhuma tem o texto buscado; no 31º, `FindAsync` devolve nulo para os vídeos de fora e a música… | PASS | `ExternalCleanupTests.cs`; CI 52040725869 do PR 44 |
| E2E-01 | Vê "Restam 4 de 5 buscas nesta noite." antes e depois de recarregar e "Pedido feito! É a 1ª da fila."; "canção de fora" em Buscar não mostra esse vídeo; as duas telas… | PASS | `ExternalSearchTests.cs`; CI 52040725869 do PR 44 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — 200 buscas guardadas ao mesmo tempo terminaram em 610 ms, e a pior leitura de outra tela nesse período levou 235 ms (medida da revisão, num clone); limite por comanda e cota conferidos com pedidos simultâneos, dois bares e dois hosts (IT-03 e IT-05)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Emenda a propor no Rollback (ACH-01): depois de uma noite de uso, voltar para a versão anterior deixa as músicas de fora na busca comum e guarda a ligação entre comanda e busca além do prazo; se a versão anterior importar um desses vídeos, a limpeza da versão nova o apaga 30 dias depois, junto com a entrada dele na playlist da casa. Falta um passo de dados logo ao voltar, antes de qualquer importação. Enquanto não há servidor no ar, nada disso acontece. Falta um teste para o veto dado no instante da limpeza (ACH-05), que entra na próxima spec do Catalog. A busca com a chave de verdade é da SPEC-0044.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 44, com merge commit.

### Pendências
Emenda a propor no Rollback (ACH-01): depois de uma noite de uso, voltar para a versão anterior deixa as músicas de fora na busca comum e guarda a ligação entre comanda e busca além do prazo; se a versão anterior importar um desses vídeos, a limpeza da versão nova o apaga 30 dias depois, junto com a entrada dele na playlist da casa. Falta um passo de dados logo ao voltar, antes de qualquer importação. Enquanto não há servidor no ar, nada disso acontece. Falta um teste para o veto dado no instante da limpeza (ACH-05), que entra na próxima spec do Catalog. A busca com a chave de verdade é da SPEC-0044.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Sai o endpoint JSON external-search com 10.000 unidades e tipo deduzido do título. Entram IExternalCatalog, página /youtube, 5 buscas por comanda, teto de 25 por hora e 95 por dia, caixa no painel e --external-searches. Colar link fica na SPEC-0046. | A busca do YouTube caiu para 100 por dia; o catálogo do bar virou o caminho principal e as telas passaram a ser páginas do servidor. | SPEC-0038, SPEC-0017, SPEC-0046 | thomas, 2026-12-24 |
