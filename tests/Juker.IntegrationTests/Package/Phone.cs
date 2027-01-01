namespace Juker.IntegrationTests.Package;

/// <summary>Um celular: um contêiner numa rede só dele, com a qual a entrada também fala.</summary>
internal sealed record Phone(string Container, string V4, string V6);
