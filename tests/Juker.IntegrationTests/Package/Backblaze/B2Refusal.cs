namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>Uma recusa do B2, com o status e o código que a documentação dá a ela.</summary>
internal sealed class B2Refusal(int status, string code, string message, int? retryAfter = null) : Exception(message)
{
    public int Status => status;

    public string Code => code;

    /// <summary>O <c>Retry-After</c>, em segundos.</summary>
    public int? RetryAfter => retryAfter;

    public static B2Refusal BadRequest(string message) => new(400, "bad_request", message);

    public static B2Refusal Unauthorized(string message) => new(401, "unauthorized", message);
}
