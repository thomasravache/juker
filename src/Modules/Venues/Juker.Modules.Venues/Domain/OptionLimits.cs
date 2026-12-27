using System.Globalization;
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

    private const int MaxComanda = 99_999;

    private static readonly TimeOnly Noon = new(12, 0);

    public static Result<string> Slug(string text) => IsIdentifier(text, "-")
        ? Result<string>.Success(text)
        : Result<string>.Failure(Invalid("Slug inválido: use de 3 a 40 letras minúsculas sem acento, números ou hífen."));

    /// <summary>Nome do bar ou da pessoa, devolvido sem os espaços das pontas.</summary>
    public static Result<string> Name(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var name = text.Trim();
        return name.Length is >= 2 and <= 60
            ? Result<string>.Success(name)
            : Result<string>.Failure(Invalid("Nome inválido: use de 2 a 60 letras."));
    }

    public static Result<ComandaRange> Comandas(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Split('-') is [var first, var last]
            && TryParseNumber(first, 1, MaxComanda, out var min)
            && TryParseNumber(last, min, MaxComanda, out var max)
            ? Result<ComandaRange>.Success(new ComandaRange(min, max))
            : Result<ComandaRange>.Failure(Invalid("Comandas inválidas: use mínimo-máximo, de 1 a 99999, como 1-300."));
    }

    public static Result<int> MaxPending(string text) => TryParseNumber(text, 1, 10, out var songs)
        ? Result<int>.Success(songs)
        : Result<int>.Failure(Invalid("--max-pending vai de 1 a 10."));

    public static Result<TimeSpan> MaxMinutes(string text) => TryParseNumber(text, 3, 20, out var minutes)
        ? Result<TimeSpan>.Success(TimeSpan.FromMinutes(minutes))
        : Result<TimeSpan>.Failure(Invalid("--max-minutes vai de 3 a 20."));

    public static Result<TimeSpan> RepeatMinutes(string text) => TryParseNumber(text, 0, 240, out var minutes)
        ? Result<TimeSpan>.Success(TimeSpan.FromMinutes(minutes))
        : Result<TimeSpan>.Failure(Invalid("--repeat-minutes vai de 0 a 240."));

    public static Result<TimeOnly> NightCutoff(string text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var cutoff) && cutoff < Noon
            ? Result<TimeOnly>.Success(cutoff)
            : Result<TimeOnly>.Failure(Invalid("--night-cutoff vai de 00:00 a 11:59, como 06:00."));

    public static Result<int> ExternalSearches(string text) => TryParseNumber(text, 0, 50, out var searches)
        ? Result<int>.Success(searches)
        : Result<int>.Failure(Invalid("--external-searches vai de 0 a 50."));

    public static Result<int> VotesToRemove(string text) => TryParseNumber(text, 0, 50, out var votes)
        ? Result<int>.Success(votes)
        : Result<int>.Failure(Invalid("--votes-to-remove vai de 0 a 50."));

    public static Result<string> UserName(string text) => IsIdentifier(text, ".-")
        ? Result<string>.Success(text)
        : Result<string>.Failure(Invalid("Usuário inválido: use de 3 a 40 letras minúsculas sem acento, números, ponto ou hífen."));

    private static bool IsIdentifier(string text, string punctuation)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Length is >= 3 and <= MaxUserNameLength
            && text.All(symbol => char.IsAsciiLetterLower(symbol) || char.IsAsciiDigit(symbol) || punctuation.Contains(symbol, StringComparison.Ordinal));
    }

    // Sem sinal, espaço nem separador: só os algarismos.
    private static bool TryParseNumber(string text, int min, int max, out int number) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= min && number <= max;

    private static Error Invalid(string message) => new("OPTION_INVALID", message, ErrorType.Validation);
}
