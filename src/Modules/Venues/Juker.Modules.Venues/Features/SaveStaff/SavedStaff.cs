using Juker.Modules.Venues.Features.ListStaff;

namespace Juker.Modules.Venues.Features.SaveStaff;

/// <summary>O que o comando fez e a senha gerada, que só aparece aqui: o banco guarda o hash.</summary>
internal sealed record SavedStaff(StaffOutcome Outcome, StaffLine Person, string Password)
{
    /// <summary>Só o nome: a senha gerada não pode ir para o log.</summary>
    public override string ToString() => nameof(SavedStaff);
}
