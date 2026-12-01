// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Meltype Contributors
using Meltype.Composition;
using Meltype.Config;
using Meltype.Ime;
using Meltype.Input;

namespace Meltype.Tests;

internal static class FormalAuditDeletionRepairTests
{
    [Test]
    public static void ReplayModelCandidates()
    {
        string path = Environment.GetEnvironmentVariable("AUDIT_DELETE_CANDIDATES")
            ?? throw new InvalidOperationException("missing Lean candidates");
        bool repaired = Environment.GetEnvironmentVariable("AUDIT_DELETE_PHASE") == "repaired";
        int rows = 0, exact = 0, mismatch = 0, under = 0, over = 0;
        var families = new HashSet<string>();
        foreach (var line in File.ReadLines(path))
        {
            if (line.Length == 0) continue;
            var p = line.Split('\t');
            Assert.Equal(8, p.Length);
            rows++;
            foreach (bool auto in new[] { false, true })
            {
                var env = TestSupport.Env(CompositionTests.Detector, new Settings { AutoDetection = auto });
                var s = CompositionText.OfLetters(p[0]) with { Mode = DisplayMode.Hiragana };
                s = CompositionText.RemoveLast(s, env) with { Mode = DisplayMode.Auto };
                foreach (char c in p[1]) s = CompositionText.Append(s, c);
                var r = CompositionText.Read(s, env);
                var segments = CompositionText.Segments(r, env);
                if (s.TypedRaw != p[3] || r.Pending.Length != 0 ||
                    string.Join("|", r.Units.Select(u => u.Raw + ":" + u.Kana)) != p[2] ||
                    segments.Count != 1 || segments[0].IsEnglish || segments[0].Raw != p[3])
                    continue;
                exact++;
                families.Add(p[0]);
                if (int.Parse(p[4]) < int.Parse(p[5])) under++;
                else over++;
                var actual = CompositionText.RemoveLast(s, env).TypedRaw;
                var expected = repaired ? p[7] : p[6];
                if (actual != expected)
                {
                    mismatch++;
                    Console.WriteLine($"REPAIR_DIFF {p[0]}+BS+{p[1]}+BS auto={auto} expected={expected} actual={actual}");
                }
                if (exact <= 16)
                    Console.WriteLine($"REPAIR_WITNESS {p[0]}+BS+{p[1]}+BS auto={auto} units={p[2]} oldWidth={p[4]} specWidth={p[5]} afterRaw={actual}");
            }
        }
        Console.WriteLine($"repair bridge: phase={repaired} rows={rows} exact={exact} under={under} over={over} mismatches={mismatch} seedFamilies={string.Join(",", families.Order())}");
        Assert.True(rows > 0 && exact > 0 && under > 0 && over > 0, "Both under- and over-deletion must have matching Core antecedents");
        Assert.Equal(0, mismatch);
    }

    [Test]
    public static void PublicRepairWitnesses()
    {
        bool repaired = Environment.GetEnvironmentVariable("AUDIT_DELETE_PHASE") == "repaired";
        int cases = 0, wrong = 0;
        foreach (bool live in new[] { false, true })
        foreach (bool auto in new[] { false, true })
        foreach (var (seed, suffix, wanted) in new[] {
            ("nka", "na", "ん"), ("nka", "ni", "ん"), ("nka", "nu", "ん"),
            ("nka", "ne", "ん"), ("nka", "no", "ん"), ("nka", "a", "ん"),
            ("nka", "ya", "ん"), ("kka", "a", "っ"), ("matcha", "a", "まっ")
        })
        {
            var settings = new Settings { LiveConversion = live, AutoDetection = auto,
                LearningEnabled = false, PredictiveCandidates = false, AutoCorrectAfterCommit = false };
            var s = new TestSession(() => settings, timeMs: () => 1000L);
            SessionResult Send(int vk, int ch = 0) =>
                s.Send(new ImeEvent.KeyPressed(new ImeKey { Vk = vk, Ch = ch }), "", "");
            SessionResult? r = null;
            foreach (char c in seed) r = Send(char.ToUpperInvariant(c), c);
            r = Send(VirtualKeys.Back);
            string kept = r.View?.Text ?? "";
            foreach (char c in suffix) r = Send(char.ToUpperInvariant(c), c);
            string before = r.View?.Text ?? "";
            r = Send(VirtualKeys.Back);
            string after = r.View?.Text ?? "";
            // Only assert when the public display actually took the intended
            // Japanese path. Direct Core antecedents are checked above.
            bool applies = kept == wanted && before.StartsWith(wanted, StringComparison.Ordinal)
                && before != wanted && before.All(c => c >= 'ぁ' && c <= 'ゖ');
            if (applies)
            {
                cases++;
                if (after != wanted || r.Commits.Count != 0) wrong++;
            }
            Console.WriteLine($"PUBLIC_REPAIR phase={repaired} live={live} auto={auto} {seed}+BS+{suffix}+BS kept={kept} before={before} after={after} expected={wanted} applies={applies}");
        }
        Console.WriteLine($"public repair: phase={repaired} applicable={cases} wrong={wrong}");
        Assert.True(cases >= 20, "Public traces must exercise the Japanese display path");
        if (repaired) Assert.Equal(0, wrong);
        else Assert.True(wrong > 0, "Baseline must reproduce at least one failure");
    }
}
