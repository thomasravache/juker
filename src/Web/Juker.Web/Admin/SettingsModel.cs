using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Web.Admin;

/// <summary>Tudo o que a página "Ajustes" mostra (SPEC-0040).</summary>
public sealed record SettingsModel
{
    /// <summary>O que cada campo mostra: a regra em vigor ou, depois de um erro, o que foi digitado.</summary>
    public required SettingsForm Form { get; init; }

    /// <summary>O texto do erro de cada campo, com as chaves de <see cref="VenueSettings.FindErrors"/>. Vazio: nenhum erro.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; init; } = new Dictionary<string, string[]>(StringComparer.Ordinal);

    /// <summary>Se nada foi salvo porque as regras mudaram depois que a página foi aberta (SPEC-0050).</summary>
    public bool ChangedMeanwhile { get; init; }

    /// <summary>
    /// Os gêneros em vigor: são eles que decidem os avisos do catálogo. Depois de um erro, os que a pessoa marcou continuam em
    /// <see cref="Form"/> (SPEC-0057).
    /// </summary>
    public Genres Genres { get; init; }

    /// <summary>Quantas músicas do catálogo tocam neste bar, por gênero (SPEC-0057).</summary>
    public GenreCounts Counts { get; init; } = new(GenreList.All.ToDictionary(genre => genre.Genre, _ => 0), WithoutGenre: 0);

    /// <summary>As músicas vetadas, na ordem da tela.</summary>
    public required IReadOnlyList<MediaItem> Banned { get; init; }

    public required bool TvConnected { get; init; }

    /// <summary>O <c>feito</c> do endereço, como chegou. Valor desconhecido não mostra nada.</summary>
    public string? Done { get; init; }

    /// <summary>Por que a senha não foi trocada, ou nulo.</summary>
    public string? PasswordError { get; init; }

    /// <summary>A senha que acabou de ser sorteada, ou nulo.</summary>
    public string? NewPassword { get; init; }

    /// <summary>Só o nome: a senha nova não pode ir para o log.</summary>
    public override string ToString() => nameof(SettingsModel);
}
