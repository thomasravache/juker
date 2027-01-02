namespace Juker.CiTests.Workflows;

/// <summary>O que um passo de <c>run:</c> fez.</summary>
/// <param name="Name">O nome dele, ou o id.</param>
/// <param name="Ran">Se o <c>if:</c> dele deixou.</param>
/// <param name="ExitCode">Com que código saiu.</param>
/// <param name="Log">O que apareceu no registro, com os erros junto.</param>
internal sealed record StepRun(string Name, bool Ran, int ExitCode, string Log);
