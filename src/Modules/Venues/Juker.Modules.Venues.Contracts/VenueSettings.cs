using System.Globalization;

namespace Juker.Modules.Venues.Contracts;

/// <summary>
/// O que a equipe muda em Ajustes. Os limites ficam só aqui: valem para a página, para o módulo e para o comando <c>venue</c>.
/// </summary>
public sealed record VenueSettings
{
    public required string Name { get; init; }

    public required int ComandaMin { get; init; }

    public required int ComandaMax { get; init; }

    public required int MaxPendingPerComanda { get; init; }

    public required int MaxVideoMinutes { get; init; }

    public required int RepeatMinutes { get; init; }

    public required int VotesToRemove { get; init; }

    public required int ExternalSearchesPerComanda { get; init; }

    /// <summary>Se o bar tem karaokê.</summary>
    public required bool Karaoke { get; init; }

    /// <summary>Os gêneros que o cliente pode pedir. Sem nenhum, o bar toca de tudo.</summary>
    public required Genres Genres { get; init; }

    /// <summary>Se o bar aceita também as músicas de fora, que não têm gênero. Só importa com algum gênero escolhido.</summary>
    public required bool ExternalSongsOfAnyGenre { get; init; }

    /// <summary>
    /// Nome da propriedade → texto do erro (a faixa de comandas usa a chave <see cref="ComandaMin"/>). Vazio: tudo vale.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (Name.Trim().Length is < 2 or > 60)
        {
            errors[nameof(Name)] = ["Escreva o nome do bar, de 2 a 60 letras."];
        }

        if (ComandaMin < 1 || ComandaMax > 99_999 || ComandaMin > ComandaMax)
        {
            errors[nameof(ComandaMin)] = ["Use números de 1 a 99.999, o menor primeiro."];
        }

        Check(nameof(MaxPendingPerComanda), MaxPendingPerComanda, 1, 10);
        Check(nameof(MaxVideoMinutes), MaxVideoMinutes, 3, 20);
        Check(nameof(RepeatMinutes), RepeatMinutes, 0, 240);
        Check(nameof(VotesToRemove), VotesToRemove, 0, 50);
        Check(nameof(ExternalSearchesPerComanda), ExternalSearchesPerComanda, 0, 50);
        return errors;

        void Check(string field, int number, int min, int max)
        {
            if (number < min || number > max)
            {
                errors[field] = [string.Create(CultureInfo.InvariantCulture, $"Use um número de {min} a {max}.")];
            }
        }
    }
}
