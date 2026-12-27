using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using CsCheck;
using Juker.Infrastructure.Telemetry;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>As promessas dos avisos em 3.000 noites geradas. A conferência só lê os textos: não sabe quando cada um devia sair.</summary>
[Trait("Category", "Unit")]
public sealed partial class VenueAlertsPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Nights = 3_000;

    private const string Offline = "sem sinal";
    private const string Silence = "silêncio";
    private const string Failing = "vídeos";
    private const string Back = "volta";

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-02")]
    public void INV_01_nenhum_texto_se_repete_nem_sai_solto_fora_da_noite_ou_com_a_musica_pausada()
    {
        var sent = new Dictionary<string, int>(StringComparer.Ordinal) { [Offline] = 0, [Silence] = 0, [Failing] = 0, [Back] = 0 };

        ReadNight.Any.Array[Nights].Sample(
            nights =>
            {
                // As mais curtas primeiro: se a regra quebra, a que aparece na falha é pequena.
                foreach (var night in nights.OrderBy(night => night.Stretches.Length))
                {
                    if (Check(night, sent) is { } problem)
                    {
                        Assert.Fail($"{problem}. Noite: {night}");
                    }
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: nights => $"{nights.Length} noites");

        // Regra que nunca fala cumpriria todas as promessas
        sent.Should().AllSatisfy(kind => kind.Value.Should().BePositive("o texto de {0} tem de sair em alguma noite", kind.Key));
    }

    private static string? Check(ReadNight night, Dictionary<string, int> sent)
    {
        var alerts = new VenueAlerts();
        var open = new HashSet<string>(StringComparer.Ordinal);
        var mostMinutes = 0;
        var started = false;
        DateOnly? current = null;
        foreach (var reading in night.Readings())
        {
            if (reading.Night != current)
            {
                (current, started) = (reading.Night, false);
                open.Clear();
            }

            started |= reading.SongNight == reading.Night || reading is { Online: true, Trouble: VenueTrouble.VideosFailing };
            foreach (var text in alerts.Read(reading))
            {
                var (kind, minutes) = Parse(text);
                sent[kind]++;
                var problem = kind switch
                {
                    _ when !started => "saiu fora da noite",
                    _ when reading.Paused => "saiu com a música pausada",
                    Offline when !reading.AcceptingRequests => "saiu com os pedidos pausados",
                    Back when open.Count == 0 => "saiu sem aviso antes",
                    Back when minutes < mostMinutes => $"tem menos que os {mostMinutes} min de um aviso",
                    not Back when open.Contains(kind) => "se repetiu antes da volta",
                    _ => null,
                };
                if (problem is not null)
                {
                    return $"\"{text}\" {problem}, em {reading}";
                }

                if (kind is Back)
                {
                    open.Clear();
                    continue;
                }

                mostMinutes = open.Count == 0 ? minutes : Math.Max(mostMinutes, minutes);
                open.Add(kind);
            }
        }

        return null;
    }

    // O aviso de vídeos falhando não tem minutos, e a volta dele diz 1 no mínimo.
    private static (string Kind, int Minutes) Parse(string text)
    {
        var match = Text().Match(text);
        match.Success.Should().BeTrue("\"{0}\" não é nenhum dos textos do contrato", text);
        var kind = match.Groups["offline"].Success ? Offline
            : match.Groups["silence"].Success ? Silence
            : match.Groups["back"].Success ? Back
            : Failing;
        var minutes = match.Groups["minutes"];
        return (kind, minutes.Success ? int.Parse(minutes.Value, CultureInfo.InvariantCulture) : 1);
    }

    [GeneratedRegex(
        """
        ^(
          (?<offline>TV\ do\ Bar\ do\ Rock\ sem\ sinal)\ há\ (?<minutes>\d+)\ min\.
          |(?<silence>Bar\ do\ Rock\ em\ silêncio)\ há\ (?<minutes>\d+)\ min\.
          |(?<back>Voltou\ ao\ normal\ no\ Bar\ do\ Rock)\ \((?<minutes>\d+)\ min\)\.
          |Os\ vídeos\ estão\ falhando\ no\ Bar\ do\ Rock\.
        )$
        """,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Text();
}
