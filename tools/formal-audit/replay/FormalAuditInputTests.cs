// SPDX-License-Identifier: GPL-3.0-or-later
using Meltype.Composition;
using Meltype.Config;
using Meltype.Ime;
using Meltype.Input;
namespace Meltype.Tests;

internal static class FormalAuditInputTests
{
    private const string Prefix = "既存の前文。\n";
    private const string Suffix = "\n既存の後文。";
    private static readonly string[] Words = ["nihongo", "kyou", "hashiwo", "kakunin", "hello", "make", "api", "2026", "ka", "n", "k", "a", "ni", "desu", ".", ",", "-", "1", "2", "docs/"];
    private static readonly int[] Special = [VirtualKeys.Space, VirtualKeys.Space, VirtualKeys.Return, VirtualKeys.Escape,
        VirtualKeys.Back, VirtualKeys.Tab, VirtualKeys.Left, VirtualKeys.Right, VirtualKeys.Up, VirtualKeys.Down,
        VirtualKeys.F6, VirtualKeys.F7, VirtualKeys.F8, VirtualKeys.F9, VirtualKeys.F10, 0x2E];

    private sealed class Field
    {
        private readonly string protectedBefore;
        private readonly string protectedAfter;
        public string Before;
        public string After;
        public CompositionView? View;
        public readonly TestSession Session;
        public int Events;
        public bool Trace;
        public Field(bool live, bool manual, bool emptyDocument = false)
        {
            protectedBefore = emptyDocument ? "" : Prefix;
            protectedAfter = emptyDocument ? "" : Suffix;
            Before = protectedBefore;
            After = protectedAfter;
            Session = new TestSession(() => new Settings
            {
                LiveConversion = live, AutoDetection = !manual, LearningEnabled = false,
                PredictiveCandidates = false, AutoCorrectAfterCommit = false, CursorIntoBrackets = false
            }, timeMs: () => 1000L);
            Send(new ImeEvent.JapaneseModeSelected());
        }
        private static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }

        // Emulate a text field, not an IME preedit buffer. UTF-16 offsets follow TextEdit.
        public SessionResult Send(ImeEvent e)
        {
            Events++;
            var r = Session.Send(e, Before, After);
            foreach (var edit in r.Commits)
            {
                Check(edit.DeleteBefore >= 0 && edit.DeleteBefore <= Before.Length, "invalid deletion length");
                if (edit.DeleteBefore > 0)
                    Check(edit.Expect is not null && edit.Expect.Length == edit.DeleteBefore &&
                        Before.EndsWith(edit.Expect, StringComparison.Ordinal), "unverified surrounding-text deletion");
                Before = Before[..^edit.DeleteBefore] + edit.Text;
                Check(edit.CaretBack >= 0 && edit.CaretBack <= Before.Length, "invalid caret movement");
                if (edit.CaretBack > 0)
                {
                    After = Before[^edit.CaretBack..] + After;
                    Before = Before[..^edit.CaretBack];
                }
            }
            if (Trace) Console.WriteLine($"EVENT {e.GetType().Name}: before={System.Text.Json.JsonSerializer.Serialize(Before)} after={System.Text.Json.JsonSerializer.Serialize(After)} result={r.ToJson()}");
            View = r.View;
            if (View is { } v)
            {
                Check(v.CaretBack >= 0 && v.CaretBack <= v.Text.Length, "preedit caret outside displayed text");
                Check(v.SelectedIndex >= -1 && v.SelectedIndex < v.Candidates.Count, "candidate index outside list");
                if (v.Clauses is { Count: > 0 } clauses)
                    Check(v.SelectedClause >= -1 && v.SelectedClause < clauses.Count, "clause index outside list");
            }
            Preserve();
            return r;
        }
        private void Preserve()
        {
            Check(Before.StartsWith(protectedBefore, StringComparison.Ordinal), "existing prefix modified: " + Before);
            Check(After.EndsWith(protectedAfter, StringComparison.Ordinal), "existing suffix modified: " + After);
        }

        public void Key(int vk, char ch = '\0')
        {
            // Avoid deliberate deletion/navigation into the protected neighboring paragraphs.
            if (View is null && ((vk == VirtualKeys.Back || vk == VirtualKeys.Left) && Before == protectedBefore ||
                (vk == 0x2E || vk == VirtualKeys.Right) && After == protectedAfter)) return;
            var r = Send(new ImeEvent.KeyPressed(new ImeKey { Vk = vk, Ch = ch }));
            if (!r.Consumed)
            {
                if (vk == VirtualKeys.Back && Before.Length > protectedBefore.Length) Before = Before[..^1];
                else if (vk == 0x2E && After.Length > protectedAfter.Length) After = After[1..];
                else if (vk == VirtualKeys.Left && Before.Length > protectedBefore.Length)
                { After = Before[^1..] + After; Before = Before[..^1]; }
                else if (vk == VirtualKeys.Right && After.Length > protectedAfter.Length)
                { Before += After[..1]; After = After[1..]; }
                else if (vk == VirtualKeys.Return) Before += "\n";
                else if (vk == VirtualKeys.Space) Before += " ";
                else if (vk == VirtualKeys.Tab) Before += "\t";
                else if (ch != 0) Before += ch;
                Preserve();
                Send(new ImeEvent.CaretMoved(new ImeCaret { Moved = true, PassedKey = vk }));
            }
        }

        public void Type(string text)
        {
            foreach (char c in text)
            {
                int vk = c switch { '.' => VirtualKeys.OemPeriod, ',' => VirtualKeys.OemComma,
                    '-' => VirtualKeys.OemMinus, '/' => 0xBF, _ => char.ToUpperInvariant(c) };
                Key(vk, c);
            }
        }

        public void Finish(bool byApp)
        {
            var expected = View?.Text;
            var before = Before;
            var after = After;
            // IBus-like path: the OS installs the displayed preedit, then reports that it committed.
            if (byApp && expected is not null) Before += expected;
            var r = Send(byApp ? new ImeEvent.CommittedByApp(new ImeCaret()) : new ImeEvent.CommitRequested());
            if (byApp)
                Check(r.Commits.Count == 0, "OS commit acknowledgement emitted additional text");
            else if (expected is not null && r.Commits.All(e => e.DeleteBefore == 0 && e.CaretBack == 0))
                Check(Before == before + expected && After == after,
                    $"display/commit mismatch: displayed={expected}; committed={string.Concat(r.Commits.Select(e => e.Text))}");
            Check(View is null, "commit left a preedit");
            var repeated = Send(new ImeEvent.CommitRequested());
            Check(repeated.Commits.Count == 0 && repeated.View is null, "second commit resurrected text");
        }

        public string Shape() =>
            $"{Session.State.ImeOpen}:{Session.State.LanguageMode}:{View is not null}:{View?.Converting}:{Math.Min(View?.Candidates.Count ?? 0, 3)}:{Math.Min(View?.Clauses?.Count ?? 0, 3)}:{View?.CaretBack > 0}:{Before.Length > protectedBefore.Length}:{After.Length > protectedAfter.Length}";
    }

    private static void Apply(Field f, int op)
    {
        if (op < Words.Length) f.Type(Words[op]);
        else if (op < Words.Length + Special.Length)
        {
            var vk = Special[op - Words.Length];
            // Candidate navigation is modeled; app-level Up/Down line navigation is not.
            if (f.View is not null || vk != VirtualKeys.Up && vk != VirtualKeys.Down) f.Key(vk);
        }
        else switch (op - Words.Length - Special.Length)
        {
            case 0: f.Send(new ImeEvent.ModeToggleRequested()); break;
            case 1: f.Send(new ImeEvent.JapaneseModeSelected()); break;
            case 2: f.Send(new ImeEvent.AlphanumericModeSelected()); break;
            case 3: f.Finish(false); break;
            case 4: if (f.View is not null) f.Finish(true); break;
            case 5:
                f.Finish(false);
                f.Send(new ImeEvent.CaretMoved(new ImeCaret { FocusLeft = true }));
                f.Send(new ImeEvent.CaretMoved(new ImeCaret { FocusEntered = true }));
                break;
            case 6: if (f.View is { Candidates.Count: > 0 } v) f.Send(new ImeEvent.CandidateClicked(v.Candidates.Count - 1)); break;
            case 7: f.Send(new ImeEvent.ConversionFinished()); break;
        }
    }
    private static int Alphabet => Words.Length + Special.Length + 8;

    private static string? Replay(IReadOnlyList<int> ops, bool live, bool manual)
    {
        try
        {
            var f = new Field(live, manual);
            foreach (int op in ops) Apply(f, op);
            return null;
        }
        catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
    }

    private static void Explore(bool live, bool manual, int seed)
    {
        const int budget = 2500;
        var random = new Random(seed);
        var seen = new HashSet<string>();
        var corpus = new List<int[]> { Array.Empty<int>() };
        long events = 0;
        for (int i = 0; i < budget; i++)
        {
            var ops = new List<int>();
            var prior = corpus[random.Next(corpus.Count)];
            if (random.Next(4) != 0) ops.AddRange(prior.Take(random.Next(prior.Length + 1)));
            int len = random.Next(8, 33);
            while (ops.Count < len) ops.Add(random.Next(Alphabet));
            if (ops.Count > 0 && random.Next(2) == 0) ops[random.Next(ops.Count)] = random.Next(Alphabet);
            var f = new Field(live, manual);
            var executed = new List<int>();
            try
            {
                foreach (var op in ops)
                {
                    executed.Add(op);
                    Apply(f, op);
                    if (seen.Add(f.Shape()) && corpus.Count < 1000) corpus.Add(executed.ToArray());
                }
            }
            catch (Exception ex)
            {
                // Retain the same exception message prefix so a different failure is not substituted.
                var target = ex.GetType().Name + ": " + ex.Message;
                var family = target.Split(':', 3)[0] + ":" + target.Split(':', 3)[1];
                var minimal = executed.ToList();
                for (int k = 0; k < minimal.Count;)
                {
                    var reduced = minimal.Where((_, n) => n != k).ToList();
                    if (Replay(reduced, live, manual) is { } error && error.StartsWith(family, StringComparison.Ordinal))
                    { minimal = reduced; k = 0; }
                    else k++;
                }
                Console.WriteLine($"formal input: completed={i}, events~={events + f.Events}, shapes={seen.Count}, seed={seed}");
                Assert.True(false, $"live={live} manual={manual}; sequence={i}; replay={string.Join(",", minimal)}; {Replay(minimal, live, manual)}");
            }
            events += f.Events;
        }
        Console.WriteLine($"formal input: completed={budget}, events={events}, shapes={seen.Count}, corpus={corpus.Count}, seed={seed}");
    }

    [Test]
    public static void DiagnoseN()
    {
        foreach (var (live, manual, ops) in new (bool, bool, int[])[]
        {
            (false, false, [19,26,9,41]), (true,false,[14,16,12,21,9,39]),
            (true,true,[10,41,9,41]), (false,false,[9])
        })
        {
            Console.WriteLine($"CASE live={live} manual={manual} ops={string.Join(",",ops)}");
            var f = new Field(live,manual) { Trace = true };
            try
            {
                foreach (var op in ops) { Console.WriteLine($"OP {op}"); Apply(f,op); }
                if (f.View is not null) f.Finish(false);
                Console.WriteLine("RESULT MATCH");
            }
            catch (Exception ex) { Console.WriteLine("RESULT " + ex.Message); }
        }
    }

    [Test]
    public static void NFixRegressions()
    {
        var variant = Environment.GetEnvironmentVariable("AUDIT_N_VARIANT") ?? "shared";
        foreach (var (live, manual, ops) in new (bool, bool, int[])[]
        {
            (false, false, [19,26,9,41]), (true,false,[14,16,12,21,9,39]),
            (true,true,[10,41,9,41])
        })
        {
            var f = new Field(live, manual);
            foreach (var op in ops.Take(ops.Length-1)) Apply(f, op);
            var expected = variant is "narrow" or "remove" ? "ん" : "n";
            Assert.Equal(expected, f.View?.Text, $"variant={variant}, ops={string.Join(",",ops)}");
            Apply(f, ops[^1]);
            Console.WriteLine($"N regression: {string.Join(",",ops)} -> {expected}, match");
        }
    }

    [Test]
    public static void NFixPriorBehavior()
    {
        foreach (bool live in new[] { false, true })
        {
            foreach (var (prefix, raw, expected) in new (string, string, string)[]
            { ("hello ", "mata", "mata"), ("", "mine", "みね"), ("", "n", "ん") })
            {
                var f = new Field(live, false);
                f.Before += prefix;
                f.Type(raw);
                Console.WriteLine($"prior case: live={live} prefix={prefix} raw={raw} shown={f.View?.Text}");
                Assert.Equal(expected, f.View?.Text);
                f.Finish(false);
            }
            foreach (var (vk, expected) in new[] { (VirtualKeys.F6, "ん"), (VirtualKeys.F10, "n") })
            {
                var f = new Field(live, false);
                f.Before += "hello ";
                f.Type("n");
                f.Key(vk);
                Assert.Equal(expected, f.View?.Text);
                f.Finish(false);
            }
        }
    }

    // Observational comparison: each case has a fresh host, and a failed historical
    // expectation never prevents later observations. Same test in baseline and both candidates.
    [Test]
    public static void CompareHistoricalBehavior()
    {
        var errors = new List<string>();
        foreach (bool live in new[] { false, true })
        foreach (bool empty in new[] { false, true })
        foreach (var (label, context, raw, form) in new (string, string, string, int)[]
        {
            ("127-field-mata", "field", "mata", 0),
            ("127-typed-mata", "typed", "mata", 0),
            ("127-typed-kore", "typed", "kore", 0),
            ("127-typed-tama", "typed", "tama", 0),
            ("mine-alone", "none", "mine", 0),
            ("n-alone", "none", "n", 0),
            ("n-after-hello", "typed", "n", 0),
            ("n-F6", "typed", "n", VirtualKeys.F6),
            ("n-F10", "typed", "n", VirtualKeys.F10),
            ("n-field-F6", "field", "n", VirtualKeys.F6),
            ("n-field-F10", "field", "n", VirtualKeys.F10)
        })
        foreach (var finish in new[] { "enter", "request" })
        {
            var id = $"{label}/live={live}/empty={empty}/{finish}";
            try
            {
                var f = new Field(live, false, empty);
                if (context == "field") f.Before += "hello ";
                else if (context == "typed")
                {
                    f.Type("hello");
                    f.Key(VirtualKeys.Space, ' ');
                }
                var prefix = f.Before;
                var prefixView = f.View?.Text;
                f.Type(raw);
                if (form != 0) f.Key(form);
                var before = f.Before;
                var shown = f.View?.Text;
                var shownTyped = f.View?.Typed;
                var beforeAfter = f.After;
                if (finish == "enter") f.Key(VirtualKeys.Return);
                else f.Send(new ImeEvent.CommitRequested());
                var added = f.Before.StartsWith(before, StringComparison.Ordinal) ? f.Before[before.Length..] : null;
                var record = new { id, prefix, prefixView, before, shown, shownTyped, added, finalBefore = f.Before, finalAfter = f.After, remaining = f.View?.Text,
                    matches = shown is not null && added == shown && beforeAfter == f.After };
                Console.WriteLine("COMPARE " + System.Text.Json.JsonSerializer.Serialize(record));
            }
            catch (Exception ex)
            {
                errors.Add(id + ": " + ex.Message);
                Console.WriteLine("COMPARE_ERROR " + id + ": " + ex.Message);
            }
        }
        Assert.True(errors.Count == 0, string.Join("; ", errors));
    }

    // Target the removed rule: type after an actually committed English word.
    // Observe every case, including complete words, unfinished prefixes and n-ending strings.
    [Test]
    public static void EnglishContextProbe()
    {
        var words = Enumerable.Range('a', 26).Select(c => ((char)c).ToString())
            .Concat(Enumerable.Range('a', 26).Select(c => ((char)c).ToString() + "n"))
            .Concat(new[] { "nnn", "kan", "shin", "pen", "pan", "ten", "tan", "bin", "fun", "man", "run", "in", "on", "an",
                "mine", "mata", "kore", "tama", "hana", "tomo", "matador", "insta", "instal", "amazon", "amaz", "mala", "mits",
                "bookoff", "sushi", "sushiga", "matane", "python", "docs", "konn", "nihon", "shinbun", "hello", "testsur",
                "N", "KN", "Kan", "n'", "anb", "api", "issue", "koreha", "zen", "zenzai", "n2", "nnn" })
            .Distinct(StringComparer.Ordinal).ToArray();
        foreach (bool live in new[] { false, true })
        foreach (string context in new[] { "hello", "GitHub" })
        foreach (string raw in words)
        {
            var f = new Field(live, false, true);
            f.Type(context);
            f.Key(VirtualKeys.Space, ' ');
            var prefix = f.Before;
            f.Type(raw);
            var before = f.Before;
            var shown = f.View?.Text;
            var r = f.Send(new ImeEvent.CommitRequested());
            var added = f.Before.StartsWith(before, StringComparison.Ordinal) ? f.Before[before.Length..] : null;
            Console.WriteLine("PROBE " + System.Text.Json.JsonSerializer.Serialize(new { live, context, raw, prefix, before, shown, added, final = f.Before, remaining = f.View?.Text }));
        }
        Console.WriteLine($"probe count: {words.Length * 4}");
    }

    [Test] public static void OrdinaryAutoInput() => Explore(false, false, 20261201);
    [Test] public static void OrdinaryLiveInput() => Explore(true, false, 20261202);
    [Test] public static void OrdinaryManualInput() => Explore(false, true, 20261203);
    [Test] public static void OrdinaryManualLiveInput() => Explore(true, true, 20261204);
}
