using Juker.Modules.Queue.Contracts;
using Microsoft.AspNetCore.Components;

namespace Juker.Web.Components;

/// <summary>ARQ-09: layout também é componente, mesmo sem herdar direto de <see cref="ComponentBase"/>.</summary>
public sealed class QueueLayout : LayoutComponentBase
{
    [Inject]
    public IQueueReader Queue { get; set; } = null!;
}
