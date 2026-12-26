namespace Juker.TestKit.E2E;

/// <summary>Um arquivo que o navegador recebeu.</summary>
/// <param name="Url">O endereço dele.</param>
/// <param name="Bytes">Quanto veio pela rede, já comprimido e com os cabeçalhos: 0 se saiu do cache.</param>
public sealed record ReceivedFile(string Url, long Bytes);
