using AwesomeAssertions;
using Jint;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>A leitura do passe do QR Code, no módulo que o celular usa, importado pelo Jint (SPEC-0024, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class PassTests
{
    [Theory]
    [InlineData("#k=AbCdEfGhIjKlMnOpQr_-09", "AbCdEfGhIjKlMnOpQr_-09")]
    [InlineData("#k=AbCdEfGhIjKlMnOpQr_-0", null)]
    [InlineData("#k=AbCdEfGhIjKlMnOpQr_-091", null)]
    [InlineData("#k=AbCdEfGhIjK!MnOpQr_-09", null)]
    [InlineData("#k=AbCdEfGhIjKlMnOpQr_-09\n", null)]
    [InlineData("#x=AbCdEfGhIjKlMnOpQr_-09", null)]
    [InlineData("#xk=AbCdEfGhIjKlMnOpQr_-09", null)]
    [InlineData("#", null)]
    [InlineData("", null)]
    [Trait("Spec", "SPEC-0024:UT-06")]
    public void So_um_passe_inteiro_e_lido(string hash, string? expected)
    {
        using var engine = new Engine(options => options.EnableModules(GuestScripts.Folder));
        var readPass = engine.Modules.Import("./pass.js").Get("readPass");

        var read = engine.Invoke(readPass, hash);

        (read.IsNull() ? null : read.AsString()).Should().Be(expected);
    }
}
