using System.Runtime.Versioning;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>Os testes que dividem o servidor que já publica. Rodam um de cada vez, depois dos outros.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
[UnsupportedOSPlatform("windows")]
public sealed class PublishServerTestRun : ICollectionFixture<SharedPublishServer>
{
    public const string Name = "Servidor que publica";
}
