using AwesomeAssertions;
using CsCheck;
using Juker.Infrastructure.Telemetry;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

[Trait("Category", "Unit")]
public sealed class LogRedactorPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Texts = 5_000;

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-04")]
    public void INV_02_dado_proibido_em_qualquer_ponto_do_texto_nao_sobra_e_o_resto_sai_igual()
    {
        var kinds = new HashSet<string>(StringComparer.Ordinal);

        LeakyText.Any.Array[Texts].Sample(
            texts =>
            {
                foreach (var text in texts.OrderBy(text => text.Text.Length))
                {
                    kinds.Add(text.Kind);
                    ShouldBecome(new LogRedactor([text.Configured]), text.Text, text.Expected, text.Kind);
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: texts => $"{texts.Length} textos");

        kinds.Should().BeEquivalentTo(
            LeakyText.NetworkV4, LeakyText.NetworkV6, LeakyText.Cookie, LeakyText.Session, LeakyText.Secret);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-04")]
    public void INV_02_texto_sem_dado_proibido_sai_igual()
    {
        var redactor = new LogRedactor(["segredo-que-nao-aparece"]);

        LeakyText.Clean.Array[Texts].Sample(
            texts =>
            {
                foreach (var text in texts.OrderBy(text => text.Length))
                {
                    ShouldBecome(redactor, text, text, "limpo");
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: texts => $"{texts.Length} textos");
    }

    // Na mensagem, num valor e na exceção.
    private static void ShouldBecome(LogRedactor redactor, string text, string expected, string kind)
    {
        var redacted = redactor.Redact(new LogLine(text, [new("Detalhe", text)], text));

        redacted.Message.Should().Be(expected, "é o texto com {0}: {1}", kind, text);
        redacted.Data.Should().ContainSingle().Which.Should().Be(KeyValuePair.Create("Detalhe", expected));
        redacted.Exception.Should().Be(expected);
    }
}
