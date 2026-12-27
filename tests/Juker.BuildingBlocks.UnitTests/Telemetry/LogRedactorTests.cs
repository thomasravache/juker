using AwesomeAssertions;
using Juker.Infrastructure.Telemetry;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>Cada linha da tabela do redator, na mensagem, nos valores e na exceção. Todo segredo daqui é inventado.</summary>
[Trait("Category", "Unit")]
public sealed class LogRedactorTests
{
    // O endereço tem um IP e um parâmetro que as outras regras trocariam no meio: tem de sair inteiro.
    private const string Webhook = "https://203.0.113.50/avisos/canal-inventado?token=abc#fim";
    private const string ApiKey = "chave-inventada-de-teste";
    private const string Password = "senha+do/banco=1";
    private const string ShortSecret = "onze-letras";

    private const string Letters43 = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLM_-01";
    private const string Pass22 = "abcdefghijklmnopqrs_-0";

    private readonly LogRedactor _redactor = new([Webhook, ApiKey, Password, ShortSecret]);

    [Theory]
    [InlineData("Password", "Xk9 mesa 4")]
    [InlineData("SENHA", "abc")]
    [InlineData("SessionToken", "abc")]
    [InlineData("cookie", "a=b; c=d")]
    [InlineData("AuthorizationHeader", "Bearer abc")]
    [InlineData("ClientSecret", "abc")]
    [InlineData("YouTubeApiKey", "abc")]
    [InlineData("Passe", "abc")]
    [InlineData("NetworkKey", "rede-do-bar")]
    [InlineData("webhookUrl", "https://avisos.exemplo/x")]
    [InlineData("Code", "4821")]
    [InlineData("codigo", "0000")]
    [InlineData("Pin", "4821")]
    [InlineData("Code", Pass22)]
    [Trait("Spec", "SPEC-0008:UT-03")]
    public void Campo_que_guarda_segredo_perde_o_valor_inteiro_tambem_na_mensagem_e_na_excecao(string name, string value)
    {
        var line = new LogLine($"Chegou {value} agora", [new("Comanda", "12"), new(name, value)], $"Erro com {value} no meio");

        var redacted = _redactor.Redact(line);

        redacted.Message.Should().Be("Chegou [oculto] agora");
        redacted.Data.Select(field => (field.Key, field.Value)).Should().Equal(("Comanda", "12"), (name, "[oculto]"));
        redacted.Exception.Should().Be("Erro com [oculto] no meio");
    }

    [Theory]
    [InlineData("ErrorCode", "PIN_INVALID")]
    [InlineData("Position", "4821")]
    [InlineData("Code", "PIN_INVALID")]
    [InlineData("Code", "48213")]
    [InlineData("Pin", "482")]
    [InlineData("Name", "Bar do Rock")]
    [InlineData("Address", "127.0.0.1")]
    [InlineData("Elapsed", "12:30:45")]
    [Trait("Spec", "SPEC-0008:UT-03")]
    public void Campo_parecido_que_nao_e_segredo_sai_igual(string name, string value)
    {
        var line = new LogLine($"Chegou {value} agora", [new(name, value)], $"Erro com {value} no meio");

        ShouldBeSame(_redactor.Redact(line), line);
    }

    [Theory]
    [InlineData("de 203.0.113.9 agora", "de [oculto] agora")]
    [InlineData("Connection refused (203.0.113.9:443)", "Connection refused ([oculto]:443)")]
    [InlineData("de 2001:db8::7 agora", "de [oculto] agora")]
    [InlineData("de 2001:0DB8:0000:0000:0000:0000:0000:0007 agora", "de [oculto] agora")]
    [InlineData("de ::ffff:203.0.113.9 agora", "de [oculto] agora")]
    [InlineData("Cookie: __Host-juker-cliente=abc123; outro=1", "Cookie: __Host-juker-cliente=[oculto]; outro=1")]
    [InlineData("Cookie: outro=1; juker-tv=abc123", "Cookie: outro=1; juker-tv=[oculto]")]
    [InlineData("GET /videos?part=id&key=abc123&list=PL1", "GET /videos?part=id&key=[oculto]&list=PL1")]
    [InlineData("GET /x?token=abc123&n=1", "GET /x?token=[oculto]&n=1")]
    [InlineData("GET /b/rock?k=abc123", "GET /b/rock?k=[oculto]")]
    [InlineData("comanda=12&codigo=4821", "comanda=12&codigo=[oculto]")]
    [InlineData("usuario=ana&senha=abc123", "usuario=ana&senha=[oculto]")]
    [InlineData("sessão " + Letters43 + " aberta", "sessão [oculto] aberta")]
    [InlineData("POST " + Webhook + " falhou", "POST [oculto] falhou")]
    [InlineData("com " + ApiKey + " recusada", "com [oculto] recusada")]
    [InlineData("Password=" + Password + ";Port=5432", "Password=[oculto];Port=5432")]
    [Trait("Spec", "SPEC-0008:UT-03")]
    public void Segredo_no_meio_de_qualquer_texto_e_trocado(string text, string expected)
    {
        var redacted = _redactor.Redact(new LogLine(text, [new("Detalhe", text), new("Comanda", "12")], text));

        redacted.Message.Should().Be(expected);
        redacted.Data.Select(field => (field.Key, field.Value)).Should().Equal(("Detalhe", expected), ("Comanda", "12"));
        redacted.Exception.Should().Be(expected);
    }

    [Theory]
    [InlineData("12:30:45")]
    [InlineData("Position 4821")]
    [InlineData("PIN_INVALID")]
    [InlineData("Bar do Rock")]
    [InlineData("127.0.0.1")]
    [InlineData("http://127.0.0.1:8080 e http://0.0.0.0:8080")]
    [InlineData("::1 e ::")]
    [InlineData("a" + Letters43)]
    [InlineData("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLM_-0")]
    [InlineData("com " + ShortSecret + " não conta")]
    [Trait("Spec", "SPEC-0008:UT-03")]
    public void Texto_parecido_que_nao_e_segredo_sai_igual(string text)
    {
        var line = new LogLine(text, [new("Detalhe", text)], text);

        ShouldBeSame(_redactor.Redact(line), line);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:UT-03")]
    public void Linha_sem_excecao_continua_sem_excecao()
    {
        _redactor.Redact(new LogLine("de 203.0.113.9", [], null)).Exception.Should().BeNull();
    }

    private static void ShouldBeSame(LogLine redacted, LogLine line)
    {
        redacted.Message.Should().Be(line.Message);
        redacted.Data.Should().Equal(line.Data);
        redacted.Exception.Should().Be(line.Exception);
    }

    [Theory]
    [InlineData("Erro com 203.0.113.9", "[oculto]")]
    [InlineData(null, null)]
    [Trait("Spec", "SPEC-0008:UT-03")]
    public void Limite_de_tempo_estourado_oculta_a_linha_inteira_e_nao_chega_a_quem_escreveu_o_log(string? exception, string? expected)
    {
        var fields = new TimedOutFields(new("Comanda", "12"), new("Detalhe", "veio de 203.0.113.9"));

        var redacted = _redactor.Redact(new LogLine("Chegou 203.0.113.9", fields, exception));

        fields.HasTimedOut.Should().BeTrue("a limpeza tem de ter sido interrompida");
        redacted.Message.Should().Be("[oculto]");
        redacted.Data.Select(field => (field.Key, field.Value)).Should().Equal(("Comanda", "[oculto]"), ("Detalhe", "[oculto]"));
        redacted.Exception.Should().Be(expected);
    }
}
