namespace Juker.Modules.Venues.Contracts;

/// <summary>Os gêneros de uma música ou de um bar (SPEC-0056, seção 6). Os números não mudam: são eles que ficam no banco.</summary>
[Flags]
public enum Genres
{
    /// <summary>Sem gênero.</summary>
    None = 0,

    Rock = 1,
    Pop = 2,
    Sertanejo = 4,

    /// <summary>Samba e pagode.</summary>
    Samba = 8,

    Mpb = 16,

    /// <summary>Forró e piseiro.</summary>
    Forro = 32,

    Funk = 64,

    /// <summary>Rap e trap.</summary>
    Rap = 128,

    /// <summary>Eletrônica.</summary>
    Electronic = 256,

    Reggae = 512,
    Axe = 1024,

    /// <summary>Brega e arrocha.</summary>
    Brega = 2048,

    Gospel = 4096,
    BluesJazz = 8192,
}
