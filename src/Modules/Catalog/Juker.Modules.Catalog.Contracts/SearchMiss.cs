namespace Juker.Modules.Catalog.Contracts;

/// <summary>Um texto procurado que não achou nada, e quantas vezes foi buscado na noite.</summary>
public sealed record SearchMiss(string Text, int Times);
