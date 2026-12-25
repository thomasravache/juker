using System.Security.Cryptography;
using AwesomeAssertions;
using Xunit;

namespace Juker.ArchitectureTests.WebFiles;

/// <summary>As fontes e as licenças baixadas uma vez e guardadas no repositório (SPEC-0007, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class DownloadedFilesTests
{
    [Theory]
    [InlineData("inter-5.3.2.woff2", "inter-LICENSE.txt", "7607354f1c7c3affaa83d5efbc70b35528d5f4a9d2976f5537c21a5ffc9caa90")]
    [InlineData("oswald-5.3.1.woff2", "oswald-LICENSE.txt", "bd73278ee0c50041b91b4c03d1229e35b501637f46b6409e7da2d3a758446ea5")]
    [Trait("Spec", "SPEC-0007:UT-06")]
    public void Fonte_e_a_da_versao_escolhida_e_tem_a_licenca_ao_lado(string font, string license, string sha256)
    {
        var file = Fonts(font);
        File.Exists(file).Should().BeTrue("{0} fica no repositório", file);
        Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file))).Should().Be(sha256);

        ShouldHaveText(Fonts(license));
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-06")]
    public void Licenca_do_Lucide_fica_no_repositorio() => ShouldHaveText(Fonts("lucide-LICENSE.txt"));

    private static string Fonts(string file) => RepositoryPaths.Combine("src", "Web", "Juker.Web", "wwwroot", "fonts", file);

    private static void ShouldHaveText(string file)
    {
        File.Exists(file).Should().BeTrue("{0} fica no repositório", file);
        File.ReadAllText(file).Should().NotBeNullOrWhiteSpace();
    }
}
