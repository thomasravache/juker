using System.Globalization;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Venues.Domain;

/// <summary>
/// O que cada opção de <c>venue</c> e <c>staff</c> aceita (SPEC-0011, seção 6). Recebe o texto como foi digitado; a recusa
/// traz o texto do erro daquela opção.
/// </summary>
public static class OptionLimits
{
    /// <summary>O tamanho máximo de um usuário; o do slug é o mesmo.</summary>
    public const int MaxUserNameLength = 40;

    private static readonly TimeOnly Noon = new(12, 0);

    // Tudo certo: trocando nela só o valor digitado, a conferência dos ajustes diz se ele vale (SPEC-0040).
    private static readonly VenueSettings Valid = new()
    {
        Name = "Bar",
        ComandaMin = 1,
        ComandaMax = 1,
        MaxPendingPerComanda = 1,
        MaxVideoMinutes = 3,
        RepeatMinutes = 0,
        VotesToRemove = 0,
        ExternalSearchesPerComanda = 0,
        Karaoke = true,
        Genres = Contracts.Genres.None,
        ExternalSongsOfAnyGenre = false,
    };

    public static Result<string> Slug(string text) => IsIdentifier(text, "-")
        ? Result<string>.Success(text)
        : Result<string>.Failure(Invalid("Slug inválido: use de 3 a 40 letras minúsculas sem acento, números ou hífen."));

    /// <summary>Nome do bar ou da pessoa, devolvido sem os espaços das pontas.</summary>
    public static Result<string> Name(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return IsValid(Valid with { Name = text })
            ? Result<string>.Success(text.Trim())
            : Result<string>.Failure(Invalid("Nome inválido: use de 2 a 60 letras."));
    }

    public static Result<ComandaRange> Comandas(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Split('-') is [var first, var last]
            && TryParseNumber(first, out var min)
            && TryParseNumber(last, out var max)
            && IsValid(Valid with { ComandaMin = min, ComandaMax = max })
            ? Result<ComandaRange>.Success(new ComandaRange(min, max))
            : Result<ComandaRange>.Failure(Invalid("Comandas inválidas: use mínimo-máximo, de 1 a 99999, como 1-300."));
    }

    public static Result<int> MaxPending(string text) =>
        Number(text, songs => Valid with { MaxPendingPerComanda = songs }, "--max-pending vai de 1 a 10.");

    public static Result<TimeSpan> MaxMinutes(string text) =>
        Minutes(text, minutes => Valid with { MaxVideoMinutes = minutes }, "--max-minutes vai de 3 a 20.");

    public static Result<TimeSpan> RepeatMinutes(string text) =>
        Minutes(text, minutes => Valid with { RepeatMinutes = minutes }, "--repeat-minutes vai de 0 a 240.");

    public static Result<TimeOnly> NightCutoff(string text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var cutoff) && cutoff < Noon
            ? Result<TimeOnly>.Success(cutoff)
            : Result<TimeOnly>.Failure(Invalid("--night-cutoff vai de 00:00 a 11:59, como 06:00."));

    public static Result<int> ExternalSearches(string text) =>
        Number(text, searches => Valid with { ExternalSearchesPerComanda = searches }, "--external-searches vai de 0 a 50.");

    public static Result<int> VotesToRemove(string text) =>
        Number(text, votes => Valid with { VotesToRemove = votes }, "--votes-to-remove vai de 0 a 50.");

    public static Result<bool> Karaoke(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.ToLowerInvariant() switch
        {
            "sim" => Result<bool>.Success(true),
            "nao" or "não" => Result<bool>.Success(false),
            _ => Result<bool>.Failure(Invalid("--karaoke aceita sim ou nao.")),
        };
    }

#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0057): lança NotImplementedException até a implementação
    /// <summary>Os gêneros separados por vírgula, ou <c>todos</c> para o bar tocar de tudo.</summary>
    public static Result<Genres> Genres(string text) => throw new NotImplementedException();

    public static Result<bool> ExternalAnyGenre(string text) => throw new NotImplementedException();
#pragma warning restore MA0025

    public static Result<string> UserName(string text) => IsIdentifier(text, ".-")
        ? Result<string>.Success(text)
        : Result<string>.Failure(Invalid("Usuário inválido: use de 3 a 40 letras minúsculas sem acento, números, ponto ou hífen."));

    private static bool IsIdentifier(string text, string punctuation)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Length is >= 3 and <= MaxUserNameLength
            && text.All(symbol => char.IsAsciiLetterLower(symbol) || char.IsAsciiDigit(symbol) || punctuation.Contains(symbol, StringComparison.Ordinal));
    }

    private static Result<int> Number(string text, Func<int, VenueSettings> change, string error) =>
        TryParseNumber(text, out var number) && IsValid(change(number))
            ? Result<int>.Success(number)
            : Result<int>.Failure(Invalid(error));

    private static Result<TimeSpan> Minutes(string text, Func<int, VenueSettings> change, string error)
    {
        var minutes = Number(text, change, error);
        return minutes.IsSuccess
            ? Result<TimeSpan>.Success(TimeSpan.FromMinutes(minutes.Value))
            : Result<TimeSpan>.Failure(minutes.Error!);
    }

    private static bool IsValid(VenueSettings settings) => settings.FindErrors().Count == 0;

    // Sem sinal, espaço nem separador: só os algarismos.
    private static bool TryParseNumber(string text, out int number) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);

    private static Error Invalid(string message) => new("OPTION_INVALID", message, ErrorType.Validation);
}
