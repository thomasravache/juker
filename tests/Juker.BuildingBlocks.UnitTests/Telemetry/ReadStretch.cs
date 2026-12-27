using Juker.Infrastructure.Telemetry;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>Leituras seguidas em que o bar fica do mesmo jeito.</summary>
/// <param name="SongAge">Há quantas noites começou a música que toca, no início do trecho; nulo se nada toca.</param>
internal sealed record ReadStretch(int Count, bool Online, bool Paused, bool Accepting, VenueTrouble? Trouble, int? SongAge);
