using PhoneBox.Agent;
using Xunit;

/// <summary>Finish card text: Claude's final message split into a short summary and the "Next for you:" line.</summary>
public class ClaudeFinishTests
{
    [Fact]
    public void SplitsSummaryAndNextStep()
    {
        var (sum, next) = Transcript.Split("**Rebuilt** the settings screen.\nTests pass.\n\nDetails here.\n\nNext for you: restart the agent");
        Assert.Equal("Rebuilt the settings screen. Tests pass.", sum);
        Assert.Equal("restart the agent", next);
    }

    [Fact]
    public void NoNextStepWhenLineIsMissing()
    {
        var (sum, next) = Transcript.Split("All done.");
        Assert.Equal("All done.", sum);
        Assert.Null(next);
        Assert.Equal(("", (string?)null), Transcript.Split(null));
    }
}
