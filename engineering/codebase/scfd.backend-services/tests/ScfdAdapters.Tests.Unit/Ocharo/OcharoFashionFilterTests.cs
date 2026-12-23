using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdAdapters.Tests.Unit.Ocharo;

/// <summary><c>ocharo-fashion-v1</c> reads silk as a subject, never as part of the Silk Road's name.</summary>
public sealed class OcharoFashionFilterTests
{
    [Theory]
    [InlineData("Silk Road Tourism Expo", false)]
    [InlineData("Выставка «Великий шёлковый путь»", false)]
    [InlineData("Ipak yoʻli festivali", false)]
    [InlineData("Ипак йўли фестивали", false)]
    [InlineData("Silk Road fashion show", true)]
    [InlineData("Выставка шёлка на Великом шёлковом пути", true)]
    [InlineData("Atlas and silk fair", true)]
    public void IsMatch_ShouldNotCountTheSilkRoadAsSilk(string title, bool expected)
    {
        var post = new PostEnvelope
        {
            Type = PostType.Event, Title = title, Text = title + " in Tashkent.",
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        new OcharoFashionFilter().IsMatch(post).Should().Be(expected);
    }
}
