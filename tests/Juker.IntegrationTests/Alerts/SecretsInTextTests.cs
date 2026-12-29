using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.Host;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary>O texto de um tipo pode ir parar num log: o endereço dos avisos não aparece nele, e continua na propriedade (SPEC-0052).</summary>
[Trait("Category", "Integration")]
public sealed class SecretsInTextTests
{
    [Fact]
    [Trait("Spec", "SPEC-0052:IT-03")]
    public void O_endereco_dos_avisos_so_mostra_o_nome_do_tipo()
    {
        // Um endereço inventado, que não recebe aviso de ninguém.
        var webhook = new Uri("https://avisos.exemplo/jabuticaba");

        // O tipo é interno do host: só dá para criá-lo pelo nome.
        var type = typeof(ModuleCatalog).Assembly.GetType("Juker.Host.Alerts.AlertAddress", throwOnError: true)!;
        var address = Activator.CreateInstance(type, webhook, null, false)!;

        using var both = new AssertionScope();
        address.ToString().Should().Be("AlertAddress", "o endereço não aparece no texto do tipo");
        type.GetProperty("Value")!.GetValue(address).Should().Be(webhook);
    }
}
