namespace Juker.IntegrationTests.Venues;

/// <summary>Uma linha do banco escrita como texto, com todas as colunas.</summary>
internal sealed record DatabaseRow(string Table, string Text)
{
    public bool Mentions(string text) => Text.Contains(text, StringComparison.OrdinalIgnoreCase);
}
