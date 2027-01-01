using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Microsoft.AspNetCore.Http;

namespace Juker.Web.Admin;

/// <summary>O bar num instante: tudo o que o trecho ao vivo da tela "Agora" mostra (SPEC-0023).</summary>
public sealed record NowModel
{
    /// <summary>Quando os módulos foram lidos: os minutos de cada aviso contam até aqui.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>O fuso do bar, para a hora de cada pedido.</summary>
    public required string TimeZoneId { get; init; }

    /// <summary>O endereço do Juker sem o <c>https://</c>, de <see cref="AddressOf"/>.</summary>
    public required string Address { get; init; }

    /// <summary>Os 4 dígitos que a TV mostra. O passe do QR Code fica de fora: não é da tela.</summary>
    public required string TvCode { get; init; }

    public required PlayerStatus Player { get; init; }

    public required QueueSnapshot Queue { get; init; }

    /// <summary>Quem votou contra o que espera e contra o que saiu pelos votos.</summary>
    public IReadOnlyList<VotesAgainst> VotesAgainst { get; init; } = [];

    /// <summary>As comandas bloqueadas, em ordem crescente.</summary>
    public required IReadOnlyList<int> BlockedComandas { get; init; }

    /// <summary>Se a playlist da casa tem alguma música que toca neste bar.</summary>
    public required bool HasHousePlaylist { get; init; }

    /// <summary>
    /// Se o bar aceita músicas de fora do catálogo, ou nulo quando não há o que ligar: sem a chave ou quando as regras do bar já não
    /// deixam.
    /// </summary>
    public bool? AcceptsExternalSongs { get; init; }

    /// <summary>O <c>Juker:PublicUrl</c> sem o <c>https://</c> ou, sem a chave, o endereço da requisição.</summary>
    public static string AddressOf(string? publicUrl, HostString requested) =>
        string.IsNullOrWhiteSpace(publicUrl) ? requested.Value ?? "" : new Uri(publicUrl).Authority;

    /// <summary>Só o nome: o código da TV não pode ir para o log.</summary>
    public override string ToString() => nameof(NowModel);
}
