using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

[Trait("Category", "Integration")]
public sealed class EntryTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0013:IT-02")]
    public async Task Espaco_nas_pontas_do_codigo_e_do_passe_e_ignorado()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        await host.OpenAsync(Guid.NewGuid(), 12, $" {pin.Code}  ");
        await host.OpenAsync(Guid.NewGuid(), 12, $"  {pin.Pass} ");
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-04")]
    public async Task Comanda_fora_da_faixa_e_recusada_sem_gastar_tentativa()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var device = Guid.NewGuid();

        // Quando o aparelho tenta 0 e 301 dez vezes cada, com o código certo e com o errado
        foreach (var comanda in new[] { 0, 301 })
        {
            foreach (var code in new[] { pin.Code, host.WrongCode })
            {
                for (var time = 1; time <= 10; time++)
                {
                    (await host.EnterAsync(device, comanda, code)).Error.Should().Be(EntryErrors.ComandaOutOfRange);
                }
            }
        }

        // Então nenhuma tentativa foi contada, e ele entra com a última comanda da faixa
        host.Limiter.LongestKey.Should().Be(0, "o limite nem é consultado");
        await host.OpenAsync(device, 300, pin.Code);

        // E a primeira da faixa também entra
        await host.OpenAsync(Guid.NewGuid(), 1, pin.Code);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-08")]
    public async Task Entrar_de_novo_encerra_so_a_sessao_anterior_do_mesmo_aparelho()
    {
        // Dado dois aparelhos na comanda 12
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var device = Guid.NewGuid();
        var first = await host.OpenAsync(device, 12, pin.Pass);
        var other = await host.OpenAsync(Guid.NewGuid(), 12, pin.Pass);
        (await host.FindAsync(first)).Should().Be(first.Guest);

        // Quando o primeiro entra outra vez
        var second = await host.OpenAsync(device, 12, pin.Pass);

        // Então a sessão antiga dele acabou, a nova vale e a do outro continua
        (await host.FindAsync(first)).Should().BeNull();
        (await host.FindAsync(second)).Should().Be(second.Guest);
        (await host.FindAsync(other)).Should().Be(other.Guest);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-13")]
    public async Task O_mesmo_aparelho_tem_uma_sessao_em_cada_bar_e_o_passe_de_um_nao_entra_no_outro()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var rock = await host.PinAsync(SessionsHost.Rock);
        var samba = await host.PinAsync(SessionsHost.Samba);
        samba.Pass.Should().NotBe(rock.Pass);
        var device = Guid.NewGuid();

        // Quando o aparelho entra com a 12 no Bar do Rock e com a 40 no Bar do Samba, então as duas sessões valem
        var inRock = await host.OpenAsync(device, 12, rock.Pass, venue: SessionsHost.Rock);
        var inSamba = await host.OpenAsync(device, 40, samba.Pass, venue: SessionsHost.Samba);
        var night = new DateOnly(2030, 1, 1);
        (await host.FindAsync(inRock)).Should().Be(new GuestIdentity(SessionsHost.Rock.Id, night, 12, device));
        (await host.FindAsync(inSamba)).Should().Be(new GuestIdentity(SessionsHost.Samba.Id, night, 40, device));

        // E o passe do Bar do Rock não entra no Bar do Samba
        (await host.EnterAsync(device, 40, rock.Pass, venue: SessionsHost.Samba)).Error.Should().Be(EntryErrors.PinInvalid);
        (await host.FindAsync(inSamba)).Should().Be(inSamba.Guest);

        // E cada bar conta os números do aparelho separado: trocar num deles não impede de trocar no outro
        await host.OpenAsync(device, 15, rock.Pass, venue: SessionsHost.Rock);
        await host.OpenAsync(device, 41, samba.Pass, venue: SessionsHost.Samba);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-13")]
    public async Task Quem_so_tem_o_codigo_de_sessao_acha_e_encerra_a_de_qualquer_bar_sem_escolher_um()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = await SessionsHost.StartAsync(db);
        var inRock = await host.OpenAsync(Guid.NewGuid(), 12, (await host.PinAsync(SessionsHost.Rock)).Pass, venue: SessionsHost.Rock);
        var inSamba = await host.OpenAsync(Guid.NewGuid(), 40, (await host.PinAsync(SessionsHost.Samba)).Pass, venue: SessionsHost.Samba);

        // Quando a mesma requisição lê a sessão de um bar e sai da de outro
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var sessions = scope.ServiceProvider.GetRequiredService<ISessionsModule>();
        (await sessions.FindSessionAsync(inRock.Token, ct)).Should().Be(inRock.Guest);
        (await sessions.FindSessionAsync(inSamba.Token, ct)).Should().Be(inSamba.Guest);
        await sessions.LeaveAsync(inSamba.Token, ct);

        // Então ela continua sem bar escolhido, e só a sessão que saiu acabou
        scope.ServiceProvider.GetRequiredService<TenantScope>().VenueId.Should().BeNull();
        (await host.FindAsync(inSamba)).Should().BeNull();
        (await host.FindAsync(inRock)).Should().Be(inRock.Guest);
    }
}
