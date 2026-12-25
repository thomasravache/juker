namespace Juker.SharedKernel;

/// <summary>As três políticas de acesso (ADR-0022). Cada uma tem o esquema de autenticação de mesmo nome.</summary>
public static class AccessPolicies
{
    /// <summary>Cliente que entrou com a comanda.</summary>
    public const string Guest = "Guest";

    /// <summary>Equipe do bar, no painel.</summary>
    public const string Staff = "Staff";

    /// <summary>TV conectada.</summary>
    public const string Tv = "Tv";
}
