using System.Runtime.Versioning;
using AwesomeAssertions;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// A cópia das 04:30 no servidor que publica (<see cref="SharedPublishServer"/>): o <c>copia-diaria.sh</c> com o Postgres, o Docker e o
/// <c>age</c> de verdade, e um banco com as migrations do Juker, 2 bares e 3 pessoas na equipe. O script roda como o systemd o roda.
/// O que ele faz no servidor está em <c>PublishServer/madrugada</c>.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class NightlyBackup
{
    /// <summary>Textos que só existem no banco: nenhum pode sair do servidor.</summary>
    public static readonly string[] FromTheBar = ["Bar da Marisa Inventada", "marisa-inventada", "Gilberto Inventado", "hash-inventado"];

    private const string Tools = "source /teste/madrugada\n";

    private const string Data = """
        insert into venues.venues (id, slug, name, rules_comanda_min, rules_comanda_max, rules_max_pending_per_comanda, rules_max_video_duration,
          rules_repeat_window, rules_night_cutoff, rules_time_zone_id)
        select ('00000000-0000-0000-0000-00000000000' || n)::uuid, slug, name, 1, 300, 3, '8 min', '1 hour', '06:00', 'America/Sao_Paulo'
        from (values (1, 'marisa-inventada', 'Bar da Marisa Inventada'), (2, 'vazio', 'Bar sem equipe')) as bares (n, slug, name);
        insert into venues.staff (id, venue_id, user_name, name, password_hash, password_id)
        select gen_random_uuid(), '00000000-0000-0000-0000-000000000001', 'gil' || n, 'Gilberto Inventado ' || n, 'hash-inventado', gen_random_uuid()
        from generate_series(1, 3) as n;
        """;

    private readonly SharedPublishServer _shared;

    private NightlyBackup(SharedPublishServer shared)
    {
        _shared = shared;
    }

    public PublishServer Server => _shared.Server;

    /// <summary>A <c>v1.0.0</c> no ar, com o banco refeito e nenhuma cópia. O <c>.env</c> é o do <c>preparar.sh</c>, sem avisos.</summary>
    public static async Task<NightlyBackup> ReadyAsync(SharedPublishServer shared, CancellationToken cancellationToken)
    {
        await shared.OnAirAsync(cancellationToken);
        var backup = new NightlyBackup(shared);
        var load = await shared.Server.RunAsync(
            $"set -euo pipefail; source /teste/publicacao true; {Tools} docker rm -fv juker-prova > /dev/null 2>&1 || true; refazer_banco",
            cancellationToken,
            $"{JukerSchema.Script}\n{Data}");
        load.ExitCode.Should().Be(0, "as migrations precisam entrar no banco. Tela:\n{0}", load.Screen);
        (await backup.ShellAsync("banco juker -c 'select (select count(*) from venues.venues), (select count(*) from venues.staff)' < /dev/null", cancellationToken))
            .Should().Be("2|3");
        await backup.ShellAsync("rm -rf \"$pasta/copias\" && mkdir -m 700 \"$pasta/copias\"", cancellationToken);
        await backup.SetAsync(cancellationToken, ("JUKER_ALERTS_URL", ""));
        return backup;
    }

    /// <summary>Um comando com as funções dos testes à mão. Se ele falhar, o teste não tem como continuar.</summary>
    public Task<string> ShellAsync(string command, CancellationToken cancellationToken) => Server.ShellAsync(Tools + command, cancellationToken);

    public Task<string[]> LinesAsync(string command, CancellationToken cancellationToken) => Server.LinesAsync(Tools + command, cancellationToken);

    /// <summary>
    /// Escreve no fim do <c>.env</c>, como quem cola as linhas do <c>buscar-copias.sh</c>: as de cima, vazias, continuam lá.
    /// </summary>
    public async Task SetAsync(CancellationToken cancellationToken, params (string Name, string Value)[] variables)
    {
        var lines = string.Concat(variables.Select(variable => $"{variable.Name}={variable.Value}\n"));
        var write = await Server.RunAsync("cat >> /srv/apps/juker/.env", cancellationToken, lines);
        write.ExitCode.Should().Be(0, "o .env precisa mudar. Tela:\n{0}", write.Screen);
    }

    /// <summary>A cópia, do começo ao fim, como o systemd a roda.</summary>
    /// <param name="through">O que fica na frente do programa, como o <c>strace</c>.</param>
    public Task<ScriptResult> RunAsync(CancellationToken cancellationToken, string through = "") => Server.RunAsync(
        "cd / && exec env -i PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin LANG=C.UTF-8 "
        + $"{through} /srv/apps/juker/servidor/copia-diaria.sh < /dev/null",
        cancellationToken);

    /// <summary>A cópia ao lado do teste, parada no banco descartável assim que ele nasce.</summary>
    public async Task StartAndStopAtProofAsync(CancellationToken cancellationToken) =>
        await ShellAsync("congelar_a_prova; copiar_ao_lado; esperar_a_prova", cancellationToken);

    /// <summary>A tela da cópia que corria ao lado, que termina com <c>saiu com N</c>.</summary>
    public Task<string> FinishAsync(CancellationToken cancellationToken) => ShellAsync("esperar_copia", cancellationToken);

    public Task<string[]> WhatIsThereAsync(CancellationToken cancellationToken) => LinesAsync("o_que_ha", cancellationToken);

    /// <summary>As cópias prontas, da mais velha para a mais nova.</summary>
    public Task<string[]> CopiesAsync(CancellationToken cancellationToken) =>
        LinesAsync("find \"$pasta/copias\" -type f -name 'juker-*.dump' -printf '%T@ %f\\n' 2> /dev/null | sort -n | cut -d ' ' -f 2", cancellationToken);
}
