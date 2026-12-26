namespace Juker.Modules.Catalog.Domain;

/// <summary>O que a regra da cota responde a uma busca que precisa sair do servidor (SPEC-0014, seção 6).</summary>
public enum SearchVerdict
{
    Allowed,

    /// <summary>A comanda já usou as buscas da noite.</summary>
    ComandaLimitReached,

    /// <summary>O servidor já enviou o que podia na hora ou no dia, ou o fornecedor avisou que a cota acabou.</summary>
    QuotaEnded,
}
