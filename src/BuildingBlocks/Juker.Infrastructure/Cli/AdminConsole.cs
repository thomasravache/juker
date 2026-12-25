namespace Juker.Infrastructure.Cli;

/// <summary>Entrada, resultado e erros de um comando: o terminal, ou textos na memória quando quem chama é um teste.</summary>
public sealed record AdminConsole(TextReader In, TextWriter Out, TextWriter Error);
