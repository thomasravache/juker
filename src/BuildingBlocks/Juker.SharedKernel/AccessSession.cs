using System.Security.Claims;

namespace Juker.SharedKernel;

/// <summary>O código de sessão dentro do <see cref="ClaimsPrincipal"/>, para entrar e para sair.</summary>
public static class AccessSession
{
    private const string TokenClaim = "juker:session";

    /// <summary>O que passar ao <c>SignInAsync</c> para gravar este código no cookie.</summary>
    public static ClaimsPrincipal FromToken(string token)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);

        // Com o tipo de autenticação preenchido, o ASP.NET considera que a pessoa entrou.
        return new ClaimsPrincipal(new ClaimsIdentity([new Claim(TokenClaim, token)], authenticationType: "Juker"));
    }

    /// <summary>O código da sessão, ou nulo para quem não entrou.</summary>
    public static string? TokenOf(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return principal.FindFirst(TokenClaim)?.Value;
    }
}
