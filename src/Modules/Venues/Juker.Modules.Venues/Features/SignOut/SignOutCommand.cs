using Juker.Infrastructure;

namespace Juker.Modules.Venues.Features.SignOut;

/// <summary>Encerra só a sessão deste código. Devolve se ela existia.</summary>
internal sealed record SignOutCommand(string Token) : ICommand<bool>;
