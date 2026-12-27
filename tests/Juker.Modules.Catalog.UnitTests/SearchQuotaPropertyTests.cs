using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SearchQuotaPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Cases = 200;

    // O que o fornecedor faz com cada tentativa.
    private enum Answer
    {
        Good,
        Broken,
        GoodOnRetry,
        BrokenTwice,
        QuotaEnded,
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:UT-03")]
    public void Nenhuma_sequencia_de_buscas_passa_da_cota_do_servidor_nem_do_limite_da_comanda()
    {
        var seen = new Coverage();

        // Dado sequências de buscas em ritmos diferentes, no inverno e no verão
        Bars.Array[Cases].Sample(
            bars =>
            {
                foreach (var bar in bars)
                {
                    // Quando a regra decide cada uma, então a conta feita por fora nunca passa dos limites
                    new Simulation(bar, seen).Run();
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: bars => $"{bars.Length} sequências");

        // E os casos passaram por todas as recusas, pelas novas tentativas e pelas duas viradas
        seen.Should().BeEquivalentTo(new Coverage
        {
            Winter = true,
            Summer = true,
            ComandaRefused = true,
            HourFull = true,
            DayFull = true,
            EndedByProvider = true,
            RetrySent = true,
            RetryRefused = true,
            TextRepeated = true,
            NightTurned = true,
            QuotaDayTurned = true,
        });
    }

    private static Gen<Bar> Bars { get; } =
        from isSummer in Gen.Bool
        from startMinute in Gen.Int[0, 24 * 60]
        from limit in Gen.OneOf(Gen.Int[1, 5], Gen.Int[1, 50])
        from comandas in Gen.Int[1, 40]
        from longestGap in Gen.OneOf(Gen.Const(5), Gen.Const(90), Gen.Const(360), Gen.Const(1_200))
        from searches in Searches(comandas, longestGap).Array[1, 300]
        select new Bar(isSummer, startMinute, limit, searches);

    private static Gen<Search> Searches(int comandas, int longestGap) =>
        from gap in Gen.Int[0, longestGap * 1_000]
        from comanda in Gen.Int[1, comandas]
        from text in Gen.Int[0, 1_000]
        from answer in Gen.Frequency(
            (60, Gen.Const(Answer.Good)),
            (10, Gen.Const(Answer.Broken)),
            (15, Gen.Const(Answer.GoodOnRetry)),
            (10, Gen.Const(Answer.BrokenTwice)),
            (1, Gen.Const(Answer.QuotaEnded)))
        from delay in Gen.Int[0, 2_000]
        select new Search(TimeSpan.FromMilliseconds(gap), comanda, text, answer, TimeSpan.FromMilliseconds(delay));

    /// <param name="StartMinute">O minuto do dia, em UTC, em que a primeira busca pode sair.</param>
    private sealed record Bar(bool IsSummer, int StartMinute, int Limit, Search[] Searches);

    /// <param name="Gap">Quanto tempo depois da anterior ela chega.</param>
    /// <param name="Delay">Quanto o fornecedor demora em cada tentativa.</param>
    private sealed record Search(TimeSpan Gap, int Comanda, int Text, Answer Answer, TimeSpan Delay);

    private sealed record Coverage
    {
        public bool Winter { get; set; }

        public bool Summer { get; set; }

        public bool ComandaRefused { get; set; }

        public bool HourFull { get; set; }

        public bool DayFull { get; set; }

        public bool EndedByProvider { get; set; }

        public bool RetrySent { get; set; }

        public bool RetryRefused { get; set; }

        public bool TextRepeated { get; set; }

        public bool NightTurned { get; set; }

        public bool QuotaDayTurned { get; set; }
    }

    /// <summary>O servidor de mentira: guarda o que saiu, o que está no ar e o que foi respondido, e só pergunta à regra se pode.</summary>
    private sealed class Simulation(Bar bar, Coverage seen)
    {
        private static readonly TimeSpan Hour = TimeSpan.FromMinutes(60);

        private readonly List<DateTimeOffset> _sent = [];
        private readonly PriorityQueue<Action<DateTimeOffset>, DateTimeOffset> _next = new();
        private readonly Dictionary<(int Comanda, DateOnly Night), int> _answered = [];
        private readonly Dictionary<(int Comanda, DateOnly Night), int> _onAir = [];
        private readonly HashSet<int> _saved = [];
        private DateTimeOffset? _endedAt;

        public void Run()
        {
            var now = new DateTimeOffset(2030, bar.IsSummer ? 7 : 1, 10, 0, 0, 0, TimeSpan.Zero).AddMinutes(bar.StartMinute);
            var start = now;
            foreach (var search in bar.Searches)
            {
                now += search.Gap;
                Settle(now);
                Arrive(search, now);
            }

            Settle(DateTimeOffset.MaxValue);
            seen.Summer |= bar.IsSummer;
            seen.Winter |= !bar.IsSummer;
            seen.NightTurned |= NightOf(start) != NightOf(now);
            seen.QuotaDayTurned |= QuotaDayOf(start) != QuotaDayOf(now);
        }

        // O que já estava marcado para antes deste instante, na ordem.
        private void Settle(DateTimeOffset now)
        {
            while (_next.TryPeek(out _, out var at) && at <= now)
            {
                _next.Dequeue()(at);
            }
        }

        private void Arrive(Search search, DateTimeOffset now)
        {
            if (_saved.Contains(search.Text))
            {
                seen.TextRepeated = true;
                return;
            }

            var key = (search.Comanda, NightOf(now));
            var used = _answered.GetValueOrDefault(key) + _onAir.GetValueOrDefault(key);
            var verdict = SearchQuota.Check(used, bar.Limit, _sent, _endedAt, now);
            switch (verdict)
            {
                case SearchVerdict.ComandaLimitReached:
                    seen.ComandaRefused = true;
                    used.Should().BeGreaterThanOrEqualTo(bar.Limit, "a recusa por comanda em {0:O} tem de ter motivo", now);
                    break;
                case SearchVerdict.QuotaEnded:
                    used.Should().BeLessThan(bar.Limit, "o limite da comanda é conferido antes, em {0:O}", now);
                    ShouldBeClosed(now);
                    break;
                default:
                    used.Should().BeLessThan(bar.Limit, "a busca de {0:O} saiu", now);
                    Send(now);
                    _onAir[key] = _onAir.GetValueOrDefault(key) + 1;
                    _next.Enqueue(at => Finish(search, key, at), now + search.Delay);
                    break;
            }
        }

        private void Finish(Search search, (int Comanda, DateOnly Night) key, DateTimeOffset at)
        {
            switch (search.Answer)
            {
                case Answer.GoodOnRetry or Answer.BrokenTwice when SearchQuota.CanSend(_sent, _endedAt, at):
                    seen.RetrySent = true;
                    Send(at);
                    _next.Enqueue(end => Close(search, key, search.Answer == Answer.GoodOnRetry), at + search.Delay);
                    break;
                case Answer.GoodOnRetry or Answer.BrokenTwice:
                    seen.RetryRefused = true;
                    ShouldBeClosed(at);
                    Close(search, key, isAnswered: false);
                    break;
                case Answer.QuotaEnded:
                    _endedAt = at;
                    Close(search, key, isAnswered: false);
                    break;
                default:
                    Close(search, key, search.Answer == Answer.Good);
                    break;
            }
        }

        // Só a busca respondida gasta da comanda; a que falhou devolve a vaga.
        private void Close(Search search, (int Comanda, DateOnly Night) key, bool isAnswered)
        {
            _onAir[key]--;
            if (!isAnswered)
            {
                return;
            }

            _saved.Add(search.Text);
            _answered[key] = _answered.GetValueOrDefault(key) + 1;
            _answered[key].Should().BeLessThanOrEqualTo(bar.Limit, "comanda {0} na noite {1}", key.Comanda, key.Night);
        }

        private void Send(DateTimeOffset at)
        {
            _sent.Add(at);
            _sent.Count(sent => sent > at - Hour).Should().BeLessThanOrEqualTo(25, "na hora que acaba em {0:O}", at);
            _sent.Count(sent => QuotaDayOf(sent) == QuotaDayOf(at)).Should().BeLessThanOrEqualTo(95, "no dia de cota de {0:O}", at);
            (_endedAt is { } ended && QuotaDayOf(ended) == QuotaDayOf(at)).Should().BeFalse("a cota acabou no dia de {0:O}", at);
        }

        // A recusa pelo servidor tem de ter motivo.
        private void ShouldBeClosed(DateTimeOffset at)
        {
            var isHourFull = _sent.Count(sent => sent >= at - Hour) >= 25;
            var isDayFull = _sent.Count(sent => QuotaDayOf(sent) == QuotaDayOf(at)) >= 95;
            var hasEnded = _endedAt is { } ended && QuotaDayOf(ended) == QuotaDayOf(at);
            (isHourFull || isDayFull || hasEnded).Should().BeTrue("a recusa de {0:O} tem de ter motivo", at);

            seen.HourFull |= isHourFull;
            seen.DayFull |= isDayFull;
            seen.EndedByProvider |= hasEnded;
        }

        // As sequências cabem em janeiro ou em julho: a diferença da Califórnia é fixa em cada um.
        private DateOnly QuotaDayOf(DateTimeOffset instant) =>
            DateOnly.FromDateTime(instant.UtcDateTime.AddHours(bar.IsSummer ? -7 : -8));

        // São Paulo, três horas antes, com a virada às 06:00.
        private static DateOnly NightOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime.AddHours(-9));
    }
}
