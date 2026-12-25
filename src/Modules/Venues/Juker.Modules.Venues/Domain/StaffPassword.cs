#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0011): lança NotImplementedException até a implementação
namespace Juker.Modules.Venues.Domain;

/// <summary>A senha da equipe: sorteada pelo Juker, lida num papel e digitada no celular.</summary>
public static class StaffPassword
{
    /// <summary>Uma senha nova, em quatro grupos de 4 símbolos separados por hífen.</summary>
    public static string Generate() => throw new NotImplementedException();

    /// <summary>O formato em que a senha é guardada (em hash) e comparada, venha ela escrita como vier.</summary>
    public static string Normalize(string typed) => throw new NotImplementedException();
}
