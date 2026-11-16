using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>What a Claude Code transcript says about its latest turn.</summary>
public sealed record TurnInfo(string? LastText, string? Model, long StartedAt, long Tokens,
    string? Prompt = null, IReadOnlyList<string>? Tools = null, string? Cwd = null, long Context = 0,
    string? Ask = null, string? Recap = null);

public static partial class Transcript
{
    /// <summary>Reads the tail of a session transcript (.jsonl): the last turn's start, model, tokens and final text.</summary>
    public static TurnInfo ReadTurn(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return new(null, null, 0, 0);
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            // ponytail: last 4 MB only; a turn longer than that reports from its tail
            if (fs.Length > 4 << 20) fs.Seek(-(4 << 20), SeekOrigin.End);
            using var sr = new StreamReader(fs);
            string? text = null, model = null, prompt = null, cwd = null, ask = null, recap = null;
            long start = 0, context = 0;
            var tools = new List<string>();
            var usage = new Dictionary<string, long>();
            for (var line = sr.ReadLine(); line is not null; line = sr.ReadLine())
            {
                if (!line.StartsWith('{')) continue;
                JsonElement r;
                try { r = JsonDocument.Parse(line).RootElement; } catch (JsonException) { continue; }
                var type = Str(r, "type");
                cwd = Str(r, "cwd") ?? cwd;
                if (!r.TryGetProperty("message", out var m) || m.ValueKind != JsonValueKind.Object) continue;
                if (type == "user" && IsPrompt(r, m))
                {
                    start = DateTimeOffset.TryParse(Str(r, "timestamp"), out var ts) ? ts.ToUnixTimeMilliseconds() : 0;
                    usage.Clear();
                    tools.Clear();
                    text = ask = recap = null;
                    prompt = PromptText(m);
                }
                else if (type == "assistant")
                {
                    model = Str(m, "model") ?? model;
                    if (m.TryGetProperty("usage", out var u) && Str(m, "id") is { } id)
                    {
                        usage[id] = Long(u, "input_tokens") + Long(u, "output_tokens") + Long(u, "cache_creation_input_tokens");
                        context = Long(u, "input_tokens") + Long(u, "cache_read_input_tokens") + Long(u, "cache_creation_input_tokens");
                    }
                    if (m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.Array)
                        foreach (var b in c.EnumerateArray())
                            if (Str(b, "type") == "text" && Str(b, "text") is { Length: > 0 } t) text = t;
                            // the desktop app's next-step box: its recap and question belong on the finish card
                            else if (Str(b, "type") == "tool_use" && Str(b, "name") == "mcp__ccd_turn__wrap_up" && b.TryGetProperty("input", out var w))
                            {
                                recap = Str(w, "recap");
                                ask = Str(w, "ask") is { Length: > 0 } q && w.TryGetProperty("actions", out var acts) && acts.ValueKind == JsonValueKind.Array
                                    && acts.EnumerateArray().Select(a => Str(a, "label")).OfType<string>().ToList() is { Count: > 0 } labels
                                    ? $"{q} ({string.Join(" / ", labels)})" : Str(w, "ask");
                            }
                            // the desktop app's own bookkeeping tools (task list, wrap-up) are not work
                            else if (Str(b, "type") == "tool_use" && Str(b, "name") is { } tool && !tool.StartsWith("mcp__ccd_"))
                                tools.Add(ToolLine(tool[(tool.LastIndexOf("__") is var k and >= 0 ? k + 2 : 0)..], b));
                }
            }
            return new(text, model, start, usage.Values.Sum(), prompt, tools.TakeLast(8).ToList(), cwd, context, ask, recap);
        }
        catch (IOException) { return new(null, null, 0, 0); }
    }

    private static string? PromptText(JsonElement m)
    {
        if (!m.TryGetProperty("content", out var c)) return null;
        var t = c.ValueKind == JsonValueKind.String ? c.GetString() ?? ""
            : string.Join('\n', c.EnumerateArray().Where(b => Str(b, "type") == "text").Select(b => Str(b, "text")));
        // a slash command arrives as <command-name>/x</command-name><command-args>…</command-args>: show it as typed
        var cmd = Regex.Match(t, "<command-name>(.*?)</command-name>", RegexOptions.Singleline);
        if (cmd.Success)
            t = ("/" + cmd.Groups[1].Value.TrimStart('/') + " " + Regex.Match(t, "<command-args>(.*?)</command-args>", RegexOptions.Singleline).Groups[1].Value).Trim();
        return Regex.Replace(t, @"<([a-z-]+)>.*?</\1>", "", RegexOptions.Singleline).Trim();
    }

    /// <summary>"Edit main.js", "Bash dotnet build", "Read notes.md": what a tool call touched, in a few words.</summary>
    private static string ToolLine(string tool, JsonElement b)
    {
        var i = b.TryGetProperty("input", out var x) ? x : default;
        var arg = Str(i, "file_path") is { } f ? Path.GetFileName(f)
            : Str(i, "description") ?? Str(i, "command") ?? Str(i, "pattern") ?? Str(i, "url") ?? Str(i, "query") ?? "";
        arg = arg.ReplaceLineEndings(" ");
        return (tool + " " + (arg.Length > 70 ? arg[..70] + "…" : arg)).Trim();
    }

    /// <summary>The transcript of Claude Code session <paramref name="sessionId"/> (~/.claude/projects/*/{id}.jsonl).</summary>
    public static string? Find(string sessionId)
    {
        if (!Guid.TryParse(sessionId, out _)) return null;
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");
        if (!Directory.Exists(root)) return null;
        return Directory.EnumerateDirectories(root).Select(d => Path.Combine(d, sessionId + ".jsonl")).FirstOrDefault(File.Exists);
    }

    /// <summary>A prompt the user typed (not a tool result or a meta line).</summary>
    private static bool IsPrompt(JsonElement r, JsonElement m)
    {
        if (r.TryGetProperty("isMeta", out var meta) && meta.ValueKind == JsonValueKind.True) return false;
        if (!m.TryGetProperty("content", out var c)) return false;
        if (c.ValueKind == JsonValueKind.String) return true;
        return c.ValueKind == JsonValueKind.Array && c.EnumerateArray().Any(b => Str(b, "type") == "text")
               && !c.EnumerateArray().Any(b => Str(b, "type") == "tool_result");
    }

    /// <summary>The checked-out branch of the repo at <paramref name="cwd"/>, from .git/HEAD (worktrees included).</summary>
    public static string? Branch(string cwd)
    {
        try
        {
            for (var dir = new DirectoryInfo(cwd); dir is not null; dir = dir.Parent)
            {
                var git = Path.Combine(dir.FullName, ".git");
                string? head = null;
                if (Directory.Exists(git)) head = Path.Combine(git, "HEAD");
                else if (File.Exists(git) && File.ReadAllText(git).Trim() is var f && f.StartsWith("gitdir:"))
                    head = Path.Combine(Path.GetFullPath(f[7..].Trim(), dir.FullName), "HEAD");
                if (head is null) continue;
                var h = File.ReadAllText(head).Trim();
                return h.StartsWith("ref: refs/heads/") ? h[16..] : h.Length >= 7 ? h[..7] : null;
            }
        }
        catch { }
        return null;
    }

    /// <summary>Splits Claude's final message into a short summary and the "Next for you:" line (null when there is none).</summary>
    public static (string Summary, string? Next) Split(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return ("", null);
        string? next = null;
        var m = NextLine().Match(text);
        if (m.Success) { next = Plain(m.Groups[1].Value); text = text[..m.Index]; }
        var para = text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
        return (ClaudeHook.Clip(Plain(para), 220) ?? "", ClaudeHook.Clip(next, 240));
    }

    private static string Plain(string s) => Markdown().Replace(s, "").Replace('\n', ' ').Trim();

    [GeneratedRegex(@"(?im)^\W*next for you\W*:\**\s*(.+(?:\n(?!\s*\n).+)*)")]
    private static partial Regex NextLine();

    [GeneratedRegex(@"\*\*|__|`|^#+\s*|^\s*[-*]\s+", RegexOptions.Multiline)]
    private static partial Regex Markdown();

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long Long(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.TryGetInt64(out var l) ? l : 0;
}

/// <summary>
/// Finish cards: the Claude Code Stop hook reports a finished turn; once that session is idle (no background command
/// or subagent still running) the phone gets a "claude-finish" event with a short summary and any next steps.
/// A new Stop for the same session replaces the one still waiting.
/// </summary>
public sealed class ClaudeFinishes(PushStore events, SessionMonitor sessions, QuotaMonitor quotas, ConfigStore cfg, ILogger<ClaudeFinishes> log)
{
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _waiting = new();

    public void Track(JsonElement input)
    {
        if (!cfg.Get().Claude.PhoneApprovals) return;
        var sessionId = input.TryGetProperty("session_id", out var s) ? s.GetString() ?? "" : "";
        var cts = new CancellationTokenSource(TimeSpan.FromMinutes(30));
        if (_waiting.TryGetValue(sessionId, out var old)) old.Cancel();
        _waiting[sessionId] = cts;
        _ = Task.Run(async () =>
        {
            try { await ReportAsync(input, sessionId, cts.Token); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { log.LogWarning("finish card: {Msg}", ex.Message); }
            finally { _waiting.TryRemove(new(sessionId, cts)); cts.Dispose(); }
        });
    }

    private async Task ReportAsync(JsonElement input, string sessionId, CancellationToken ct)
    {
        // wait until the session's own status file says idle (busy / shell = background work still running)
        await Task.Delay(2500, ct);
        AgentSession? session;
        while ((session = sessions.Snapshot().FirstOrDefault(x => x.Id == "claude:" + sessionId)) is { Status: not "idle" })
            await Task.Delay(2000, ct);

        var cwd = input.TryGetProperty("cwd", out var c) ? c.GetString() ?? "" : "";
        var turn = Transcript.ReadTurn(input.TryGetProperty("transcript_path", out var p) ? p.GetString() : null);
        var (summary, next) = Transcript.Split(turn.LastText);
        // a "Next for you:" line wins (it is a step only the user can do); else the wrap-up question
        next ??= ClaudeHook.Clip(turn.Ask, 240);
        if (string.IsNullOrEmpty(summary)) summary = ClaudeHook.Clip(turn.Recap, 220) ?? "";
        var claude = quotas.Snapshot().FirstOrDefault(q => q.Id == "claude");
        var quota = claude is null ? null : string.Join(" · ", claude.Limits.Take(2).Select(l => $"{l.Label} {l.Percent:0}%"));
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        events.Emit("claude-finish", JsonSerializer.SerializeToElement(new
        {
            session = session?.Name ?? Path.GetFileName(cwd.TrimEnd('\\', '/')),
            project = Path.GetFileName(cwd.TrimEnd('\\', '/')),
            branch = Transcript.Branch(cwd),
            model = turn.Model,
            durationMs = turn.StartedAt > 0 ? now - turn.StartedAt : (long?)null,
            tokens = turn.Tokens,
            quota,
            summary,
            next,
        }));
        log.LogInformation("finish card for {Session}", session?.Name ?? sessionId);
    }
}
