// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Meltype Contributors
using Meltype.Composition;
using Meltype.Config;
using Meltype.Detection;
using Meltype.Ime;
using Meltype.Input;

namespace Meltype.Tests;

internal static class FormalAuditBatchReachabilityTests
{
    // Only the normal public session event path is used in this test.
    // The disposable instrumentation records raw commits before Verify.
    private sealed class Front
    {
        readonly TestSession session;
        long now = 1000;
        string before = "既存文章。\nI love ", after = "\n既存後文。";
        public CompositionView? View;
        public long Events, Commits, Carets, Deletes, Batches, Hazardous;
        public Front(Settings settings)
        {
            session = new TestSession(() => settings,
                classifyDirect: (letters, final) => final ? Verdict.Japanese : Verdict.Undecided,
                timeMs: () => now);
            Send(new ImeEvent.JapaneseModeSelected());
        }
        public SessionResult Send(ImeEvent e)
        {
            now += 30; Events++;
            var r = session.Send(e, before, after);
            bool earlierCaret = false, hazard = false;
            if (r.Commits.Count > 1) Batches++;
            foreach (var edit in r.Commits)
            {
                Commits++;
                if (edit.DeleteBefore > 0) { Deletes++; if (earlierCaret) hazard = true; }
                if (edit.CaretBack > 0) { Carets++; earlierCaret = true; }
                if (edit.DeleteBefore < 0 || edit.DeleteBefore > before.Length ||
                    edit.CaretBack < 0 || edit.CaretBack > edit.Text.Length)
                    throw new InvalidOperationException("edit outside simulated document");
                if (edit.DeleteBefore > 0 && !before.EndsWith(edit.Expect ?? "", StringComparison.Ordinal))
                    throw new InvalidOperationException("edit suffix mismatch");
                before = before[..^edit.DeleteBefore] + edit.Text;
                if (edit.CaretBack > 0)
                {
                    after = before[^edit.CaretBack..] + after;
                    before = before[..^edit.CaretBack];
                }
            }
            if (hazard) Hazardous++;
            View = r.View;
            return r;
        }
        public void Wait() => now += 800;
        public void Down(int vk, bool releaseFollows, bool shift = false)
        {
            int ch = vk switch
            {
                >= 'A' and <= 'Z' => shift ? vk : vk + 32,
                VirtualKeys.Space => ' ',
                0xDB => shift ? '{' : '[',
                0xDD => shift ? '}' : ']',
                '9' when shift => '(',
                '0' when shift => ')',
                >= '0' and <= '9' => vk,
                _ => 0,
            };
            var r = Send(new ImeEvent.KeyPressed(new ImeKey { Vk = vk, Ch = ch, Shift = shift, ReleaseFollows = releaseFollows }));
            if (!r.Consumed && View is null)
            {
                if (ch > 0) before += (char)ch;
                else if (vk == VirtualKeys.Return) before += "\n";
                else if (vk == VirtualKeys.Back && before.Length > 0) before = before[..^1];
                else if (vk == VirtualKeys.Left && before.Length > 0) { after = before[^1..] + after; before = before[..^1]; }
                else if (vk == VirtualKeys.Right && after.Length > 0) { before += after[..1]; after = after[1..]; }
            }
        }
        public void Up(int vk) => Send(new ImeEvent.KeyReleased(new ImeKeyRelease(vk)));
        public void Tap(int vk, bool releaseFollows, bool shift = false)
        {
            Down(vk, releaseFollows, shift);
            if (releaseFollows) Up(vk);
        }
        public void Type(string word, bool releaseFollows)
        {
            foreach (char c in word)
                Tap(c switch { '[' => 0xDB, ']' => 0xDD, '(' => '9', ')' => '0',
                    ' ' => VirtualKeys.Space, _ => char.ToUpperInvariant(c) },
                    releaseFollows, c is '(' or ')' || char.IsAsciiLetterUpper(c));
        }
    }

    [Test]
    public static void BatchReachability()
    {
        int cases = 0;
        long events = 0, commits = 0, carets = 0, deletes = 0, batches = 0, hazards = 0;
        // QWERTY, SKY, plus every kana layout. Each case starts a fresh field.
        foreach (int profile in Enumerable.Range(0, 8))
        foreach (bool live in new[] { false, true })
        foreach (bool explicitRelease in new[] { false, true })
        foreach (bool keep in new[] { false, true })
        foreach (string seed in new[] { "[]", "()", "sushi", "kan", "kw", "ka", "dj", "hello" })
        foreach (int tail in Enumerable.Range(0, 8))
        {
            var settings = new Settings
            {
                LiveConversion = live, CursorIntoBrackets = true, AutoCorrectAfterCommit = true,
                ContinueAfterConversion = keep, PartialCommit = true, SeparateKeyRoles = true,
                DirectModeAutoDetect = true, LearningEnabled = false,
                InputStyle = profile >= 2 ? InputStyle.Kana : InputStyle.Romaji,
                KanaLayout = profile >= 2 ? (KanaLayout)(profile - 2) : KanaLayout.Jis,
                RomajiLayout = profile == 1 ? RomajiLayout.Sky : RomajiLayout.Qwerty,
            };
            var f = new Front(settings);
            try
            {
                f.Type(seed, explicitRelease);
                // Exercise normal, partial, candidate and mode commits.
                f.Tap(tail % 2 == 0 ? VirtualKeys.Space : VirtualKeys.F10, explicitRelease);
                switch (tail)
                {
                    case 0: f.Tap(VirtualKeys.Return, explicitRelease, shift: true); break;
                    case 1: f.Type("gasuki", explicitRelease); break;
                    case 2: if (f.View is { Candidates.Count: > 0 }) f.Send(new ImeEvent.CandidateClicked(0) { CommitThroughClause = true }); break;
                    case 3: f.Send(new ImeEvent.AlphanumericModeSelected()); f.Type("ka", explicitRelease); f.Wait(); f.Tap(VirtualKeys.Return, explicitRelease); break;
                    case 4: f.Down(VirtualKeys.Convert, explicitRelease); f.Down('W', explicitRelease); if (explicitRelease) { f.Up('W'); f.Up(VirtualKeys.Convert); } break;
                    case 5: f.Down('K', explicitRelease); f.Down('A', explicitRelease); if (explicitRelease) { f.Up('A'); f.Up('K'); } break;
                    case 6: f.Tap(VirtualKeys.NonConvert, explicitRelease); f.Tap(VirtualKeys.Convert, explicitRelease); break;
                    case 7: f.Send(new ImeEvent.KeyPressed(new ImeKey { Ch = 0x1F600 })); break;
                }
                f.Send(new ImeEvent.CommitRequested());
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"profile={profile} live={live} release={explicitRelease} keep={keep} seed={seed} tail={tail}: {ex.Message}", ex);
            }
            cases++; events += f.Events; commits += f.Commits; carets += f.Carets; deletes += f.Deletes;
            batches += f.Batches; hazards += f.Hazardous;
        }
        Console.WriteLine($"batch reachability: cases={cases} events={events} edits={commits} caret={carets} deletes={deletes} multi={batches} caretThenDelete={hazards}");
        Assert.Equal(4096, cases);
        Assert.True(carets > 0 && commits > 0, "positive controls must reach actual commits and caret movement");
        // Do not fail merely because a batch exists; the raw instrumented
        // response and concrete sequential suffix checks decide safety.
        Assert.Equal(0L, hazards);
    }
}
