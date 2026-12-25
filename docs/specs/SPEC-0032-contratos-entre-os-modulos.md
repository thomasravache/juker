---
id: SPEC-0032
title: Contratos entre os módulos
tier: full
type: foundation
user_facing: false
security: none
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: [SPEC-0031]
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "src/Modules/Sessions/Juker.Modules.Sessions.Contracts/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "src/Modules/Queue/Juker.Modules.Queue.Contracts/**", "src/Modules/Playback/Juker.Modules.Playback.Contracts/**", "src/Web/Juker.Web.Client/**", "src/Web/Juker.Web/Juker.Web.csproj", "tests/Juker.Fakes/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Juker.IntegrationTests.csproj", "tests/Juker.IntegrationTests/Contracts/**", "tests/Juker.ArchitectureTests/Juker.ArchitectureTests.csproj", "tests/Juker.ArchitectureTests/MediaProviderIsolation.cs", "tests/Juker.ArchitectureTests/SolutionScope.cs", "tests/Juker.ArchitectureTests/Rules/**", "tests/Juker.ArchitectureTests/Fixtures/**", "Directory.Packages.props", "Juker.slnx", "docs/testing.md"]
adrs: [ADR-0001, ADR-0006, ADR-0007, ADR-0020, ADR-0023, ADR-0026]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:6068fb33de2db8654683523fc71147db9bc6df7375cdd67f687942cab253ad89;emendas=0
---

# SPEC-0032 — Contratos entre os módulos

## 1. Visão Geral
Define, antes de qualquer tela ou regra, o que as cinco partes do Juker (bar, entrada, catálogo, fila e reprodução) dizem umas às outras. Com isso combinado, elas podem ser feitas ao mesmo tempo, cada uma testada com as outras "de mentira".

## 2. Motivação & Escopo
**Motivação:** no plano antigo, cinco specs usavam contratos que só nasceriam depois delas, e o código não compilaria. Publicar os contratos primeiro tira essa trava e permite duas specs por vez.

**Objetivos (dentro do escopo):**
- Os tipos públicos dos cinco `.Contracts`, exatamente como na seção 6.
- `tests/Juker.Fakes`: dublês em memória dos sete contratos, para os testes das próximas specs.
- Retirada do projeto `Juker.Web.Client` (WebAssembly), que o ADR-0020 dispensa, e ajuste da regra ARQ-07.
- Pacotes dos dois primeiros épicos já fixados em `Directory.Packages.props`.

**Não-objetivos (fora do escopo):**
- Implementar qualquer módulo, tela, tabela ou rota.
- Mudar o kit (`Juker.Infrastructure`, `Juker.SharedKernel`), o host ou o TestKit: é a SPEC-0033 e a SPEC-0034.

## 3. Dependências
- **Implementações necessárias:** SPEC-0031, porque ela muda o projeto de testes de integração e o de arquitetura.
- **Contratos consumidos:** N/A — é a origem dos contratos.
- **Pré-requisitos externos:** N/A — os pacotes vêm do nuget.org, sem conta.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Segue o ADR-0001 (um módulo só enxerga o `.Contracts` do outro) e o ADR-0006 (chamada direta entre módulos). Os `.csproj` dos `.Contracts` já existem, vazios.

**Decisão:** um tipo público por arquivo, registros imutáveis, sem dependência além do `Juker.SharedKernel` e de outro `.Contracts` (só Queue → Catalog e Sessions). Regra que recusa volta como `Result` com código e texto; "não achei" volta como `null`. Os dublês ficam num projeto próprio, que referencia só os `.Contracts`.

**Justificativa:** com o contrato fechado, a fronteira entre módulos deixa de ser decidida por quem chegar primeiro.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** cada spec criar o próprio contrato (é o que travava o plano antigo); eventos entre módulos (nenhum efeito dos épicos 1 e 2 precisa deles, ADR-0023); biblioteca de mock (cada teste repetiria a mesma preparação).

**ADRs:** ADR-0001, ADR-0006, ADR-0007 (fonte de vídeo trocável), ADR-0020 (sai o WebAssembly), ADR-0023 (sem eventos) e ADR-0026 (dublês escritos à mão).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — só tipos e três funções puras.
- **Segurança:** o código de sessão aparece só em `GuestSession`, `StaffSession` e `TvSession`, nunca nas identidades — UT-04.
- **Privacidade e dados pessoais:** a chave de rede entra como parâmetro e não aparece em nenhum tipo de resposta — UT-04.
- **Disponibilidade e resiliência:** N/A — o que pode ser repetido sem efeito dobrado está dito no comentário de cada operação e é provado em cada módulo.
- **Acessibilidade (UI):** N/A — sem tela.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** os tipos públicos dos cinco `.Contracts` são a única forma de um módulo ou tela falar com outro.
Cada operação recebe o bar, ou uma identidade que já o contém. Quem recebe só um código de sessão devolve de quem ele é, ou `null`.
O texto do erro (`Error.Message`) é, em português, o que a tela mostra; o código (`Error.Code`) é estável.
Specs seguintes podem acrescentar membros sem emendar esta; mudar ou tirar um membro pede emenda.
Nomes, tipos, valores padrão e comentários abaixo são o contrato: um tipo por arquivo, com o mesmo nome.

```csharp
// ===== Juker.Modules.Venues.Contracts =====
// Um bar. As páginas do cliente ficam em /b/{Slug}.
public sealed record VenueInfo(VenueId Id, string Slug, string Name);
// Regras da noite de um bar.
public sealed record VenueRules
{
    public required int ComandaMin { get; init; }
    public required int ComandaMax { get; init; }
    // Músicas esperando por comanda, somando os aparelhos dela.
    public int MaxPendingPerComanda { get; init; } = 3;
    public TimeSpan MaxVideoDuration { get; init; } = TimeSpan.FromMinutes(10);
    // Tempo até a mesma música poder ser pedida de novo.
    public TimeSpan RepeatWindow { get; init; } = TimeSpan.FromMinutes(60);
    // Hora em que a noite vira.
    public TimeOnly NightCutoff { get; init; } = new(6, 0);
    public string TimeZoneId { get; init; } = "America/Sao_Paulo";
    // Se o número está na faixa de comandas do bar.
    public bool AcceptsComanda(int comanda) => comanda >= ComandaMin && comanda <= ComandaMax;
    // A noite do instante: a data local depois de descontar a virada.
    public DateOnly NightOf(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId));
        return DateOnly.FromDateTime(local.DateTime - NightCutoff.ToTimeSpan());
    }
    // O instante em que a noite deste instante acaba.
    public DateTimeOffset NightEndsAt(DateTimeOffset instant)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        var end = NightOf(instant).AddDays(1).ToDateTime(NightCutoff);
        return new DateTimeOffset(end, zone.GetUtcOffset(end));
    }
}
// Bares e as regras de cada um.
public interface IVenuesModule
{
    Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken);
    // As regras em vigor. Bar que não existe é erro de programação (exceção).
    Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken);
}
// Pessoa da equipe com sessão válida no painel do bar.
public sealed record StaffIdentity(Guid StaffId, VenueId Venue, string Name);
// Sessão recém-aberta. O Token vai só para o cookie; o banco guarda o hash.
public sealed record StaffSession(StaffIdentity Staff, string Token, DateTimeOffset ExpiresAt);
// Contas e sessões da equipe do bar.
public interface IStaffAccounts
{
    //   network: Chave de rede de quem tenta (só para o limite de tentativas; não é gravada).
    Task<Result<StaffSession>> SignInAsync(string userName, string password, string network, CancellationToken cancellationToken);
    // De quem é a sessão, ou null se o código não existe, venceu ou foi encerrado.
    Task<StaffIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken);
    Task SignOutAsync(string token, CancellationToken cancellationToken);
}

// ===== Juker.Modules.Sessions.Contracts =====
// O código da TV em vigor.
//   Code: 4 dígitos, para digitar.
//   Pass: Passe longo, para o QR.
//   ExpiresAt: Quando a TV passa a mostrar o próximo.
public sealed record VenuePin(string Code, string Pass, DateTimeOffset ExpiresAt);
// Cliente que entrou: a comanda dele, nesta noite, neste bar, por este aparelho.
public sealed record GuestIdentity(VenueId Venue, DateOnly Night, int Comanda, Guid DeviceId);
// Sessão recém-aberta. O Token vai só para o cookie; o banco guarda o hash.
public sealed record GuestSession(GuestIdentity Guest, string Token, DateTimeOffset ExpiresAt);
// Tentativa de entrar com uma comanda.
//   Venue: O bar da página.
//   Comanda: Número digitado.
//   Code: Os 4 dígitos digitados ou o passe do QR.
//   DeviceId: Código aleatório do aparelho.
//   Network: Chave de rede (só para o limite de tentativas; não é gravada).
public sealed record EntryAttempt(VenueId Venue, int Comanda, string Code, Guid DeviceId, string Network);
// Código da TV e entrada das comandas.
public interface ISessionsModule
{
    Task<VenuePin> GetPinAsync(VenueId venue, CancellationToken cancellationToken);
    Task<Result<GuestSession>> EnterAsync(EntryAttempt attempt, CancellationToken cancellationToken);
    // De quem é a sessão, ou null se o código não existe, a noite virou ou ela foi encerrada.
    Task<GuestIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken);
    Task LeaveAsync(string token, CancellationToken cancellationToken);
    // Encerra todas as entradas do bar e troca o código e o passe na hora.
    Task ResetAsync(VenueId venue, CancellationToken cancellationToken);
}

// ===== Juker.Modules.Catalog.Contracts =====
// Tipo do vídeo, escolhido por uma pessoa na importação; nunca deduzido.
public enum MediaKind
{
    Clip,
    Karaoke,
    Lyric,
    Live,
    Other,
}
// Uma música do catálogo, como ela aparece nas telas.
public sealed record MediaItem
{
    public required Guid MediaId { get; init; }
    // Quem fornece o vídeo (youtube).
    public required string Provider { get; init; }
    // O código do vídeo no fornecedor.
    public required string ExternalId { get; init; }
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required MediaKind Kind { get; init; }
    public required TimeSpan Duration { get; init; }
    public Uri? Thumbnail { get; init; }
    // Falso se o vídeo não toca mais ou se este bar o vetou.
    public required bool Playable { get; init; }
}
// Catálogo de músicas e playlist da casa.
public interface ICatalogModule
{
    // Até 20 músicas que tocam neste bar. Texto com menos de 2 caracteres devolve vazio.
    Task<IReadOnlyList<MediaItem>> SearchAsync(VenueId venue, string text, bool karaokeOnly, CancellationToken cancellationToken);
    Task<MediaItem?> FindAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken);
    // A playlist da casa, na ordem do bar, só com o que toca.
    Task<IReadOnlyList<MediaItem>> GetHousePlaylistAsync(VenueId venue, CancellationToken cancellationToken);
    // O vídeo não toca mais em bar nenhum: sai da busca e das playlists da casa.
    Task MarkUnplayableAsync(Guid mediaId, CancellationToken cancellationToken);
    // Veta (ou libera) a música neste bar. Importar de novo não desfaz o veto.
    Task SetBannedAsync(VenueId venue, Guid mediaId, bool banned, CancellationToken cancellationToken);
}

// ===== Juker.Modules.Queue.Contracts =====
// Um pedido na fila, ou uma música da playlist da casa que está tocando.
public sealed record QueueItem
{
    public required Guid RequestId { get; init; }
    public required MediaItem Media { get; init; }
    // A comanda que pediu; null é a playlist da casa.
    public int? Comanda { get; init; }
    // O aparelho que pediu; null na playlist da casa.
    public Guid? DeviceId { get; init; }
    public required DateTimeOffset RequestedAt { get; init; }
    // Quando começou a tocar; null enquanto espera.
    public DateTimeOffset? StartedAt { get; init; }
    // 1 é a próxima; 0 é a que toca.
    public required int Position { get; init; }
    // Soma das durações dos pedidos na frente, sem contar a que toca.
    public required TimeSpan WaitAhead { get; init; }
}
// A fila do bar agora: a que toca, as próximas na ordem justa e se o bar aceita pedidos.
public sealed record QueueSnapshot(QueueItem? Now, IReadOnlyList<QueueItem> Next, bool AcceptingRequests);
// Como um pedido acabou.
public enum FinishReason
{
    Played,
    Skipped,
    Removed,
    Failed,
}
// Um pedido da comanda que já acabou nesta noite.
public sealed record FinishedItem(Guid RequestId, MediaItem Media, FinishReason Reason, DateTimeOffset FinishedAt);
// Fila justa: única fonte da verdade sobre o que toca e o que vem depois.
public interface IQueueModule
{
    Task<QueueSnapshot> GetAsync(VenueId venue, CancellationToken cancellationToken);
    // Pede uma música. Repetir um pedido da própria comanda que ainda espera devolve o mesmo pedido.
    Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken);
    // O cliente tira um pedido feito por este aparelho que ainda espera.
    Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId, CancellationToken cancellationToken);
    // Os últimos pedidos da comanda que acabaram nesta noite, o mais novo primeiro (menos os que ela mesma tirou).
    Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken);
    // O gerente tira qualquer pedido que ainda espera.
    Task<Result> RemoveAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken);
    // Para ou volta a receber pedidos. Vale até a virada da noite.
    Task SetAcceptingRequestsAsync(VenueId venue, bool accepting, CancellationToken cancellationToken);
    // Tira todos os pedidos que esperam. A que toca continua.
    Task ClearAsync(VenueId venue, CancellationToken cancellationToken);
    // Se nada toca, começa a próxima: o primeiro pedido da ordem justa ou, sem pedidos, uma da playlist da casa.
    // Com houseFirst, a da casa vem antes dos pedidos. Devolve a que está tocando.
    Task<QueueItem?> StartAsync(VenueId venue, bool houseFirst, CancellationToken cancellationToken);
    // Encerra a que toca. Se requestId não é ela, nada muda e devolve falso.
    Task<bool> FinishAsync(VenueId venue, Guid requestId, FinishReason reason, CancellationToken cancellationToken);
}
// Comandas impedidas de pedir até a virada da noite.
public interface IComandaBlocks
{
    // Bloqueia, tira os pedidos que esperam e pula a música dela se estiver tocando.
    Task<Result> BlockAsync(VenueId venue, int comanda, CancellationToken cancellationToken);
    // Devolve o direito de pedir; os pedidos tirados não voltam.
    Task UnblockAsync(VenueId venue, int comanda, CancellationToken cancellationToken);
    Task<bool> IsBlockedAsync(VenueId venue, int comanda, CancellationToken cancellationToken);
    // As comandas bloqueadas nesta noite, em ordem crescente.
    Task<IReadOnlyList<int>> ListAsync(VenueId venue, CancellationToken cancellationToken);
}

// ===== Juker.Modules.Playback.Contracts =====
// Por que a TV não toca.
public enum PlayerProblem
{
    // O navegador da TV bloqueou o som.
    SoundBlocked,
    // O player do YouTube não abriu.
    PlayerNotReady,
    // A música está parada há 30 segundos ou mais, sem ninguém ter pausado.
    NotAdvancing,
    // As últimas músicas falharam; a TV tenta de novo a cada 30 segundos.
    VideosFailing,
}
// Situação da TV do bar.
public sealed record PlayerStatus
{
    // Se este bar tem uma TV conectada.
    public required bool Connected { get; init; }
    // Se a TV falou com o Juker nos últimos 15 segundos.
    public required bool Online { get; init; }
    public DateTimeOffset? LastSeenAt { get; init; }
    public required bool Paused { get; init; }
    public DateTimeOffset? PausedAt { get; init; }
    // Ponto da música que toca.
    public required TimeSpan Position { get; init; }
    public PlayerProblem? Problem { get; init; }
}
// A TV conectada de um bar.
public sealed record TvIdentity(VenueId Venue);
// TV recém-conectada. O Token vai só para o cookie; o banco guarda o hash.
public sealed record TvSession(TvIdentity Tv, string Token, DateTimeOffset ExpiresAt);
// A TV do bar: conexão, situação e controles.
public interface IPlaybackModule
{
    Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken);
    // Pausa ou continua. A pausa vale até a virada da noite.
    Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken);
    // Pula a que toca e tira da pausa. Se requestId não é ela, nada muda.
    Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken);
    // Conecta uma TV nova; a anterior deste bar deixa de valer.
    Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken);
    // De que bar é a TV, ou null se o código não vale mais.
    Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken);
}
```

**Dublês em `tests/Juker.Fakes`**, um por interface e um arquivo para cada um, na raiz do projeto (`FakeQueue.cs`), para duas specs não mexerem no mesmo arquivo: `FakeVenues`, `FakeStaffAccounts`, `FakeSessions`, `FakeCatalog`, `FakeQueue`, `FakeComandaBlocks`, `FakePlayback`. Guardam tudo em memória e usam `TimeProvider`. Cada um tem métodos para preparar dados (por exemplo `FakeVenues.Add(VenueInfo, VenueRules)`, `FakeStaffAccounts.Add(StaffIdentity, userName, password)`, `FakeSessions.Open(GuestIdentity) → token`, `FakeCatalog.Add(MediaItem)` e `FakeCatalog.SetHousePlaylist(VenueId, params string[] videoIds)`). `FakeQueue` usa ordem de chegada, porque a ordem justa é da SPEC-0018, e obedece a `houseFirst` com a playlist da casa do `ICatalogModule` registrado.
- `services.AddJukerFakes()` põe os sete no lugar dos registros que existirem, como singletons: serve para testar telas e o host.
- `services.AddJukerFake<FakeVenues>()` põe um só: serve para testar um módulo de verdade, que não pode ser trocado junto.

**Pacotes fixados** em `Directory.Packages.props`: `System.CommandLine` 2.0.16, `CsvHelper` 34.1.0, `Net.Codecrete.QrCodeGenerator` 3.2.1, `Jint` 4.18.2 e `CsCheck` 5.0.2. Sai `Microsoft.AspNetCore.Components.WebAssembly`.

**ARQ-07** passa a permitir tipo com "YouTube" no nome só em `Juker.Modules.Catalog.Infrastructure`. O player da TV vira JavaScript, vigiado por outra regra (SPEC-0007).

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. O que cita `Juker.Web.Client` hoje: `Juker.slnx`, `Directory.Packages.props`, `src/Web/Juker.Web/Juker.Web.csproj`, `tests/Juker.ArchitectureTests` (`SolutionScope`, `MediaProviderIsolation`, regra e fixture ARQ-07) e `docs/testing.md`.

**Liberdade de implementação:** estrutura interna dos dublês e nomes dos métodos de preparação além dos citados.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Noite antes da virada | 05:59 de sábado em São Paulo, virada às 06:00 | noite de sexta | UT-01 |
| Noite na virada | 06:00 de sábado em São Paulo | noite de sábado | UT-01 |
| Virada configurada | virada às 04:30, instantes 04:29 e 04:30 | dia anterior e dia atual | UT-01 |
| Fim da noite | 23:00 de sexta e 05:59 de sábado, virada às 06:00 | sábado às 06:00 nos dois casos | UT-02 |
| Comanda dentro da faixa | faixa 1–300, comandas 1, 150 e 300 | aceitas | UT-03 |
| Comanda fora da faixa | faixa 1–300, comandas 0, 301 e -5 | recusadas | UT-03 |
| Contratos sem dado de rede nem código exposto | tipos públicos dos cinco `.Contracts` | rede só como entrada; `Token` só nas três sessões | UT-04 |
| Dublês no lugar dos módulos | host de teste com `AddJukerFakes()`; com `AddJukerFake<FakeVenues>()` | as sete interfaces respondem com o que foi preparado; só uma é trocada | IT-01 |
| Sem WebAssembly | `Juker.slnx`, os `.csproj` e o `Directory.Packages.props` | nenhum cita o projeto nem o pacote do WebAssembly; o host sobe e `/health/ready` responde 200 | IT-02 |
| ARQ-07 nova | tipo com "YouTube" num módulo Queue e outro em `Juker.Web.Client.Tv` | a regra aponta os dois e aceita o de `Catalog.Infrastructure` | IT-03 |

### 6.2 Casos de Abuso
N/A — a spec só cria tipos, três funções puras e dublês de teste; nenhum acesso, dado, entrada ou custo novo.

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | a noite nunca volta no tempo: instante maior dá noite igual ou maior, e o instante sempre vem antes de `NightEndsAt` dele | regra de negócio: limites, bloqueios e entradas valem por noite | instantes de 2020 a 2040, viradas de 00:00 a 12:00 | UT-05 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — funcionalidade nova; as regras de arquitetura existentes seguem protegendo a base.

### 7.2 Testes Unitários
- **UT-01** — Dado as regras de um bar com virada às 06:00 e outro com virada às 04:30, quando `NightOf` recebe os instantes da tabela (um minuto antes, na virada e às 23:00), então devolve a noite esperada em cada caso.
- **UT-02** — Dado a virada às 06:00, quando `NightEndsAt` recebe 23:00 de sexta e 05:59 de sábado em São Paulo, então devolve sábado às 06:00 de São Paulo nos dois casos.
- **UT-03** — Dado a faixa de comandas 1–300, quando `AcceptsComanda` recebe 1, 150, 300, 0, 301 e -5, então aceita as três primeiras e recusa as outras.
- **UT-04** — (guarda: passa assim que os tipos existem) Dado os tipos públicos dos cinco `.Contracts`, quando inspecionados, então só `GuestSession`, `StaffSession` e `TvSession` têm `Token`, e `Network` só existe em `EntryAttempt` e no parâmetro de `SignInAsync`.
- **UT-05** — Dado pares de instantes e viradas gerados pelo CsCheck, quando `NightOf` e `NightEndsAt` são aplicados, então a ordem das noites acompanha a dos instantes e todo instante vem antes do fim da própria noite.

### 7.3 Testes de Integração
- **IT-01** — Dado o host de teste com `AddJukerFakes()`, um bar, uma sessão de cliente e duas músicas preparados, quando cada uma das sete interfaces é resolvida e lida, então todas respondem com os dados preparados; e num host só com `AddJukerFake<FakeVenues>()`, `IVenuesModule` é o dublê e nenhuma das outras seis interfaces resolve para um tipo de `Juker.Fakes`. Isso se lê nos registros, sem criar os serviços: um módulo de verdade pode entrar antes dos que ele usa.
- **IT-02** — Dado o `Juker.slnx`, os `.csproj` de `src/` e `tests/` e o `Directory.Packages.props`, quando lidos, então nenhum cita `Juker.Web.Client` nem `Microsoft.AspNetCore.Components.WebAssembly`; e o host sobe com o Postgres do TestKit e `/health/ready` responde 200.
- **IT-03** — Dado o fixture de violações com um tipo "YouTube" no módulo Queue, um em `Juker.Web.Client.Tv` (o `YouTubePlayer`, que já existe e a regra de hoje aceita) e um em `Juker.Modules.Catalog.Infrastructure`, quando a regra ARQ-07 roda, então aponta os dois primeiros e aceita o terceiro. Substitui a parte do SPEC-0003:IT-02 que aceitava o `YouTubePlayer`.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`); quem prova o uso são os testes de cada módulo.

### 7.5 Testes E2E
- N/A — nenhuma jornada de usuário muda: não há tela nem rota nesta spec.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade.

**Dublês e dados de teste:** os próprios `Juker.Fakes`, sem biblioteca de mock.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — sem tabela.
- **Compatibilidade:** N/A — nenhum consumidor existe ainda.
- **Observabilidade:** N/A — sem comportamento em execução.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: contratos e regras puras**
- [x] Red: UT-01 a UT-03 e UT-05 com a tag `SPEC-0032:<ID>`, falhando porque as três funções não existem; UT-04 escrito junto, como guarda
- [x] Green: os tipos dos cinco `.Contracts`, um por arquivo, com a documentação da seção 6
- [x] Refactor e validação (G2/G3)

**Fase 2: dublês**
- [x] Red: IT-01, falhando porque `AddJukerFakes` e `AddJukerFake` não existem
- [x] Green: projeto `tests/Juker.Fakes` na solução, referenciado pelos testes de integração
- [x] Refactor e validação (G2/G3)

**Fase 3: saída do WebAssembly e regra ARQ-07**
- [x] Red: IT-02 e IT-03, falhando porque o projeto WebAssembly ainda está na solução e a regra de hoje aceita o `YouTubePlayer`
- [x] Green: remover `Juker.Web.Client`, ajustar ARQ-07, fixar os pacotes e atualizar `docs/testing.md`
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
| G1 Red | PASS | verify G1: PASS; suíte completa (Directory.Packages.props e mais 1 sem suíte): test exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit) — 334f808 | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:07.36); suíte completa (Directory.Packages.props e mais 1 sem suíte): test exit 0 (duration: 1m 47s 916ms); lint exit 0 () — cc20a70 | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 1s 437ms) — cc20a70 | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em cc20a70 (0 blocker, 0 major, 2 minor) — cc20a70 | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:09.93); test exit 0 (duration: 1m 38s 225ms); test_integration exit 0 (duration: 1m 45s 477ms); test_e2e exit 0 (duration: 24s 625ms); arch_test exit 0 (duration: 1s 442ms); security_scan exit 0 ([90m1:47AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — e0d6e07 | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — c512c6b (árvore suja) | 2026-12-25 |

### Histórico de reprovações
- G4 FAIL 2026-12-25 — CHANGES_REQUESTED em 48d9707: dublês sem teste (73% das linhas novas, CI pede 80%) e quatro diferenças menores para as SPEC-0013, 0018 e 0020 — 57a58a0
- G4 PASS 2026-12-25 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T04:21:31Z | review | major | dubles-sem-teste | Boa parte de tests/Juker.Fakes (remover, limpar, pausar, pular, entrar e sair, banir, desbloquear, bloqueio que tira pedidos) não roda em nenhum teste; medido 73% das linhas novas, abaixo dos 80% do CI | teste:tests/Juker.IntegrationTests/Contracts/FakeQueueTests.cs | testes e89bae8, 3dcde2b e 82527f2; o Reviewer quebrou cada comportamento numa cópia e os testes falharam; 484/488 linhas cobertas em cc20a70; o job coverage do CI cobra 80% (manual) | 2027-06-23 |
| ACH-02 | 2026-12-25T04:21:31Z | review | minor | duble-diverge-do-modulo | FakePlayback.cs:54: pausar de novo troca PausedAt; a SPEC-0020 mantém a primeira hora | teste:tests/Juker.IntegrationTests/Contracts/FakePlaybackTests.cs | Pausar_de_novo_na_mesma_noite_mantem_a_primeira_hora falha em 3dcde2b e passa em cc20a70 (manual) | 2027-06-23 |
| ACH-03 | 2026-12-25T04:21:32Z | review | minor | duble-diverge-do-modulo | FakePlayback.cs:45: Problem continua preenchido com a TV fora do ar; na SPEC-0020 é nulo | teste:tests/Juker.IntegrationTests/Contracts/FakePlaybackTests.cs | TV_fora_do_ar_nao_mostra_problema falha em 3dcde2b e passa em cc20a70 (manual) | 2027-06-23 |
| ACH-04 | 2026-12-25T04:21:33Z | review | minor | duble-diverge-do-modulo | FakeSessions.cs: código anterior sem os 15 minutos a mais, espaço nas pontas recusado e reentrada que não encerra a sessão antiga, diferente da SPEC-0013 | teste:tests/Juker.IntegrationTests/Contracts/FakeSessionsTests.cs | três testes de código anterior, espaço e reentrada falham em 3dcde2b e passam em cc20a70 (manual) | 2027-06-23 |
| ACH-05 | 2026-12-25T04:21:34Z | review | minor | duble-diverge-do-modulo | FakeQueue.cs:150-164: FinishAsync aceita Removed; na SPEC-0018 lança ArgumentOutOfRangeException | teste:tests/Juker.IntegrationTests/Contracts/FakeQueueTests.cs | Terminar_como_tirada_e_erro_de_programacao falha em 3dcde2b e passa em cc20a70 (manual) | 2027-06-23 |
| ACH-06 | 2026-12-25T04:42:05Z | review | minor | duble-diverge-do-modulo | FakePlayback.cs:82: SkipAsync não começa a próxima com NotAdvancing; na SPEC-0020 só soundBlocked e playerNotReady impedem |  |  |  |
| ACH-07 | 2026-12-25T04:42:06Z | review | minor | concorrencia-sem-teste | FakeQueueConcurrencyTests.cs:80-104: falta uma rodada de pulos simultâneos com a TV no ar |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Os cinco módulos já têm os contratos que os outros usam: 25 tipos nos `.Contracts`, com as contas da noite do bar e da faixa de comandas em `VenueRules`. O projeto `Juker.Fakes` traz um dublê para cada uma das sete interfaces, para uma spec ser feita e testada antes de o módulo de verdade existir. O WebAssembly saiu da solução, e a regra ARQ-07 aceita tipos do YouTube só em `Juker.Modules.Catalog.Infrastructure`. Os cinco pacotes dos épicos estão com a versão fixada.

### Como foi feito
Testes em `4bf3ee0` (esqueleto), `d13befa` e `334f808`; código em `aee61f7`, `b0a9495` e `48d9707`. A primeira revisão pediu mudanças: os testes `e89bae8`, `3dcde2b` e `82527f2` cobriram os dublês, e `cc20a70` corrigiu oito diferenças para as SPEC-0013, 0018 e 0020. Merge `e0d6e07`.

- Os dublês são singletons e chamam os outros contratos num escopo próprio, para conviver com módulos de verdade.
- Fora do que a spec cita, `Microsoft.Extensions.Validation` 10.0.16 foi fixado em `Directory.Packages.props`. É dependência indireta do `bunit`, só em teste; sem o WebAssembly ela voltaria para uma versão com falha conhecida (GHSA-rqwp-67g9-2w53). A revisão confirmou que cabe no ADR-0017.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Devolve a noite esperada em cada caso | PASS | `VenueRulesTests.cs`; CI 51726918991 do PR 25 |
| UT-02 | Devolve sábado às 06:00 de São Paulo nos dois casos | PASS | `VenueRulesTests.cs`; CI 51726918991 do PR 25 |
| UT-03 | Aceita as três primeiras e recusa as outras | PASS | `VenueRulesTests.cs`; CI 51726918991 do PR 25 |
| UT-04 | Só `GuestSession`, `StaffSession` e `TvSession` têm `Token`, e `Network` só existe em `EntryAttempt` e no parâmetro de `SignInAsync` | PASS | `ContractsExposureTests.cs`; CI 51726918991 do PR 25 |
| UT-05 | A ordem das noites acompanha a dos instantes e todo instante vem antes do fim da própria noite | PASS | `VenueRulesTests.cs`; CI 51726918991 do PR 25 |
| IT-01 | Todas respondem com os dados preparados; e num host só com `AddJukerFake<FakeVenues>()`, `IVenuesModule` é o dublê e nenhuma das outras seis interfaces resolve para… | PASS | `FakeCatalogTests.cs`, `FakeComandaBlocksTests.cs`, `FakePlaybackTests.cs`, `FakeQueueConcurrencyTests.cs`, `FakeQueueTests.cs`, `FakeSessionsTests.cs`, `FakesNightTests.cs`, `ModuleFakesTests.cs`; CI 51726918991 do PR 25 |
| IT-02 | Nenhum cita `Juker.Web.Client` nem `Microsoft.AspNetCore.Components.WebAssembly`; e o host sobe com o Postgres do TestKit e `/health/ready` responde 200 | PASS | `WebAssemblyRemovalTests.cs`; CI 51726918991 do PR 25 |
| IT-03 | Aponta os dois primeiros e aceita o terceiro. Substitui a parte do SPEC-0003:IT-02 que aceitava o `YouTubePlayer` | PASS | `MediaProviderIsolation.cs`; CI 51726918991 do PR 25 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — a suíte completa levou 1 min 38 s no G5; dublês sem impasse em 25 rodadas de chamadas simultâneas
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Dois achados menores ficam para a SPEC-0020: o dublê da TV não começa a próxima música ao pular quando a atual está parada (ACH-06), e falta uma rodada de pulos simultâneos com a TV no ar (ACH-07).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 25, com merge commit.

### Pendências
Nenhuma spec nova. Dois achados menores ficam para a SPEC-0020: o dublê da TV não começa a próxima música ao pular quando a atual está parada (ACH-06), e falta uma rodada de pulos simultâneos com a TV no ar (ACH-07).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
