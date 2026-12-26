using System.Security.Cryptography;
using System.Text;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.Features;

/// <summary>A página do cliente deste bar, como a TV a mostra: escrita e no QR.</summary>
/// <param name="Site">O endereço do site, com o <c>https://</c> e sem barra no fim.</param>
/// <param name="Venue">O bar.</param>
internal sealed record VenuePage(string Site, VenueInfo Venue)
{
    private const int VersionLetters = 8;

    private string Url => $"{Site}/b/{Venue.Slug}";

    /// <summary>O endereço para a pessoa digitar.</summary>
    public string Address => Url[(Url.IndexOf("://", StringComparison.Ordinal) + 3)..];

    /// <summary>O que o QR leva. O passe vem depois do <c>#</c>, que o navegador não manda ao servidor.</summary>
    public string QrText(VenuePin pin) => $"{Url}#k={pin.Pass}";

    /// <summary>Muda quando o passe troca, sem o revelar: a TV sabe que é hora de buscar o desenho novo.</summary>
    public static string QrVersion(VenuePin pin) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(pin.Pass)))[..VersionLetters];
}
