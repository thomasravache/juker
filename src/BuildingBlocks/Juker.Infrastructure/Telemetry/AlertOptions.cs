namespace Juker.Infrastructure.Telemetry;

/// <summary>Os avisos de quem cuida do Juker (seção <c>Alerts</c>).</summary>
public sealed class AlertOptions
{
    /// <summary>O endereço que recebe os avisos. É segredo. Vazio: nenhuma mensagem sai.</summary>
    public string? WebhookUrl { get; set; }

    /// <summary>Falso desliga só o laço de 30 s.</summary>
    public bool MonitorEnabled { get; set; } = true;
}
