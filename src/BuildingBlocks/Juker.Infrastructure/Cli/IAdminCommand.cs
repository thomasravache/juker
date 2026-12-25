using System.CommandLine;

namespace Juker.Infrastructure.Cli;

/// <summary>Um comando de <c>juker admin</c>. O que ele usar vem pelo construtor.</summary>
public interface IAdminCommand
{
    /// <summary>Monta o comando, que lê e escreve só pelo <paramref name="console"/>.</summary>
    Command Create(AdminConsole console);
}
