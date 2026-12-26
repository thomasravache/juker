using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Juker.Modules.Catalog.Infrastructure.YouTube;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class LeftOutTests
{
    [Fact]
    [Trait("Spec", "SPEC-0016:UT-02")]
    public void Video_que_o_YouTube_nao_devolveu_conta_como_privado() =>
        LeftOutRule.Find(null).Should().Be(LeftOutReason.Private);

    [Theory]
    [InlineData("status.privacyStatus", "\"private\"", LeftOutReason.Private)]
    [InlineData("status.embeddable", "false", LeftOutReason.NotPlayableOutside)]
    [InlineData("status.embeddable", null, LeftOutReason.NotPlayableOutside)]
    [InlineData("contentDetails.contentRating", """{ "ytRating": "ytAgeRestricted" }""", LeftOutReason.NotPlayableOutside)]
    [InlineData("contentDetails.regionRestriction", """{ "blocked": ["US", "BR"] }""", LeftOutReason.BlockedInBrazil)]
    [InlineData("contentDetails.regionRestriction", """{ "allowed": ["US", "PT"] }""", LeftOutReason.BlockedInBrazil)]
    [InlineData("contentDetails.regionRestriction", """{ "allowed": [] }""", LeftOutReason.BlockedInBrazil)]
    [InlineData("status.madeForKids", "true", LeftOutReason.MadeForKids)]
    [InlineData("snippet.liveBroadcastContent", "\"live\"", LeftOutReason.LiveNow)]
    [InlineData("snippet.liveBroadcastContent", "\"upcoming\"", LeftOutReason.LiveNow)]
    [InlineData("contentDetails.duration", "\"P0D\"", LeftOutReason.LiveNow)]
    [InlineData("contentDetails.duration", null, LeftOutReason.LiveNow)]
    [InlineData("contentDetails.duration", "\"PT0.5S\"", LeftOutReason.LiveNow)]
    [InlineData("contentDetails.duration", "\"PT0.999S\"", LeftOutReason.LiveNow)]
    [InlineData("contentDetails.duration", "\"PT10M1S\"", LeftOutReason.TooLong)]
    [InlineData("contentDetails.duration", "\"PT1H2M3S\"", LeftOutReason.TooLong)]
    [InlineData("contentDetails.duration", "\"P1DT1S\"", LeftOutReason.TooLong)]
    [Trait("Spec", "SPEC-0016:UT-02")]
    public void Video_que_nao_serve_fica_de_fora_pelo_motivo_da_tabela(string field, string? value, LeftOutReason expected) =>
        LeftOutRule.Find(Read(VideoJson.Set(field, value))).Should().Be(expected);

    [Theory]
    [InlineData("status.privacyStatus", "\"unlisted\"")]
    [InlineData("status.madeForKids", null)]
    [InlineData("contentDetails.contentRating", null)]
    [InlineData("contentDetails.contentRating", """{ "djctqRating": "djctqL" }""")]
    [InlineData("contentDetails.regionRestriction", """{ "allowed": ["PT", "BR"] }""")]
    [InlineData("contentDetails.regionRestriction", """{ "blocked": ["US"] }""")]
    [InlineData("contentDetails.duration", "\"PT10M\"")]
    [InlineData("contentDetails.duration", "\"PT45S\"")]
    [InlineData("contentDetails.duration", "\"PT1S\"")]
    [Trait("Spec", "SPEC-0016:UT-02")]
    public void Video_que_serve_entra(string field, string? value) =>
        LeftOutRule.Find(Read(VideoJson.Set(field, value))).Should().BeNull();

    // Cada par junta um motivo com o seguinte da tabela: vale o primeiro.
    [Theory]
    [InlineData("status.privacyStatus", "\"private\"", "status.embeddable", "false", LeftOutReason.Private)]
    [InlineData(
        "status.embeddable", "false", "contentDetails.regionRestriction", """{ "blocked": ["BR"] }""", LeftOutReason.NotPlayableOutside)]
    [InlineData(
        "contentDetails.regionRestriction", """{ "blocked": ["BR"] }""", "status.madeForKids", "true", LeftOutReason.BlockedInBrazil)]
    [InlineData("status.madeForKids", "true", "snippet.liveBroadcastContent", "\"live\"", LeftOutReason.MadeForKids)]
    [InlineData("snippet.liveBroadcastContent", "\"live\"", "contentDetails.duration", "\"PT12M\"", LeftOutReason.LiveNow)]
    [InlineData("status.embeddable", "false", "contentDetails.duration", "\"PT12M\"", LeftOutReason.NotPlayableOutside)]
    [Trait("Spec", "SPEC-0016:UT-02")]
    public void Com_dois_motivos_vale_o_primeiro_da_tabela(
        string field, string value, string otherField, string otherValue, LeftOutReason expected) =>
        LeftOutRule.Find(Read(VideoJson.Set(field, value), VideoJson.Set(otherField, otherValue))).Should().Be(expected);

    [Theory]
    [InlineData("PT10M", "10:00")]
    [InlineData("PT45S", "0:45")]
    [InlineData("PT5S", "0:05")]
    [InlineData("PT1S", "0:01")]
    [InlineData("PT4M38S", "4:38")]
    [Trait("Spec", "SPEC-0016:UT-02")]
    public void Duracao_sai_em_minutos_e_segundos(string duration, string expected)
    {
        using var sheet = new StringWriter();

        SheetWriter.Write(sheet, [Read(VideoJson.Set("contentDetails.duration", $"\"{duration}\""))], MediaKind.Clip, house: false);

        sheet.ToString().Should().Contain($";https://youtu.be/abcDEF123_-;{expected};");
    }

    [Theory]
    [InlineData("<!DOCTYPE html><html></html>")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{ "items": [{ "id": "abcDEF123_-" """)]
    [Trait("Spec", "SPEC-0016:UT-02")]
    public void Texto_que_nao_e_a_resposta_esperada_nao_da_videos(string text) =>
        YouTubeVideos.Read(text).Should().BeNull();

    [Theory]
    [InlineData("id", null)]
    [InlineData("snippet.title", null)]
    [InlineData("snippet.channelTitle", null)]
    [InlineData("contentDetails.duration", "\"4:38\"")]
    [Trait("Spec", "SPEC-0016:UT-02")]
    public void Resposta_sem_um_campo_que_a_planilha_usa_nao_da_videos(string field, string? value) =>
        YouTubeVideos.Read(VideoJson.With(VideoJson.Set(field, value))).Should().BeNull();

    private static ListedVideo Read(params Action<JsonObject>[] changes) =>
        YouTubeVideos.Read(VideoJson.With(changes)).Should().ContainSingle().Subject;
}
