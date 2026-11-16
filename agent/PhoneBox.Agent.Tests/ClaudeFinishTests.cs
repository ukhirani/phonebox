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

    [Fact]
    public void ReadsDesktopWrapUpQuestion()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, [
            """{"type":"user","message":{"role":"user","content":"fix colors"}}""",
            """{"type":"assistant","message":{"content":[{"type":"tool_use","name":"mcp__ccd_turn__wrap_up","input":{"recap":"Colors fixed.","ask":"Check the build?","actions":[{"label":"Installed"},{"label":"Failed"}]}}]}}""",
        ]);
        var t = Transcript.ReadTurn(path);
        File.Delete(path);
        Assert.Equal("Check the build? (Installed / Failed)", t.Ask);
        Assert.Equal("Colors fixed.", t.Recap);
        Assert.Empty(t.Tools!); // bookkeeping, not work
    }
}
