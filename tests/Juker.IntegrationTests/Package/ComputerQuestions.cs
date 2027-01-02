namespace Juker.IntegrationTests.Package;

/// <summary>
/// As perguntas do <c>buscar-copias.sh</c>, pelo que a última linha da tela diz. O contrato não fixa o texto: fixa o que se pergunta. Aqui
/// está o mínimo que cada pergunta precisa dizer para a pessoa saber o que responder.
/// </summary>
internal static class ComputerQuestions
{
    /// <summary>A senha da chave que abre as cópias. Quem pergunta é o <c>age</c> ou o próprio programa.</summary>
    public const string Password = "(?i)senha|passphrase";

    /// <summary>O endereço do sinal da busca, que é o deste computador.</summary>
    public const string SearchSignal = "(?i)(sinal|endere[çc]o).*busca|busca.*(sinal|endere[çc]o)";

    /// <summary>O endereço do sinal da cópia, que vai para o servidor.</summary>
    public const string CopySignal = "(?i)(sinal|endere[çc]o).*(c[óo]pia|servidor)|(c[óo]pia|servidor).*(sinal|endere[çc]o)";

    /// <summary>O código da chave mestra, que o site do B2 chama de <c>keyID</c>.</summary>
    public const string MasterId = @"\b([Kk]ey)?ID\b";

    /// <summary>A chave mestra, que o site do B2 chama de <c>applicationKey</c>.</summary>
    public const string MasterKey = "(?i)chave mestra|applicationKey";
}
