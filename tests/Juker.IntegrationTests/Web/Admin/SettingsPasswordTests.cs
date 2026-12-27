using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>
/// "Gerar senha nova" na página Ajustes (SPEC-0040, seção 6). Nenhuma mensagem de falha daqui mostra uma senha: as
/// comparações são por verdadeiro ou falso.
/// </summary>
[Trait("Category", "Integration")]
public sealed class SettingsPasswordTests(PostgresFixture db)
{
    private const string SignIn = "/admin/entrar";
    private const string Wrong = "A senha atual não confere.";
    private const string TooMany = "Muitas tentativas. Tente de novo em 15 minutos.";

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task Senha_nova_aparece_uma_vez_e_encerra_so_as_outras_sessoes_da_pessoa()
    {
        // Dado a Ana com duas sessões, o Beto com uma e um log que guarda tudo
        using var logs = new RecordingLoggerProvider();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.ConfigureServices(services => services.RecordEverything(logs)));
        var betoPassword = await site.Factory.CreateStaffAsync("rock", "beto", "Beto");
        using var ana = await site.EnterAsync();
        using var phone = await site.EnterAsync();
        using var beto = await site.EnterAsync("beto", betoPassword);

        // Quando ela erra a senha atual, ou não a escreve, então nada muda
        (await ana.SendAsync(SettingsSteps.ChangePassword, ("atual", SettingsSteps.WrongPassword)))
            .ShouldRefusePassword(HttpStatusCode.UnprocessableEntity, Wrong);
        (await ana.SendAsync(SettingsSteps.ChangePassword)).ShouldRefusePassword(HttpStatusCode.UnprocessableEntity, Wrong);
        (await phone.OpenAsync()).ShouldBeOk();

        // Quando acerta, então a página mostra a nova, e o navegador não a guarda
        using var response = await ana.PostAsync(SettingsSteps.ChangePassword, ("atual", site.Password));
        var password = (await PanelPage.ReadAsync(response)).ShouldShowNewPassword();
        (response.Headers.CacheControl?.NoStore).Should().BeTrue("o navegador não pode guardar a resposta");
        string.Equals(password, site.Password, StringComparison.Ordinal).Should().BeFalse("a senha é outra");

        // E só o outro aparelho dela sai
        (await phone.OpenAsync()).ShouldGoTo(SignIn);
        (await phone.GetAsync(SettingsSteps.Address)).ShouldGoTo(SignIn);
        (await ana.OpenAsync()).ShouldBeOk();
        (await beto.OpenAsync()).ShouldBeOk();

        // Recarregar manda a senha antiga de novo, e abrir a página não mostra a nova
        (await ana.SendAsync(SettingsSteps.ChangePassword, ("atual", site.Password)))
            .ShouldRefusePassword(HttpStatusCode.UnprocessableEntity, Wrong);
        (await ana.OpenSettingsAsync()).Html.Contains(password, StringComparison.OrdinalIgnoreCase).Should().BeFalse("a senha aparece uma vez só");

        // E só a nova abre o painel, mesmo com maiúsculas e sem hífen
        using var visitor = site.Browser();
        (await visitor.SendAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", site.Password)))
            .Status.Should().Be(HttpStatusCode.UnprocessableEntity, "a senha antiga não vale mais");
        var typed = password.ToUpperInvariant().Replace("-", "", StringComparison.Ordinal);
        (await visitor.SendAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", typed))).ShouldGoTo("/admin");

        // E o log não tem nenhuma das senhas
        ShouldNotLog(logs, site.Password, password, betoPassword);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public async Task Quem_adivinha_no_painel_aberto_do_Beto_para_na_quinta_errada()
    {
        // Dado o painel do Beto aberto no balcão
        await using var site = await AdminSite.OpenAsync(db);
        var betoPassword = await site.Factory.CreateStaffAsync("rock", "beto", "Beto");
        using var ana = await site.EnterAsync();
        using var beto = await site.EnterAsync("beto", betoPassword);

        // Quando alguém erra a senha atual cinco vezes
        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await beto.SendAsync(SettingsSteps.ChangePassword, ("atual", SettingsSteps.WrongPassword)))
                .ShouldRefusePassword(HttpStatusCode.UnprocessableEntity, Wrong);
        }

        // Então a sexta é recusada mesmo certa, e a senha dele continua a mesma
        (await beto.SendAsync(SettingsSteps.ChangePassword, ("atual", betoPassword))).ShouldRefusePassword(HttpStatusCode.TooManyRequests, TooMany);
        await site.Factory.OpenSessionAsync("beto", betoPassword);

        // A Ana troca a dela normalmente
        (await ana.SendAsync(SettingsSteps.ChangePassword, ("atual", site.Password))).ShouldShowNewPassword();

        // E 15 minutos depois, não antes, o Beto consegue
        site.Factory.Time.Advance(TimeSpan.FromMinutes(14));
        (await beto.SendAsync(SettingsSteps.ChangePassword, ("atual", betoPassword))).ShouldRefusePassword(HttpStatusCode.TooManyRequests, TooMany);
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
        (await beto.SendAsync(SettingsSteps.ChangePassword, ("atual", betoPassword))).ShouldShowNewPassword();
    }

    // Nem com hífen nem sem, em nenhum nível. A mensagem diz só a categoria do registro que vazou.
    private static void ShouldNotLog(RecordingLoggerProvider logs, params string[] passwords)
    {
        logs.Records.Should().Contain(record => record.Level == LogLevel.Debug, "o log guarda todos os níveis");
        string[] secrets = [.. passwords, .. passwords.Select(password => password.Replace("-", "", StringComparison.Ordinal))];
        logs.Records.Where(record => secrets.Any(secret => record.FullText.Contains(secret, StringComparison.OrdinalIgnoreCase)))
            .Select(record => $"{record.Category} ({record.Level})").Should().BeEmpty();
    }
}
