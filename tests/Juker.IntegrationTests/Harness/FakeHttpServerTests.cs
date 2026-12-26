using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Harness;

[Collection(ProcessConsole.Name)]
[Trait("Category", "Integration")]
public sealed class FakeHttpServerTests
{
    // Trocar o Console.Out de quem está escrevendo no log já travou a suíte inteira.
    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public void Subir_o_servidor_falso_nao_troca_o_console_do_processo()
    {
#pragma warning disable RS0030 // O Console é o que está sendo conferido; o teste só lê
        var (output, error) = (Console.Out, Console.Error);

        using var server = new FakeHttpServer();

        Console.Out.Should().BeSameAs(output);
        Console.Error.Should().BeSameAs(error);
#pragma warning restore RS0030
    }
}
