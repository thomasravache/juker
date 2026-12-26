namespace Juker.IntegrationTests.Web.Tv;

/// <summary>Uma chamada a <c>SignInAsync</c>: a rede de quem tentou e o código da sessão aberta, ou nulo se foi recusada.</summary>
internal sealed class SignInAttempt(string network, string? token)
{
    public string Network => network;

    public bool IsAccepted => token is not null;

    /// <summary>Método, e não propriedade: a mensagem de um teste que falha escreve as propriedades.</summary>
    public string ReadToken() => token ?? throw new InvalidOperationException("A tentativa foi recusada: não há sessão.");
}
