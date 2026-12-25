namespace Juker.Modules.Sessions.Domain;

/// <summary>Uma comanda por aparelho por noite, com uma correção de número (SPEC-0013, passo 6 da entrada).</summary>
public static class ComandaSwitch
{
    private const int MaxNumbers = 2;

    /// <summary>Se o aparelho pode entrar com esta comanda.</summary>
    /// <param name="accepted">As comandas com que ele já entrou neste bar nesta noite, da primeira à última.</param>
    /// <param name="comanda">A comanda pedida agora.</param>
    public static bool Allows(IReadOnlyList<int> accepted, int comanda)
    {
        ArgumentNullException.ThrowIfNull(accepted);

        return accepted.Distinct().Count() < MaxNumbers || accepted[^1] == comanda;
    }
}
