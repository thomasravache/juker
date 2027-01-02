using System.Runtime.Versioning;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>Os testes que dividem o computador da pessoa, um de cada vez, cada um com a sua conta.</summary>
[CollectionDefinition(Name)]
[UnsupportedOSPlatform("windows")]
public sealed class PersonComputerTestRun : ICollectionFixture<SharedPersonComputer>
{
    public const string Name = "Computador que busca as cópias";
}
