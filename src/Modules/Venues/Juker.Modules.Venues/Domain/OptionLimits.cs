#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0011): lança NotImplementedException até a implementação
using Juker.SharedKernel;

namespace Juker.Modules.Venues.Domain;

/// <summary>
/// O que cada opção de <c>venue</c> e <c>staff</c> aceita (SPEC-0011, seção 6). Recebe o texto como foi digitado; a recusa
/// traz o texto do erro daquela opção.
/// </summary>
public static class OptionLimits
{
    public static Result<string> Slug(string text) => throw new NotImplementedException();

    /// <summary>Nome do bar ou da pessoa, devolvido sem os espaços das pontas.</summary>
    public static Result<string> Name(string text) => throw new NotImplementedException();

    public static Result<ComandaRange> Comandas(string text) => throw new NotImplementedException();

    public static Result<int> MaxPending(string text) => throw new NotImplementedException();

    public static Result<TimeSpan> MaxMinutes(string text) => throw new NotImplementedException();

    public static Result<TimeSpan> RepeatMinutes(string text) => throw new NotImplementedException();

    public static Result<TimeOnly> NightCutoff(string text) => throw new NotImplementedException();

    public static Result<string> UserName(string text) => throw new NotImplementedException();
}
