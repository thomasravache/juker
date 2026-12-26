namespace Juker.Web.UnitTests.Tv;

/// <summary>Uma chamada que a TV fez.</summary>
/// <param name="Body">O que ela contou.</param>
/// <param name="StartedAt">Quando saiu.</param>
/// <param name="EndedAt">Quando a resposta chega, ou quando a TV desiste.</param>
/// <param name="Answer">A resposta; nula é sem resposta.</param>
/// <param name="FalseWarning">O que há de falso no aviso, segundo o player; nulo se nada.</param>
internal sealed record TvCall(TvBody Body, double StartedAt, double EndedAt, TvAnswer? Answer, string? FalseWarning);
