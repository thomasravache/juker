using System.Security.Cryptography;

namespace Juker.IntegrationTests.Package;

/// <summary>O que a pessoa responde ao <c>preparar-servidor.sh</c>, na ordem em que ele pergunta. As chaves são sorteadas.</summary>
internal static class PublisherAnswers
{
    public const string Repository = "bar/juker";

    public static string Signer { get; } = $"{RandomKey()} publicar";

    public static string GitHub { get; } = $"{RandomKey()} github";

    /// <summary>As respostas certas: seguir, o repositório, a chave de quem assina e a do GitHub.</summary>
    public static string All { get; } = With(Signer, GitHub);

    public static string With(string signer, string gitHub, string repository = Repository) => $"PREPARAR\n{repository}\n{signer}\n{gitHub}\n";

    /// <summary>Uma chave pública ed25519 bem escrita, de que ninguém tem a outra metade.</summary>
    public static string RandomKey() =>
        $"ssh-ed25519 {Convert.ToBase64String([0, 0, 0, 11, .. "ssh-ed25519"u8, 0, 0, 0, 32, .. RandomNumberGenerator.GetBytes(32)])}";
}
