using AwesomeAssertions;
using Juker.Modules.Playback.Infrastructure;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

[Trait("Category", "Unit")]
public sealed class ProgramVersionTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("juker-versao-");

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-07")]
    public void Pastas_iguais_tem_a_mesma_versao_de_16_letras()
    {
        // Dado os mesmos arquivos em duas pastas, gravados em outra ordem e com outra data
        var one = Folder(("Juker.Host.dll", "host"), ("Juker.Web.dll", "web"), ("Juker.Host.staticwebassets.endpoints.json", "{}"));
        var other = Folder(("Juker.Host.staticwebassets.endpoints.json", "{}"), ("Juker.Web.dll", "web"), ("Juker.Host.dll", "host"));
        File.SetLastWriteTimeUtc(Path.Combine(other, "Juker.Host.dll"), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        // Quando a versão é calculada, então é a mesma, com 16 letras
        var version = ProgramVersion.Of(one);
        version.Should().MatchRegex("^[0-9a-f]{16}$");
        ProgramVersion.Of(other).Should().Be(version);
        ProgramVersion.Of(one).Should().Be(version);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-07")]
    public void Um_byte_um_nome_ou_um_arquivo_a_mais_dao_outra_versao()
    {
        var version = ProgramVersion.Of(Folder(("Juker.Host.dll", "host"), ("Juker.Web.dll", "web")));

        string[] changed =
        [
            ProgramVersion.Of(Folder(("Juker.Host.dll", "hosT"), ("Juker.Web.dll", "web"))),
            ProgramVersion.Of(Folder(("Juker.Host.dll", "host"), ("Juker.Web.dll", "weB"))),
            ProgramVersion.Of(Folder(("Juker.Host.dll", "host"), ("Juker.Webs.dll", "web"))),
            ProgramVersion.Of(Folder(("Juker.Host.dll", "web"), ("Juker.Web.dll", "host"))),
            ProgramVersion.Of(Folder(("Juker.Host.dll", "host"), ("Juker.Web.dll", "web"), ("Juker.Zz.json", ""))),
            ProgramVersion.Of(Folder(("Juker.Host.dll", "host"))),
        ];

        changed.Should().OnlyHaveUniqueItems().And.NotContain(version);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-07")]
    public void Arquivo_que_nao_e_do_Juker_nao_conta()
    {
        var version = ProgramVersion.Of(Folder(("Juker.Host.dll", "host")));

        ProgramVersion.Of(Folder(("Juker.Host.dll", "host"), ("Npgsql.dll", "um"), ("appsettings.json", "{}"))).Should().Be(version);
        ProgramVersion.Of(Folder(("Juker.Host.dll", "host"), ("Npgsql.dll", "dois"), ("MeuJuker.dll", "x"))).Should().Be(version);
    }

    public void Dispose() => _root.Delete(recursive: true);

    private string Folder(params (string Name, string Content)[] files)
    {
        var folder = _root.CreateSubdirectory(Guid.NewGuid().ToString("N")).FullName;
        foreach (var (name, content) in files)
        {
            File.WriteAllText(Path.Combine(folder, name), content);
        }

        return folder;
    }
}
