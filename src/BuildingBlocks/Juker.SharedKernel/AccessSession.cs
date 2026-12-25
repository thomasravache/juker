using System.Security.Claims;

namespace Juker.SharedKernel;

/// <summary>O código de sessão dentro do <see cref="ClaimsPrincipal"/>, para entrar e para sair.</summary>
public static class AccessSession
{
    /// <summary>O que passar ao <c>SignInAsync</c> para gravar este código no cookie.</summary>
    public static ClaimsPrincipal FromToken(string token) => throw new NotImplementedException();

    /// <summary>O código da sessão, ou nulo para quem não entrou.</summary>
    public static string? TokenOf(ClaimsPrincipal principal) => throw new NotImplementedException();
}
