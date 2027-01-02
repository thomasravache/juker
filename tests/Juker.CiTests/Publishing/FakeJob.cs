namespace Juker.CiTests.Publishing;

/// <summary>Um job de uma execução do Actions, como ele terminou ou ainda está.</summary>
internal sealed record FakeJob(string Name, string Status = "completed", string? Conclusion = "success");
