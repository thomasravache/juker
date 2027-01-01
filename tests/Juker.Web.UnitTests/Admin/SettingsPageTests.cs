using AngleSharp.Dom;
using AwesomeAssertions;
using Bunit;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A página "Ajustes" (SPEC-0040, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0040:UT-02")]
public sealed class SettingsPageTests : AdminTestContext
{
    private const string Address = "/admin/ajustes";
    private const string TopError = "Confira os campos marcados.";
    private const string NameError = "Escreva o nome do bar, de 2 a 60 letras.";
    private const string MaxPendingError = "Use um número de 1 a 10.";
    private const string ComandasError = "Use números de 1 a 99.999, o menor primeiro.";
    private const string BringBack = "Voltar a tocar";
    private const string NoBans = "Nenhuma música vetada.";
    private const string Disconnect = "Desconectar a TV";
    private const string NoTv = "Nenhuma TV conectada.";
    private const string Generate = "Gerar senha nova";
    private const string PasswordIntro = "Sua senha nova:";

    // O exemplo da seção 6: não é a de ninguém.
    private const string Drawn = "k7mq-w3xe-9hdt-pz5v";

    // Um valor diferente em cada campo, para um não passar pelo outro.
    private static readonly SettingsModel Quiet = new()
    {
        Form = new SettingsForm("Bar do Rock", "11", "310", "4", "12", "61", "6", "7"),
        Banned = [],
        TvConnected = false,
    };

    [Theory]
    [InlineData("nome", "Nome do bar", "Bar do Rock", "Aparece na TV e no celular. O endereço da página não muda.")]
    [InlineData("comandaDe", "Comandas de", "11", null)]
    [InlineData("comandaAte", "até", "310", null)]
    [InlineData("porComanda", "Músicas esperando por comanda", "4", null)]
    [InlineData("minutosMusica", "Duração máxima da música, em minutos", "12", null)]
    [InlineData("minutosRepetir", "Minutos até a mesma música poder ser pedida de novo", "61", "0 deixa repetir logo.")]
    [InlineData("votosTirar", "Votos contra que tiram a música da fila", "6", "0 desliga.")]
    [InlineData("buscas", "Buscas no YouTube por comanda, por noite", "7", "0 desliga.")]
    public void Cada_campo_tem_rotulo_ajuda_e_o_valor_em_vigor(string name, string label, string value, string? hint)
    {
        var panel = Draw(Quiet);

        var field = Field(panel, label);
        field.GetAttribute("name").Should().Be(name);
        field.GetAttribute("value").Should().Be(value);
        field.GetAttribute("aria-invalid").Should().NotBe("true");
        if (hint is not null)
        {
            DescriptionOf(panel, field).Should().Equal(hint);
        }

        // E todos vão juntos, para o mesmo endereço
        var form = field.Closest("form");
        form.Should().NotBeNull();
        form.GetAttribute("action").Should().Be(Address);
        form.GetAttribute("method").Should().BeEquivalentTo("post");
        form.QuerySelectorAll("input[name]").Select(input => input.GetAttribute("name")).Should().BeEquivalentTo(
            [
                "nome", "comandaDe", "comandaAte", "porComanda", "minutosMusica", "minutosRepetir", "votosTirar", "buscas", "karaoke",
                .. Enumerable.Repeat("genero", 14), "qualquerGenero", "visto",
            ]);
    }

    [Fact]
    public void Sem_erro_a_pagina_tem_o_titulo_e_a_ajuda_da_faixa_e_nenhum_aviso()
    {
        var panel = Draw(Quiet);

        panel.All("h1").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Ajustes");
        panel.Text.Should().Contain("Os números que o bar usa.").And.NotContain(TopError).And.NotContain(PasswordIntro);
        panel.All("[role=alert]").Should().BeEmpty();
        panel.All("[aria-invalid=true]").Should().BeEmpty();
    }

    [Fact]
    public void Com_erro_o_texto_fica_ligado_ao_campo_e_o_digitado_continua_la()
    {
        var panel = Draw(Quiet with
        {
            Form = Quiet.Form with { Name = "<b>Z</b>", MaxPendingPerComanda = "abc", ComandaMax = "200" },
            Errors = Errors((nameof(VenueSettings.Name), NameError), (nameof(VenueSettings.MaxPendingPerComanda), MaxPendingError)),
        });

        // No alto, o aviso; em cada campo errado, o texto dele
        panel.All("[role=alert]").Should().ContainSingle().Which.TextContent.Trim().Should().Be(TopError);
        panel.Text.IndexOf(TopError, StringComparison.Ordinal).Should().BeLessThan(panel.Text.IndexOf("Nome do bar", StringComparison.Ordinal));
        ShouldBeWrong(panel, "Nome do bar", NameError);
        ShouldBeWrong(panel, "Músicas esperando por comanda", MaxPendingError);
        panel.All("[aria-invalid=true]").Select(field => field.GetAttribute("name")).Should().Equal("nome", "porComanda");

        // E o que foi digitado, no certo e no errado, como texto
        Field(panel, "Nome do bar").GetAttribute("value").Should().Be("<b>Z</b>");
        Field(panel, "Músicas esperando por comanda").GetAttribute("value").Should().Be("abc");
        Field(panel, "até").GetAttribute("value").Should().Be("200");
    }

    [Fact]
    public void Erro_da_faixa_de_comandas_fica_ligado_ao_primeiro_campo()
    {
        var panel = Draw(Quiet with
        {
            Form = Quiet.Form with { ComandaMin = "300", ComandaMax = null },
            Errors = Errors((nameof(VenueSettings.ComandaMin), ComandasError)),
        });

        ShouldBeWrong(panel, "Comandas de", ComandasError);
        Field(panel, "Comandas de").GetAttribute("value").Should().Be("300");
        (Field(panel, "até").GetAttribute("value") ?? "").Should().BeEmpty();
    }

    [Fact]
    public void Cada_musica_vetada_tem_titulo_artista_e_o_botao_dela_na_ordem_recebida()
    {
        var first = Bar.House("Anna Júlia").Media;
        var second = Bar.House("<script>alert(1)</script>").Media;

        var panel = Draw(Quiet with { Banned = [first, second] });

        var buttons = panel.All("button").Where(button => string.Equals(Panel.TextOf(button), BringBack, StringComparison.Ordinal)).ToList();
        buttons.Should().HaveCount(2);
        foreach (var (button, song) in buttons.Zip([first, second]))
        {
            var (action, fields) = Panel.SendingOf(button);
            action.Should().Be($"{Address}/voltar-a-tocar");
            fields.Should().Contain("mediaId", $"{song.MediaId}");
            panel.QuestionOf(button).Should().BeNull("devolver vale no primeiro toque");
        }

        panel.Text.Should().Match($"*{first.Title}*{first.Artist}*{second.Title}*{second.Artist}*").And.NotContain(NoBans);
        panel.Html.Should().NotContain("<script>alert");
    }

    [Fact]
    public void Sem_veto_e_sem_TV_a_pagina_diz_isso_e_nao_tem_os_botoes()
    {
        var panel = Draw(Quiet);

        panel.Text.Should().ContainAll(NoBans, NoTv);
        panel.Buttons.Should().Contain(Generate).And.NotContain([BringBack, Disconnect]);
    }

    [Fact]
    public void Com_TV_o_botao_pergunta_antes_de_desconectar()
    {
        var panel = Draw(Quiet with { TvConnected = true });

        panel.Text.Should().Contain("TV conectada.").And.NotContain(NoTv);
        var button = panel.Button(Disconnect);
        Panel.SendingOf(button).Action.Should().Be($"{Address}/tv/desconectar");
        var question = panel.QuestionOf(button);
        question.Should().NotBeNull("desconectar pergunta antes");
        Panel.QuestionText(question).Should().Be("Desconectar a TV? A música para até alguém conectar uma TV de novo.");
        question.QuerySelectorAll("button").Select(answer => answer.TextContent.Trim()).Should().Equal(Disconnect, "Cancelar");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("A senha atual não confere.")]
    [InlineData("Muitas tentativas. Tente de novo em 15 minutos.")]
    public void Trocar_senha_pede_a_atual_sempre_vazia_e_diz_por_que_recusou(string? error)
    {
        var panel = Draw(Quiet with { PasswordError = error });

        var current = Field(panel, "Senha atual");
        current.GetAttribute("name").Should().Be("atual");
        current.GetAttribute("type").Should().Be("password");
        (current.GetAttribute("value") ?? "").Should().BeEmpty();
        Field(panel, "Mostrar senha").GetAttribute("type").Should().Be("checkbox");
        Panel.SendingOf(panel.Button(Generate)).Should().Match<(string Action, IReadOnlyDictionary<string, string> Fields)>(
            sending => sending.Action == $"{Address}/senha" && sending.Fields.ContainsKey("atual"));

        panel.Text.Should().NotContain(PasswordIntro).And.NotContain(TopError);
        if (error is not null)
        {
            panel.Text.Should().Contain(error);
        }
    }

    [Fact]
    public void Senha_nova_aparece_com_o_aviso_e_o_caminho_de_volta()
    {
        var panel = Draw(Quiet with { NewPassword = Drawn });

        panel.Text.Should().ContainAll(
            $"{PasswordIntro} {Drawn}. Anote agora: ela não aparece de novo.",
            "Os outros aparelhos com o seu usuário saíram do painel.");
        panel.All("a").Should().ContainSingle(link => string.Equals(link.TextContent.Trim(), "Voltar aos ajustes", StringComparison.Ordinal))
            .Which.GetAttribute("href").Should().Be(Address);
        panel.All("input").Should().NotContain(input => string.Equals(input.GetAttribute("value"), Drawn, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("ajustes", "Ajustes salvos. Já estão valendo.")]
    [InlineData("musica", "A música voltou a tocar aqui.")]
    [InlineData("tv", "TV desconectada.")]
    public void Cada_feito_mostra_o_aviso_dele(string done, string notice)
    {
        var panel = Draw(Quiet with { Done = done });

        panel.All("[role=status]").Select(status => status.TextContent.Trim()).Should().Contain(notice);
        string[] all = ["Ajustes salvos. Já estão valendo.", "A música voltou a tocar aqui.", "TV desconectada."];
        panel.Text.Should().NotContainAny(all.Where(other => !string.Equals(other, notice, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("senha")]
    [InlineData("AJUSTES")]
    [InlineData("<b>feito</b>")]
    public void Feito_desconhecido_nao_mostra_nada(string done)
    {
        var plain = Draw(Quiet);
        plain.Text.Should().Contain("Nome do bar");

        Draw(Quiet with { Done = done }).Html.Should().Be(plain.Html);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-05")]
    public void Texto_do_modelo_nao_mostra_a_senha_nova()
    {
        // O texto pode ir parar num log ou numa exceção
        var text = (Quiet with { NewPassword = Drawn }).ToString();

        text.Contains(Drawn, StringComparison.Ordinal).Should().BeFalse("a senha nova não aparece no texto do modelo");
    }

    private Panel Draw(SettingsModel model) => Panel.Of(Render<SettingsPage>(parameters => parameters.Add(page => page.Model, model)));

    private static Dictionary<string, string[]> Errors(params (string Field, string Message)[] errors) =>
        errors.ToDictionary(error => error.Field, error => new[] { error.Message }, StringComparer.Ordinal);

    /// <summary>O campo com este rótulo, ligado por <c>for</c> ou por estar dentro dele.</summary>
    private static IElement Field(Panel panel, string label)
    {
        var element = panel.All("label").Should()
            .ContainSingle(candidate => string.Equals(Panel.TextOf(candidate), label, StringComparison.Ordinal), "há um campo {0}", label).Subject;
        var field = element.GetAttribute("for") is { } id
            ? panel.All("input").SingleOrDefault(input => string.Equals(input.Id, id, StringComparison.Ordinal))
            : element.QuerySelector("input");
        field.Should().NotBeNull("o rótulo {0} está ligado a um campo", label);
        return field;
    }

    /// <summary>Os textos que o leitor de tela lê com o campo, na ordem.</summary>
    private static IReadOnlyList<string> DescriptionOf(Panel panel, IElement field) =>
    [
        .. (field.GetAttribute("aria-describedby") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => panel.All("[id]").Should().ContainSingle(text => string.Equals(text.Id, id, StringComparison.Ordinal)).Subject)
            .Select(Panel.TextOf),
    ];

    private static void ShouldBeWrong(Panel panel, string label, string error)
    {
        var field = Field(panel, label);
        field.GetAttribute("aria-invalid").Should().Be("true");
        DescriptionOf(panel, field).Should().Contain(error);
    }
}
