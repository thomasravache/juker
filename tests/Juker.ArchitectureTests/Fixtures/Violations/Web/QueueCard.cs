using Juker.Modules.Queue.Contracts;
using Microsoft.AspNetCore.Components;

namespace Juker.Web.Components;

/// <summary>Controle negativo do ARQ-09: o componente recebe só um tipo de dado do .Contracts.</summary>
public sealed class QueueCard : ComponentBase
{
    [Parameter]
    public QueueSnapshot? Snapshot { get; set; }
}
