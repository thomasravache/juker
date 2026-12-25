using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Venues;

[Trait("Category", "Integration")]
public sealed class StaffSessionTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0011:IT-11")]
    public async Task Sair_encerra_so_aquela_sessao_e_a_outra_vale_por_trinta_dias()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado Ana no tablet e no celular, desde 12:00 de 1º de janeiro
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var tablet = await factory.OpenSessionAsync("ana", password);
        var phone = await factory.OpenSessionAsync("ana", password);
        phone.Token.Should().NotBe(tablet.Token);
        (await factory.FindSessionAsync(tablet.Token)).Should().Be(tablet.Staff);

        // Quando ela sai do tablet, e um código inventado também "sai"
        await factory.SignOutAsync(tablet.Token);
        await factory.SignOutAsync("codigo-inventado");

        // Então só a do tablet acabou
        (await factory.FindSessionAsync(tablet.Token)).Should().BeNull();
        (await factory.FindSessionAsync("codigo-inventado")).Should().BeNull();
        (await factory.FindSessionAsync(phone.Token)).Should().Be(phone.Staff);

        // E a do celular vale até o último minuto, e não mais no instante do vencimento
        factory.Time.SetUtcNow(new DateTimeOffset(2030, 1, 31, 11, 59, 0, TimeSpan.Zero));
        (await factory.FindSessionAsync(phone.Token)).Should().Be(phone.Staff);
        factory.Time.SetUtcNow(new DateTimeOffset(2030, 1, 31, 12, 0, 0, TimeSpan.Zero));
        (await factory.FindSessionAsync(phone.Token)).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-12")]
    public async Task Limpeza_diaria_apaga_so_a_sessao_vencida()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado uma sessão de 1º de janeiro e outra do dia 20, as duas no banco
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var password = await factory.CreateStaffAsync("rock", "ana", "Ana");
        var expired = await factory.OpenSessionAsync("ana", password);
        factory.Time.SetUtcNow(new DateTimeOffset(2030, 1, 20, 12, 0, 0, TimeSpan.Zero));
        var current = await factory.OpenSessionAsync("ana", password);
        var before = await DatabaseRows.ReadAsync(factory);
        var table = before.Should().ContainSingle(row => row.Mentions(DatabaseRows.HashText(expired.Token))).Subject.Table;
        before.Where(row => string.Equals(row.Table, table, StringComparison.Ordinal)).Should().HaveCount(2);

        // Quando a limpeza roda duas vezes em 5 de fevereiro
        factory.Time.SetUtcNow(new DateTimeOffset(2030, 2, 5, 12, 0, 0, TimeSpan.Zero));
        await factory.RunDailyJobsAsync();
        await factory.RunDailyJobsAsync();

        // Então a tabela de sessões tem só a segunda, que continua valendo
        var after = await DatabaseRows.ReadAsync(factory);
        after.Should().ContainSingle(row => string.Equals(row.Table, table, StringComparison.Ordinal))
            .Which.Mentions(DatabaseRows.HashText(current.Token)).Should().BeTrue();
        (await factory.FindSessionAsync(current.Token)).Should().Be(current.Staff);
    }
}
