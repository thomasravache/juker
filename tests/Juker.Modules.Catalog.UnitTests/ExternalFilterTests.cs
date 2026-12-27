using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.YouTube;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class ExternalFilterTests
{
    [Theory]
    [InlineData("status.embeddable", "false")]
    [InlineData("status.embeddable", null)]
    [InlineData("contentDetails.contentRating", """{ "ytRating": "ytAgeRestricted" }""")]
    [InlineData("status.madeForKids", "true")]
    [InlineData("contentDetails.regionRestriction", """{ "blocked": ["US", "BR"] }""")]
    [InlineData("contentDetails.regionRestriction", """{ "allowed": ["US", "PT"] }""")]
    [InlineData("snippet.liveBroadcastContent", "\"live\"")]
    [InlineData("snippet.liveBroadcastContent", "\"upcoming\"")]
    [InlineData("status.privacyStatus", "\"private\"")]
    [InlineData("contentDetails.duration", "\"P0D\"")]
    [InlineData("contentDetails.duration", null)]
    [Trait("Spec", "SPEC-0014:UT-01")]
    public void Video_que_nao_pode_tocar_num_bar_nao_passa(string field, string? value) =>
        ExternalFilter.Allows(Read(VideoJson.Set(field, value))).Should().BeFalse();

    // A duração máxima é de cada bar: aqui, o vídeo de uma hora passa.
    [Theory]
    [InlineData("contentDetails.regionRestriction", """{ "allowed": ["PT", "BR"] }""")]
    [InlineData("contentDetails.regionRestriction", """{ "blocked": ["US"] }""")]
    [InlineData("status.privacyStatus", "\"unlisted\"")]
    [InlineData("status.privacyStatus", "\"public\"")]
    [InlineData("status.madeForKids", null)]
    [InlineData("contentDetails.contentRating", null)]
    [InlineData("contentDetails.duration", "\"PT1S\"")]
    [InlineData("contentDetails.duration", "\"PT1H\"")]
    [Trait("Spec", "SPEC-0014:UT-01")]
    public void Video_que_pode_tocar_passa(string field, string? value) =>
        ExternalFilter.Allows(Read(VideoJson.Set(field, value))).Should().BeTrue();

    private static ListedVideo Read(Action<JsonObject> change) =>
        YouTubeVideos.Read(VideoJson.With(change)).Should().ContainSingle().Subject;
}
