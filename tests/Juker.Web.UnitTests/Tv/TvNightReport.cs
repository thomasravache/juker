namespace Juker.Web.UnitTests.Tv;

/// <summary>Como foi uma noite gerada.</summary>
/// <param name="Name">Qual noite, para a mensagem da falha.</param>
/// <param name="LongestStill">O maior tempo sem a posição andar nem outra música carregar, em segundos.</param>
/// <param name="StillAt">Quando ele aconteceu.</param>
/// <param name="Stage">O palco no fim da noite.</param>
internal sealed record TvNightReport(string Name, double LongestStill, double StillAt, TvStage Stage);
