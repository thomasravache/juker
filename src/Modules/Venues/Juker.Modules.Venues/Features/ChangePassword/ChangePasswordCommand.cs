using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.ChangePassword;

/// <summary>Sorteia a senha nova da pessoa e a devolve. Só a sessão de <paramref name="KeepToken"/> continua.</summary>
/// <param name="Current">A senha atual, como foi digitada.</param>
internal sealed record ChangePasswordCommand(StaffIdentity Staff, string Current, string KeepToken) : ICommand<string>;
