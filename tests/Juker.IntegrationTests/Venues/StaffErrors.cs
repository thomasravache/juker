using Juker.SharedKernel;

namespace Juker.IntegrationTests.Venues;

/// <summary>As duas recusas da entrada da equipe (SPEC-0011, seção 6).</summary>
internal static class StaffErrors
{
    public static readonly Error InvalidCredentials =
        new("INVALID_CREDENTIALS", "Usuário ou senha inválidos.", ErrorType.Unauthorized);

    public static readonly Error TooManyAttempts =
        new("TOO_MANY_ATTEMPTS", "Muitas tentativas. Tente em 15 minutos ou use os dados móveis.", ErrorType.TooManyRequests);
}
