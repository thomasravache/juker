namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>Um sinal que chegou ao serviço falso.</summary>
/// <param name="Check">De que verificação é.</param>
/// <param name="Kind">O que vem depois do código no endereço: nada no sinal bom, <c>fail</c> no de falha.</param>
/// <param name="Body">O corpo, que o serviço só guarda se for POST.</param>
/// <param name="Everything">Tudo o que o serviço fica sabendo: o endereço, os cabeçalhos e o corpo.</param>
internal sealed record SignalPing(string Check, string Kind, string Body, string Everything)
{
    public bool IsGood => Kind.Length == 0;
}
