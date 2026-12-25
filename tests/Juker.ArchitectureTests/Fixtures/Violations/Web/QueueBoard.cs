using Juker.Modules.Queue.Contracts;
using Microsoft.AspNetCore.Components;

namespace Juker.Web.Components;

/// <summary>ARQ-09: o componente recebe a interface de um .Contracts.</summary>
public sealed class QueueBoard : ComponentBase
{
    [Inject]
    public IQueueReader Queue { get; set; } = null!;
}
