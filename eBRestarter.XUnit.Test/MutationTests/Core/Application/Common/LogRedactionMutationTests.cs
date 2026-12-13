using Shouldly;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.XUnit.Test.MutationTests.Core.Application.Common;

[Trait("Category", "Mutation")]
public sealed class LogRedactionMutationTests
{
    private const string Username = "Max.Mustermann";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void MaskIdentifier_ShouldReturnTheEmptyMarker_WhenTheIdentifierIsMissing(string? identifier)
    {
        LogRedaction.MaskIdentifier(identifier).ShouldBe("(empty)");
    }

    [Theory]
    [InlineData("a", "a***")]
    [InlineData("TestUser", "T***")]
    [InlineData(Username, "M***")]
    public void MaskIdentifier_ShouldKeepOnlyTheFirstCharacter(string identifier, string expected)
    {
        string masked = LogRedaction.MaskIdentifier(identifier);

        masked.ShouldBe(expected);
        if (identifier.Length > 1)
        {
            masked.ShouldNotContain(identifier);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void MaskUrlUserSegment_ShouldReturnTheEmptyMarker_WhenTheUrlIsMissing(string? url)
    {
        LogRedaction.MaskUrlUserSegment(url).ShouldBe("(empty)");
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("surfbar/Max.Mustermann")]
    [InlineData("\"surfbar/Max.Mustermann\"")]
    public void MaskUrlUserSegment_ShouldReturnOnlyTheMarker_WhenTheTextIsNoAbsoluteUrl(string url)
    {
        LogRedaction.MaskUrlUserSegment(url).ShouldBe("***");
    }

    [Fact]
    public void MaskUrlUserSegment_ShouldHideTheUsername_InTheSurfbarUrl()
    {
        string masked = LogRedaction.MaskUrlUserSegment(EVisitorLinks.SurfbarFor(Username));

        masked.ShouldBe("https://www.ebesucher.de/surfbar/***");
        masked.ShouldNotContain(Username);
    }

    [Theory]
    [InlineData("\"https://www.ebesucher.de/surfbar/Max.Mustermann\"")]
    [InlineData("https://www.ebesucher.de/surfbar/Max.Mustermann?ref=Max.Mustermann")]
    [InlineData("https://www.ebesucher.de/surfbar/Max.Mustermann#Max.Mustermann")]
    public void MaskUrlUserSegment_ShouldHideTheUsername_WhenTheUrlIsQuotedOrHasAQuery(string url)
    {
        string masked = LogRedaction.MaskUrlUserSegment(url);

        masked.ShouldBe("https://www.ebesucher.de/surfbar/***");
        masked.ShouldNotContain(Username);
    }

    [Fact]
    public void MaskUrlUserSegment_ShouldHideTheUsername_WhenItIsTheOnlyPathSegment()
    {
        string masked = LogRedaction.MaskUrlUserSegment("https://www.ebesucher.de/" + Username);

        masked.ShouldBe("https://www.ebesucher.de/***");
    }

    [Theory]
    [InlineData("https://www.ebesucher.de/surfbar/Max.Mustermann/", "https://www.ebesucher.de/surfbar/***")]
    [InlineData("https://www.ebesucher.de/surfbar/Max.Mustermann//", "https://www.ebesucher.de/surfbar/***")]
    [InlineData("\"https://www.ebesucher.de/surfbar/Max.Mustermann/\"", "https://www.ebesucher.de/surfbar/***")]
    [InlineData("https://www.ebesucher.de/surfbar/", "https://www.ebesucher.de/***")]
    public void MaskUrlUserSegment_ShouldHideTheLastSegment_WhenThePathEndsWithASeparator(string url, string expected)
    {
        string masked = LogRedaction.MaskUrlUserSegment(url);

        masked.ShouldBe(expected);
        masked.ShouldNotContain(Username);
    }

    [Theory]
    [InlineData("https://www.ebesucher.de")]
    [InlineData("https://www.ebesucher.de/")]
    [InlineData("https://www.ebesucher.de/?user=x")]
    public void MaskUrlUserSegment_ShouldReturnOnlyTheServer_WhenThePathIsEmpty(string url)
    {
        LogRedaction.MaskUrlUserSegment(url).ShouldBe("https://www.ebesucher.de/");
    }

    [Fact]
    public void MaskUrlUserSegment_ShouldDropTheUserInformation_BeforeTheHost()
    {
        string masked = LogRedaction.MaskUrlUserSegment("https://Max.Mustermann:secret@www.ebesucher.de/surfbar/Max.Mustermann");

        masked.ShouldBe("https://www.ebesucher.de/surfbar/***");
        masked.ShouldNotContain(Username);
        masked.ShouldNotContain("secret");
    }
}
