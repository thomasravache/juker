#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0056): lança NotImplementedException até a implementação

namespace Juker.Modules.Venues.Contracts;

/// <summary>A lista dos gêneros e a leitura do texto deles, a mesma na planilha e nos comandos (SPEC-0056, seção 6).</summary>
public static class GenreList
{
    /// <summary>Os 14 gêneros, na ordem da tabela da SPEC-0056.</summary>
    public static IReadOnlyList<GenreName> All => throw new NotImplementedException();

    /// <summary>
    /// Os gêneros de um texto separado por vírgula, sem ligar para acento, maiúscula, repetição e espaço nas pontas. Vazio:
    /// <see cref="Genres.None"/>. Nulo se algum deles não está na lista.
    /// </summary>
    public static Genres? Read(string text) => throw new NotImplementedException();

    /// <summary>O texto que <see cref="Read"/> lê de volta, na ordem da tabela: <c>rock,pop</c>.</summary>
    public static string Write(Genres genres) => throw new NotImplementedException();
}
