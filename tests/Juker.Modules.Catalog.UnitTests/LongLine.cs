namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Uma linha que não acaba: conta quantos caracteres foram lidos dela.</summary>
/// <remarks>Tem fim em 20 milhões, para quem a lê inteira reprovar no teste em vez de acabar com a memória da máquina.</remarks>
internal sealed class LongLine : TextReader
{
    private const int Length = 20_000_000;

    public int CharactersRead { get; private set; }

    public override int Peek() => CharactersRead < Length ? 'a' : -1;

    public override int Read()
    {
        var next = Peek();
        CharactersRead += next < 0 ? 0 : 1;
        return next;
    }

    public override int Read(char[] buffer, int index, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        var read = Math.Min(count, Length - CharactersRead);
        Array.Fill(buffer, 'a', index, read);
        CharactersRead += read;
        return read;
    }
}
