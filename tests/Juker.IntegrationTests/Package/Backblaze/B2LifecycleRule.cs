namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>Uma regra de limpeza do balde.</summary>
/// <param name="HideAfter">Dias do envio até esconder.</param>
/// <param name="DeleteAfter">Dias de escondido até apagar.</param>
internal sealed record B2LifecycleRule(string Prefix, int? HideAfter, int? DeleteAfter);
