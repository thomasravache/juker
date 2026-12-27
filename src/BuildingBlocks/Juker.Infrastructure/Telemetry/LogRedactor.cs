#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0008): lança NotImplementedException até a implementação
namespace Juker.Infrastructure.Telemetry;

/// <summary>Troca por <see cref="Hidden"/> o que é segredo ou endereço de rede (SPEC-0008).</summary>
public sealed class LogRedactor
{
    public const string Hidden = "[oculto]";

    /// <param name="secrets">Os segredos da configuração. Os de menos de 12 letras não contam.</param>
    public LogRedactor(IEnumerable<string> secrets) => ArgumentNullException.ThrowIfNull(secrets);

    /// <summary>A mesma linha, com os mesmos campos na mesma ordem, sem os segredos.</summary>
    public LogLine Redact(LogLine line) => throw new NotImplementedException();
}
