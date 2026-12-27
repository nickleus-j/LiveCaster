using LiveCaster.Models;
using LiveCaster.Services;
using NUnit.Framework;

namespace LiveCaster.Tests;

[TestFixture]
public class LocalizationSearchServiceTests
{
    private LocalizationSearchService _sut = null!;

    private static readonly IReadOnlyDictionary<string, string> SampleResources =
        new Dictionary<string, string>
        {
            ["HomeText"] = "Home",
            ["Audio_only_stream"] = "Audio-only stream",
            ["MainLine"] = "Welcome to Live Caster!",
            ["SessionNotLive"] = "Session is not live right now.",
            ["StageNameLabel"] = "Stage Name",
            ["EmptyValueKey"] = ""
        };

    [SetUp]
    public void SetUp()
    {
        _sut = new LocalizationSearchService();
    }

    [Test]
    public void Search_NullResources_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            _sut.Search(null!, "home"));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("---")]
    [TestCase(null)]
    public void Search_EmptyOrPunctuationOnlyQuery_ReturnsEmpty(string? query)
    {
        var results = _sut.Search(SampleResources, query!);

        Assert.That(results, Is.Empty);
    }

    [Test]
    public void Search_ExactCamelCaseKey_ReturnsScoreOneAndRanksFirst()
    {
        var results = _sut.Search(SampleResources, "HomeText");

        Assert.That(results, Is.Not.Empty);
        Assert.That(results[0].Key, Is.EqualTo("HomeText"));
        Assert.That(results[0].Score, Is.EqualTo(1.0).Within(1e-9));
    }

    [Test]
    public void Search_NormalizedSeparatorsAndCase_MatchesKeyAndValue()
    {
        var results = _sut.Search(SampleResources, "audio-only_stream");

        Assert.That(results, Is.Not.Empty);
        Assert.That(results[0].Key, Is.EqualTo("Audio_only_stream"));
        Assert.That(results[0].Score, Is.EqualTo(1.0).Within(1e-9));
    }

    [Test]
    public void Search_ValueMatchWeightedLowerThanExactKeyMatch()
    {
        var resources = new Dictionary<string, string>
        {
            ["ExactKey"] = "unrelated",
            ["OtherKey"] = "target phrase"
        };

        var results = _sut.Search(resources, "target phrase", minScore: 0.0);

        var valueMatch = results.Single(r => r.Key == "OtherKey");
        Assert.That(valueMatch.Score, Is.EqualTo(0.9).Within(1e-9));
    }

    [Test]
    public void Search_PrefixMatchScoresHigherThanSubstringMatch()
    {
        var resources = new Dictionary<string, string>
        {
            ["PrefixMatch"] = "session start",
            ["SubMatch"] = "my session start"
        };

        var results = _sut.Search(resources, "session", minScore: 0.0);

        Assert.That(results[0].Key, Is.EqualTo("PrefixMatch"));
        Assert.That(results[0].Score, Is.GreaterThanOrEqualTo(results[1].Score));
    }

    [Test]
    public void Search_TypoInKey_StillMatchesViaSimilarity()
    {
        var results = _sut.Search(SampleResources, "StgeNme");

        Assert.That(results.Any(r => r.Key == "StageNameLabel"), Is.True);
    }

    [Test]
    public void Search_RespectsMaxResultsAndDeterministicTieBreak()
    {
        var resources = new Dictionary<string, string>
        {
            ["KeyB"] = "same value",
            ["KeyA"] = "same value",
            ["KeyC"] = "same value"
        };

        var results = _sut.Search(resources, "same value", maxResults: 2, minScore: 0.0);

        Assert.That(results, Has.Count.EqualTo(2));
        Assert.That(results.Select(r => r.Key), Is.EqualTo(new[] { "KeyA", "KeyB" }));
    }

    [Test]
    public void Search_RespectsMinScoreThreshold()
    {
        var results = _sut.Search(SampleResources, "zzzzzzzz", minScore: 0.8);

        Assert.That(results, Is.Empty);
    }

    [Test]
    public void Search_NullResourceValue_DoesNotThrow()
    {
        var resources = new Dictionary<string, string?>
        {
            ["NullableEntry"] = null!,
            ["HomeText"] = "Home"
        };

        Assert.DoesNotThrow(() =>
        {
            var results = _sut.Search(resources!, "home");
            Assert.That(results[0].Key, Is.EqualTo("HomeText"));
        });
    }
}