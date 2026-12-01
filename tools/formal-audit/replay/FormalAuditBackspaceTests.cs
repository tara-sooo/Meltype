// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Meltype Contributors
using System.Text.Json;
using Meltype.Composition;
using Meltype.Config;
using Meltype.Ime;
using Meltype.Input;

namespace Meltype.Tests;

internal static class FormalAuditBackspaceTests
{
    private static object Snapshot(CompositionTextState s)
    {
        int p = s.Caret ?? s.Keys.Count;
        return new
        {
            leftRev = s.Keys.Take(p).Reverse().Select(k => (int)k.Raw).ToArray(),
            right = s.Keys.Skip(p).Select(k => (int)k.Raw).ToArray(),
            selecting = false,
        };
    }

    [Test]
    public static void ExportDeletionVectors()
    {
        var path = Environment.GetEnvironmentVariable("AUDIT_BACKSPACE_CASES")
            ?? throw new InvalidOperationException("AUDIT_BACKSPACE_CASES missing");
        using var output = new StreamWriter(path);
        int id = 0, exact = 0, errors = 0;
        var env = TestSupport.Env(CompositionTests.Detector, new Settings { LiveConversion = false });
        CompositionTextState Step(CompositionTextState s, string label, int? width)
        {
            var next = CompositionText.RemoveLast(s, env);
            output.WriteLine(JsonSerializer.Serialize(new
            {
                id = id++, scenario = label, before = Snapshot(s), actual = Snapshot(next), width,
            }));
            if (width is not null) exact++;
            return next;
        }
        // Independently specified, unambiguous mora boundaries. No dictionary
        // or renderer is used to derive these expected widths.
        string[] units = ["ka", "ki", "kyo", "shi", "tsu", "ha", "mi", "u"];
        foreach (var a in units)
        foreach (var b in units)
        foreach (var c in units)
        {
            var s = CompositionText.OfLetters(a + b + c) with { Mode = DisplayMode.Hiragana };
            foreach (var width in new[] { c.Length, b.Length, a.Length })
                s = Step(s, "mora:" + a + b + c, width);
        }
        foreach (var raw in new[] { "kyouha", "k", "ky", "ka", "kyouk", "hello", "matcha", "kan", "nk", "ff", "docs/", "abc", "n", "nn", "nihongo", "pythonno", "medalsha", "www", "10mm", "a-nb", "konnichiha", "sushi", "a", "[]", "kyouhaiitennki", "sumimasen" })
        foreach (var mode in new[] { DisplayMode.Auto, DisplayMode.Hiragana, DisplayMode.Katakana, DisplayMode.HalfWidthAlphanumeric })
        foreach (int settle in new[] { 0, 1, 2 })
        foreach (bool move in new[] { false, true })
        {
            var s = new CompositionTextState { Mode = mode };
            int pos = 0;
            foreach (char c in raw)
            {
                s = CompositionText.Append(s, c);
                pos++;
                if (settle == 2 && pos == Math.Max(1, raw.Length / 2)) s = CompositionText.Settle(s);
            }
            if (settle == 1) s = CompositionText.Settle(s);
            string label = $"{raw}/{mode}/settle={settle}/move={move}";
            try
            {
                if (move) s = CompositionText.MoveCaret(s, env, VirtualKeys.Left) ?? s;
                for (int i = 0; i <= raw.Length + 1; i++)
                {
                    bool emptyLeft = (s.Caret ?? s.Keys.Count) == 0;
                    s = Step(s, label, null);
                    if (emptyLeft) break;
                }
            }
            catch (Exception e)
            {
                errors++;
                Console.WriteLine($"DELETE_EXCEPTION {label}: {e.GetType().Name}: {e.Message}");
            }
        }
        Console.WriteLine($"deletion vectors: total={id} exact={exact} exceptions={errors}");
        Assert.Equal(1536, exact);
        Assert.Equal(0, errors);
    }

    [Test]
    public static void PublicBackspaceDrain()
    {
        // No exact key sequence was provided in #2613. These are independent
        // candidate sequences, not a reconstruction of the reporter's action.
        int cases = 0, events = 0, failures = 0;
        foreach (var raw in new[] { "kyouha", "kyou", "kyouk", "k", "ky", "kan", "nk", "matcha", "hello", "nihongo", "konnichiha", "sushi", "sumimasen", "pythonno", "medalsha", "ff", "nn", "10mm" })
        foreach (bool live in new[] { false, true })
        foreach (bool auto in new[] { false, true })
        foreach (int form in Enumerable.Range(0, 5))
        {
            var settings = new Settings { LiveConversion = live, AutoDetection = auto,
                LearningEnabled = false, PredictiveCandidates = false, AutoCorrectAfterCommit = false };
            var session = new TestSession(() => settings, timeMs: () => 1000L);
            const string before = "既存文章。";
            const string after = "後文。";
            SessionResult Send(int vk, int ch = 0)
            {
                events++;
                return session.Send(new ImeEvent.KeyPressed(new ImeKey { Vk = vk, Ch = ch }), before, after);
            }
            string label = $"{raw}/live={live}/auto={auto}/form={form}";
            try
            {
                SessionResult? r = null;
                foreach (char c in raw) r = Send(char.ToUpperInvariant(c), c);
                if (form == 1 || form == 2)
                {
                    r = Send(VirtualKeys.Space, ' ');
                    if (form == 2 && r.View is not null) r = Send(VirtualKeys.Escape);
                }
                if (form == 3) r = Send(VirtualKeys.F6);
                if (form == 4) r = Send(VirtualKeys.F10);
                // A Space may already have committed an English word. Only
                // drain remaining preedit; do not simulate application deletion.
                if (r?.View is null) { cases++; continue; }
                for (int i = 0; i <= raw.Length + 2 && r.View is not null; i++)
                {
                    r = Send(VirtualKeys.Back);
                    Assert.Equal(0, r.Commits.Count, label + ": deletion must not commit");
                }
                Assert.True(r.View is null, label + ": preedit did not drain");
                var refreshed = session.Send(new ImeEvent.ConversionFinished(), before, after);
                Assert.True(refreshed.View is null && refreshed.Commits.Count == 0, label + ": refresh revived preedit");
                var finish = session.Send(new ImeEvent.CommitRequested(), before, after);
                Assert.True(finish.View is null && finish.Commits.Count == 0, label + ": empty commit");
            }
            catch (Exception e)
            {
                failures++;
                Console.WriteLine($"DRAIN_DIFF {label}: {e.GetType().Name}: {e.Message}");
            }
            cases++;
        }
        Console.WriteLine($"public backspace: cases={cases} keyEvents={events} differences={failures}");
        Assert.Equal(360, cases);
        Assert.Equal(0, failures);
    }
}
