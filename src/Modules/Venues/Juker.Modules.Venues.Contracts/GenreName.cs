namespace Juker.Modules.Venues.Contracts;

/// <summary>Um gênero e os dois textos dele (SPEC-0056, seção 6).</summary>
/// <param name="Genre">Um gênero só.</param>
/// <param name="Slug">O texto da planilha e das opções de comando, sem acento nem maiúscula.</param>
/// <param name="Name">O nome que a tela mostra.</param>
public sealed record GenreName(Genres Genre, string Slug, string Name);
