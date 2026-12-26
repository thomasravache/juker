namespace Juker.Host.Testing.Live;

/// <summary>O que a página de exemplo mostra e o que o trecho dela responde. É um só para o servidor inteiro.</summary>
internal sealed class LiveSample
{
    public string Text { get; set; } = "Exemplo";

    public int Status { get; set; } = StatusCodes.Status200OK;
}
