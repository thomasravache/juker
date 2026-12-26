using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Js;

[Trait("Category", "Unit")]
public sealed class LiveScriptTests
{
    private const string A = "<p>A</p>";
    private const string B = "<p>B</p>";
    private const string C = "<p>C</p>";
    private const string CaddyPage = "<!doctype html><html><body><h1>502</h1></body></html>";

    private const int Redirect = 0;

    [Fact]
    [Trait("Spec", "SPEC-0048:UT-02")]
    public void Resposta_boa_so_entra_quando_mudou_e_a_pessoa_nao_esta_mexendo()
    {
        var region = new Region();

        region.Receive(200, A).Should().Be("troca", "é a primeira, e não há com o que comparar");
        region.Receive(200, A).Should().Be("nada", "é igual");
        region.Receive(200, B).Should().Be("troca", "mudou");
        region.Receive(200, C, busy: true).Should().Be("nada", "a pessoa está mexendo");
        region.Receive(200, C).Should().Be("troca", "ela terminou, e o texto continua novo");
        region.Receive(200, C).Should().Be("nada");

        // E a primeira resposta também espera a pessoa
        var busy = new Region();
        busy.Receive(200, A, busy: true).Should().Be("nada");
        busy.Receive(200, A).Should().Be("troca");
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:UT-02")]
    public void Segunda_falha_seguida_mostra_o_aviso_e_resposta_boa_recomeca_a_conta()
    {
        // Dado um trecho em dia
        var region = new Region();
        region.Receive(200, A).Should().Be("troca");

        // Quando a rede cai e depois vem a página de erro do Caddy, então só a segunda falha avisa, e o aviso fica
        region.Receive(null).Should().Be("nada");
        region.Receive(502, CaddyPage).Should().Be("aviso");
        region.Receive(null).Should().Be("aviso");

        // E o que estava na tela continua valendo: a mesma resposta não troca nada
        region.Receive(200, A).Should().Be("nada");

        // Quando falha, volta e falha, então não são duas seguidas
        region.Receive(500, CaddyPage).Should().Be("nada");
        region.Receive(200, A).Should().Be("nada");
        region.Receive(null).Should().Be("nada");
        region.Receive(null).Should().Be("aviso");
    }

    [Theory]
    [InlineData(Redirect)]
    [InlineData(401)]
    [Trait("Spec", "SPEC-0048:UT-02")]
    public void Redirecionamento_e_401_abrem_a_pagina_mesmo_no_meio_de_uma_queda(int status)
    {
        var region = new Region();
        region.Receive(status, B).Should().Be("abrir a página");

        region.Receive(200, A);
        region.Receive(null).Should().Be("nada");
        region.Receive(status, B).Should().Be("abrir a página");
    }

    [Theory]
    [InlineData(204)]
    [InlineData(206)]
    [InlineData(400)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(503)]
    [InlineData(null)]
    [Trait("Spec", "SPEC-0048:UT-02")]
    public void So_200_entra_e_todo_outro_status_e_falha(int? status)
    {
        var region = new Region();
        region.Receive(status, B).Should().Be("nada");
        region.Receive(status, B).Should().Be("aviso");

        region.Receive(200, B).Should().Be("troca");
    }

    [Fact]
    [Trait("Spec", "SPEC-0048:UT-02")]
    public void O_arquivo_tem_ate_120_linhas()
    {
        LiveScript.RequireFile();

        File.ReadAllLines(LiveScript.FullPath).Length.Should().BePositive().And.BeLessThanOrEqualTo(120);
    }

    /// <summary>O que o trecho guarda entre uma resposta e outra: o último texto que entrou e as falhas seguidas.</summary>
    private sealed class Region
    {
        private readonly LiveScript _script = LiveScript.Load();
        private string? _last;
        private int _failures;

        /// <summary>O que acontece na tela com esta resposta, nas palavras da spec.</summary>
        public string Receive(int? status, string text = "", bool busy = false)
        {
            (var step, _failures) = _script.NextStep(_failures, status);
            switch (step)
            {
                case "open":
                    return "abrir a página";
                case "warn":
                    return "aviso";
                case "wait":
                    return "nada";
                case "text" when _script.ShouldSwap(_last, text, busy):
                    _last = text;
                    return "troca";
                case "text":
                    return "nada";
                default:
                    return $"passo desconhecido: {step}";
            }
        }
    }
}
