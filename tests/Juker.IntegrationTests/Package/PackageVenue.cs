#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0036): lança NotImplementedException até a implementação

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Um bar criado dentro do pacote, pelo comando dele, para um teste do ensaio (SPEC-0036): comandas 1–300, uma pessoa na equipe e
/// nenhuma playlist da casa.
/// </summary>
internal sealed class PackageVenue
{
    private PackageVenue(string slug, string userName, string password)
    {
        Slug = slug;
        UserName = userName;
        Password = password;
    }

    public string Slug { get; }

    public string UserName { get; }

    /// <summary>A senha que o comando mostrou.</summary>
    public string Password { get; }

    /// <summary>
    /// Cria o bar, com slug e usuário sorteados, e importa 4 músicas do artista "Ensaio Geral", entre elas "Evidências". São as mesmas
    /// 4, com os mesmos códigos de vídeo, em todos os bares do pacote: o catálogo é um só, e a busca não pode trazer duas iguais.
    /// </summary>
    public static Task<PackageVenue> CreateAsync(BarPackage package, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
