using Juker.Infrastructure;
using Juker.Modules.Playback.Contracts;

namespace Juker.Modules.Playback.Features.FindTv;

/// <summary>De que bar é a TV deste código; nulo se ele não vale.</summary>
internal sealed record FindTvQuery(string Token) : IQuery<TvIdentity?>
{
    /// <summary>Só o nome: o código da TV não pode ir para o log.</summary>
    public override string ToString() => nameof(FindTvQuery);
}
