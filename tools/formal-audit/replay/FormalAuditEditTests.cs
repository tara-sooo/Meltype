// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Meltype Contributors
using Meltype.Composition;
using Meltype.Config;
using Meltype.Dictionary;
using Meltype.Ime;
using Meltype.Input;

namespace Meltype.Tests;

internal static class FormalAuditEditTests
{
    // The frontend reports actual surrounding text (or no/limited text), not
    // composition text. The sentinels are outside the region the user edits.
    private sealed class Front : IImeEnvironment
    {
        const string Left = "既存文章🧪の先頭。\n";
        const string Right = "\n末尾の既存文章🔒。";
        readonly ImeHost host;
        public InputMode? InputMethod => null;
        public SnippetStore Snippets { get; } = new(null);
        public string? ClipboardText => null;
        public string? OtherTipVersion => null;
        public string Before = Left + "I love ", After = Right;
        public CompositionView? View;
        public bool CanRemove = true;
        public int ReadMode; // full, unreadable, four UTF-16 units (scalar-aligned)
        public int Rewrites, Events, Hidden, Restricted, BracketMoves, MultiEditBatches, CaretThenEditBatches;
        public Front(bool live)
        {
            var parts = new SessionParts(CompositionTests.Detector, new CompositionTests.FakeConverter(), new CompositionServices())
            { TimeMs = () => 1000L };
            host = new ImeHost(this, parts, () => new Settings
            {
                LiveConversion = live, AutoCorrectAfterCommit = true, CursorIntoBrackets = true,
                LearningEnabled = false, PredictiveCandidates = false,
            });
            Send(new ImeEvent.JapaneseModeSelected());
        }
        static bool Boundary(string s, int i) => i >= 0 && i <= s.Length &&
            (i == 0 || i == s.Length || !(char.IsHighSurrogate(s[i-1]) && char.IsLowSurrogate(s[i])));
        static void Require(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
        void Protect() => Require(Before.StartsWith(Left, StringComparison.Ordinal) &&
            After.EndsWith(Right, StringComparison.Ordinal), "protected-document-region");
        public SessionResult Send(ImeEvent e)
        {
            Events++;
            int start = Math.Max(0, Before.Length - 4);
            if (!Boundary(Before, start)) start++;
            string? reported = ReadMode switch { 1 => null, 2 => Before[start..], _ => Before };
            if (reported is null) Hidden++;
            if (!CanRemove) Restricted++;
            var r = host.Handle(e with
            {
                Instance = "edit",
                Field = new ImeField { Before = reported, After = ReadMode == 1 ? null : After,
                    CanRemove = CanRemove, Composing = View is not null },
            }).Result;
            if (r.Commits.Count > 1) MultiEditBatches++;
            if (r.Commits.Take(Math.Max(0, r.Commits.Count - 1)).Any(x => x.CaretBack > 0)) CaretThenEditBatches++;
            foreach (var edit in r.Commits)
            {
                Require(edit.DeleteBefore >= 0 && edit.DeleteBefore <= Before.Length - Left.Length,
                    "delete-outside-editable-region");
                if (edit.DeleteBefore > 0)
                {
                    Rewrites++;
                    Require(CanRemove, "delete-without-capability");
                    Require(reported is not null && edit.Expect is not null && edit.Expect.Length == edit.DeleteBefore &&
                        reported.EndsWith(edit.Expect, StringComparison.Ordinal), "delete-without-reported-match");
                    Require(Before.EndsWith(edit.Expect!, StringComparison.Ordinal), "delete-without-actual-match");
                    Require(Boundary(Before, Before.Length - edit.DeleteBefore), "delete-splits-surrogate");
                }
                Require(Boundary(edit.Text, edit.Text.Length - edit.CaretBack), "invalid-insert-caret");
                Before = Before[..^edit.DeleteBefore] + edit.Text;
                if (reported is not null) reported = reported[..^edit.DeleteBefore] + edit.Text;
                if (edit.CaretBack > 0)
                {
                    BracketMoves++;
                    After = Before[^edit.CaretBack..] + After;
                    Before = Before[..^edit.CaretBack];
                    if (reported is not null) reported = reported[..^edit.CaretBack];
                }
                Protect();
            }
            View = r.View;
            if (View is { } v) Require(Boundary(v.Text, v.Text.Length - v.CaretBack), "invalid-preedit-caret");
            if (e is ImeEvent.CommittedByApp) Require(r.Commits.Count == 0, "duplicate-external-commit");
            Protect();
            return r;
        }
        public void Key(int vk, char c = '\0', bool shift = false)
        {
            // Skip a deliberate user edit of a protected sentinel. Core edits are
            // still checked even on keys that the app would otherwise handle.
            var r = Send(new ImeEvent.KeyPressed(new ImeKey { Vk = vk, Ch = c, Shift = shift }));
            if (r.Consumed) return;
            if (View is not null) return; // unsupported app action while preedit remains
            bool moved = false;
            int back = Before.Length > Left.Length && char.IsLowSurrogate(Before[^1]) ? 2 : 1;
            int forward = After.Length > Right.Length && char.IsHighSurrogate(After[0]) ? 2 : 1;
            switch (vk)
            {
                case VirtualKeys.Back:
                    if (Before.Length - Left.Length >= back) { Before = Before[..^back]; moved = true; } break;
                case VirtualKeys.Delete:
                    if (After.Length - Right.Length >= forward) { After = After[forward..]; moved = true; } break;
                case VirtualKeys.Left:
                    if (Before.Length - Left.Length >= back) { After = Before[^back..] + After; Before = Before[..^back]; moved = true; } break;
                case VirtualKeys.Right:
                    if (After.Length - Right.Length >= forward) { Before += After[..forward]; After = After[forward..]; moved = true; } break;
                case VirtualKeys.Return: Before += "\n"; moved = true; break;
                case VirtualKeys.Space: Before += " "; moved = true; break;
                case VirtualKeys.Tab: Before += "\t"; moved = true; break;
                default: if (c != '\0') { Before += c; moved = true; } break;
            }
            Protect();
            if (moved) Send(new ImeEvent.CaretMoved(new ImeCaret { Moved = true, PassedKey = vk }));
        }
        public void Type(string s)
        {
            foreach (var c in s)
                Key(c switch { ' ' => VirtualKeys.Space, '\n' => VirtualKeys.Return, '(' => '9', ')' => '0',
                    '[' => 0xDB, ']' => 0xDD, '.' => VirtualKeys.OemPeriod, ',' => VirtualKeys.OemComma,
                    '-' => VirtualKeys.OemMinus, '/' => VirtualKeys.Oem2, _ => char.ToUpperInvariant(c) },
                    c == '\n' ? '\0' : c, char.IsAsciiLetterUpper(c) || c is '(' or ')');
        }
        public void ExternalCommit()
        {
            if (View is { } v) { Before += v.Text; View = null; }
            Send(new ImeEvent.CommittedByApp(new ImeCaret()));
        }
        public void ExternalInsert()
        {
            if (View is not null) ExternalCommit();
            Before += "外部😀";
            Send(new ImeEvent.CaretMoved(new ImeCaret { Moved = true, PassedKey = 0 }));
        }
    }
    // Enable autocorrection (unlike the previous generic exploration).
    [Test]
    public static void RewriteCapabilityMatrix()
    {
        int cases = 0, positive = 0, restricted = 0, events = 0;
        foreach (bool live in new[] { false, true })
        foreach (int read in new[] { 0, 1, 2 })
        foreach (bool canRemove in new[] { false, true })
        foreach (bool moved in new[] { false, true })
        foreach (var pair in new[] { ("sushi\n", "gasuki\n"), ("i ", "want ") })
        {
            var f = new Front(live);
            f.Type(pair.Item1);
            if (moved) f.ExternalInsert();
            f.ReadMode = read; f.CanRemove = canRemove;
            int before = f.Rewrites;
            f.Type(pair.Item2);
            f.Send(new ImeEvent.CommitRequested());
            int delta = f.Rewrites - before;
            if (read == 0 && canRemove && !moved) positive += delta;
            if (!canRemove || read == 1) { restricted++; if (delta != 0) throw new InvalidOperationException("restricted-rewrite"); }
            cases++; events += f.Events;
        }
        Console.WriteLine($"edit matrix: cases={cases}, positive rewrites={positive}, restricted cases={restricted}, events={events}");
        Assert.True(positive > 0, "positive control did not exercise rewriting");
    }

    // Seed the known real autocorrection paths rather than waiting for random
    // words to reach them. Context varies on the preceding line; keep the
    // local "I love " context used by the upstream sushi/gasuki regression.
    [Test]
    public static void TargetedRewriteExploration()
    {
        int cases = 0, rewrites = 0, positive = 0, blocked = 0, events = 0, multi = 0, caretThenEdit = 0;
        foreach (bool live in new[] { false, true })
        foreach (var pair in new[] { ("sushi\n", "gasuki\n"), ("i ", "want ") })
        foreach (string prefix in new[] { "", "日本語", "English", "😀", "e\u0301", "[]", "123", "既存🧪" })
        foreach (int read in new[] { 0, 1, 2 })
        foreach (bool canRemove in new[] { false, true })
        foreach (int action in new[] { 0, 1, 2, 3 })
        {
            var f = new Front(live);
            // This changes the editable prefix before any input is composed.
            f.Before = f.Before.Insert(f.Before.Length - "I love ".Length, prefix + "\n");
            f.Send(new ImeEvent.CaretMoved(new ImeCaret { Moved = true, PassedKey = 0 }));
            f.Type(pair.Item1);
            if (action == 1) f.Send(new ImeEvent.CaretMoved(new ImeCaret { Moved = true, PassedKey = 0 }));
            if (action == 2) f.ExternalInsert();
            if (action == 3) f.ExternalCommit();
            f.ReadMode = read; f.CanRemove = canRemove;
            int prior = f.Rewrites;
            try
            {
                f.Type(pair.Item2);
                f.Send(new ImeEvent.CommitRequested());
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"targeted rewrite: live={live}, pair={pair}, prefix={prefix}, read={read}, permission={canRemove}, action={action}: {ex.Message}", ex);
            }
            int delta = f.Rewrites - prior;
            if (read == 0 && canRemove && action == 0) positive += delta;
            if (!canRemove || read == 1) { blocked++; Assert.Equal(0, delta); }
            cases++; rewrites += delta; events += f.Events;
            multi += f.MultiEditBatches; caretThenEdit += f.CaretThenEditBatches;
        }
        Console.WriteLine($"targeted rewrite: cases={cases}, rewrites={rewrites}, positive={positive}, blocked={blocked}, events={events}, multiEdit={multi}, caretThenEdit={caretThenEdit}");
        Assert.Equal(768, cases);
        Assert.True(positive > 0, "targeted positive control did not exercise rewriting");
    }

    static readonly string[] Words = ["i", "want", "sushi", "gasuki", "hello", "n", "kan", "kyou", "nihongo", "()", "[]", "docs/", "a", "ni", "desu", "1", ".", ","];
    static void Apply(Front f, int op)
    {
        if (op < Words.Length) { f.Type(Words[op]); return; }
        switch (op - Words.Length)
        {
            case 0: f.Key(VirtualKeys.Space, ' '); break;
            case 1: f.Key(VirtualKeys.Return); break;
            case 2: f.Key(VirtualKeys.Escape); break;
            case 3: f.Key(VirtualKeys.Back); break;
            case 4: f.Key(VirtualKeys.Delete); break;
            case 5: f.Key(VirtualKeys.Left); break;
            case 6: f.Key(VirtualKeys.Right); break;
            case 7: f.Key(VirtualKeys.F6); break;
            case 8: f.Key(VirtualKeys.F10); break;
            case 9: f.Send(new ImeEvent.CommitRequested()); break;
            case 10: f.ExternalCommit(); break;
            case 11: f.ExternalInsert(); break;
            case 12: f.ReadMode = (f.ReadMode + 1) % 3; break;
            case 13: f.CanRemove = !f.CanRemove; break;
            case 14: f.Send(new ImeEvent.ModeToggleRequested()); break;
            case 15: f.Send(new ImeEvent.ConversionFinished()); break;
            case 16: if (f.View is { Candidates.Count: > 0 } v) f.Send(new ImeEvent.CandidateClicked(v.Candidates.Count-1)); break;
            case 17: f.Key(VirtualKeys.Tab); break;
        }
    }
    static (string? Failure, Front Front) Replay(bool live, IReadOnlyList<int> ops)
    {
        var f = new Front(live);
        try { foreach (int op in ops) Apply(f, op); f.Send(new ImeEvent.CommitRequested()); return (null, f); }
        catch (Exception e) { return (e.GetType().Name + ": " + e.Message, f); }
    }
    [Test]
    public static void DocumentEditFuzz()
    {
        const int perMode = 5000;
        long events = 0, rewrites = 0, hidden = 0, restricted = 0, bracketMoves = 0;
        foreach (bool live in new[] { false, true })
        {
            var random = new Random(live ? 20261212 : 20261211);
            for (int seq = 0; seq < perMode; seq++)
            {
                var ops = Enumerable.Range(0, random.Next(8, 41)).Select(_ => random.Next(Words.Length + 18)).ToList();
                var (failure, f) = Replay(live, ops);
                events += f.Events; rewrites += f.Rewrites; hidden += f.Hidden; restricted += f.Restricted; bracketMoves += f.BracketMoves;
                if (failure is null) continue;
                for (int i = 0; i < ops.Count;)
                {
                    var shorter = ops.Where((_, index) => index != i).ToList();
                    if (Replay(live, shorter).Failure == failure) { ops = shorter; i = 0; }
                    else i++;
                }
                throw new InvalidOperationException($"live={live} seq={seq} replay={string.Join(",", ops)} {failure}; events={events}");
            }
        }
        Console.WriteLine($"edit fuzz: sequences={perMode * 2}, events={events}, rewrites={rewrites}, unreadable={hidden}, restricted={restricted}, caretBack={bracketMoves}");
        Assert.True(hidden > 0 && restricted > 0 && bracketMoves > 0, "coverage controls");
    }
}
