using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.SignIn;

/// <summary>Entrar no painel, com o usuário e a senha como foram digitados.</summary>
internal sealed record SignInCommand(string UserName, string Password, string Network) : ICommand<StaffSession>;
