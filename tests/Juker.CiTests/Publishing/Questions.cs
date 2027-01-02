namespace Juker.CiTests.Publishing;

/// <summary>
/// As perguntas do <c>publicar</c>, pelo que a última linha da tela diz, e o que a pessoa responde. O contrato não fixa o texto: fixa o que
/// se pergunta. Aqui está o mínimo que cada pergunta precisa dizer para a pessoa saber o que responder.
/// </summary>
internal static class Questions
{
    public const string Account = @"(?i)^\W*conta\b";
    public const string Repository = @"(?i)^\W*reposit[óo]rio\b";

    /// <summary>Nada novo: pôr a mesma no ar de novo? Enter = não.</summary>
    public const string Again = @"(?i)de novo.*\benter\b|\benter\b.*de novo";

    /// <summary>A senha: o texto é do <c>ssh-keygen</c> ou do próprio programa.</summary>
    public const string Password = "(?i)senha|passphrase";

    /// <summary>O número sugerido, que o Enter aceita.</summary>
    public const string Number = @"(?i)v\d+\.\d+\.\d+.*\benter\b|\benter\b.*v\d+\.\d+\.\d+";

    public static Reply PasswordIs(string password, int times = 1) => new(Password, $"{password}\n", times);

    /// <summary>As respostas de quem aceita tudo. O repositório e a conta só são perguntados na primeira vez.</summary>
    public static IReadOnlyList<Reply> Usual(string password) =>
    [
        new(Account, $"{FakeGitHubServer.Account}\n"),
        new(Repository, $"{FakeGitHubServer.Repository}\n"),
        new(Again, "\n"),
        PasswordIs(password),
        new(Number, "\n"),
    ];
}
