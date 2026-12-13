using Kata.Logic.Learning;

namespace Kata.Tests.Learning;

public sealed class AnswerCheckTests
{
    [Fact]
    public void CaseSpacesAndPunctuationAreIgnored()
    {
        // taken over from the old app's answer test
        var r = AnswerCheck.Check("  SELAMAT   PAGI! ", ["selamat pagi"]);
        Assert.True(r.Accepted);
        Assert.Equal("selamat pagi", r.Normalized);
    }

    [Fact]
    public void Nfkc_FullwidthAndLigaturesMatch()
    {
        Assert.True(AnswerCheck.Check("ｍａｋａｎ", ["makan"]).Accepted);
        Assert.True(AnswerCheck.Check("ﬁsch", ["fisch"]).Accepted);
        // letter + combining diaeresis equals the one letter (also without ICU)
        Assert.True(AnswerCheck.Check("tu\u0308r", ["t\u00FCr"]).Accepted);
    }

    [Fact]
    public void AnyAcceptedAlternativeCounts()
    {
        Assert.True(AnswerCheck.Check("Haus", ["das Haus", "Haus"]).Accepted);
    }

    [Fact]
    public void WrongAnswerWithoutNearMissHasNoHint()
    {
        var r = AnswerCheck.Check("makan", ["minum"]);
        Assert.False(r.Accepted);
        Assert.Null(r.TypoHint);
    }

    [Fact]
    public void TypoGivesHintButIsNeverAccepted()
    {
        var r = AnswerCheck.Check("makn", ["makan"]);
        Assert.False(r.Accepted);
        Assert.Equal("makan", r.TypoHint);
    }

    [Fact]
    public void ShortWordsAllowOneLongWordsTwo()
    {
        Assert.Null(AnswerCheck.Check("mxkxn", ["makan"]).TypoHint);          // 2 off, short
        Assert.Equal("terima kasih", AnswerCheck.Check("terima kaxxh", ["terima kasih"]).TypoHint); // 2 off, long
        Assert.Null(AnswerCheck.Check("terimx kxxxh", ["terima kasih"]).TypoHint); // 3 off
    }

    [Fact]
    public void EmptyAnswerIsNotAcceptedAndHasNoHint()
    {
        var r = AnswerCheck.Check("   ", ["a"]);
        Assert.False(r.Accepted);
        Assert.Null(r.TypoHint);
    }

    [Theory]
    [InlineData("anak anak")]
    [InlineData("anak-anak")]
    [InlineData("Anak  Anak")]
    [InlineData("anakanak")]
    public void AHyphenatedAnswerIsAcceptedWithSpaceHyphenOrNothing(string given)
    {
        Assert.True(AnswerCheck.Check(given, ["anak-anak"]).Accepted);
        Assert.True(AnswerCheck.Check(given, ["anak anak"]).Accepted);
    }

    [Fact]
    public void ASpaceOnlyFoldsTheAnswerNotTheWords()
    {
        Assert.True(AnswerCheck.Check("anak laki laki", ["anak laki-laki"]).Accepted);
        Assert.False(AnswerCheck.Check("anak", ["anak-anak"]).Accepted);
        Assert.False(AnswerCheck.Check("", [""]).Accepted);
    }
}
