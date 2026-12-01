// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Meltype Contributors
using Meltype.Composition;
using Meltype.Config;
using Meltype.Ime;
using Meltype.Input;

namespace Meltype.Tests;

internal static class FormalAuditDeletionWitnessTests
{
    [Test]
    public static void ReplayFormalWitnesses()
    {
        int cases = 0, exact = 0, different = 0;
        // The Lean theorem predicts divergence only if the final auto
        // segment is Japanese and starts at zero. Check that precondition.
        foreach (bool auto in new[] { false, true })
        foreach (var suffix in new[] { "na", "ni", "nu", "ne", "no" })
        {
            var env = TestSupport.Env(CompositionTests.Detector, new Settings { AutoDetection = auto });
            var s = CompositionText.OfLetters("nka");
            string first = CompositionText.Display(CompositionText.Read(s, env), env, false);
            s = CompositionText.RemoveLast(s, env);
            string retained = CompositionText.Display(CompositionText.Read(s, env), env, false);
            foreach (char c in suffix) s = CompositionText.Append(s, c);
            var read = CompositionText.Read(s, env);
            var segments = CompositionText.Segments(read, env);
            string before = CompositionText.Display(read, env, false);
            bool precondition = s.Keys.Count == 3 && s.Keys[0] is TypedKey.Kept { Value: "ん" } &&
                read.Units.Count == 2 && read.Units[0].Raw == "n" && read.Units[1].Raw == suffix &&
                read.Pending.Length == 0 && segments.Count == 1 && !segments[0].IsEnglish &&
                segments[0].Raw == "n" + suffix;
            var result = CompositionText.RemoveLast(s, env);
            string after = CompositionText.Display(CompositionText.Read(result, env), env, false);
            var kanaControl = CompositionText.RemoveLast(s with { Mode = DisplayMode.Hiragana }, env);
            if (precondition)
            {
                exact++;
                if (result.TypedRaw != kanaControl.TypedRaw) different++;
            }
            Console.WriteLine($"FORMAL_WITNESS auto={auto} suffix={suffix} first={first} retained={retained} raw={s.TypedRaw} units={string.Join("|",read.Units.Select(u => u.Raw + ":" + u.Kana))} segments={string.Join("|",segments.Select(x => (x.IsEnglish ? "E:" : "J:") + x.Raw + ":" + x.Kana))} before={before} after={after} afterRaw={result.TypedRaw} kanaControlRaw={kanaControl.TypedRaw} precondition={precondition}");
            cases++;
        }
        Console.WriteLine($"formal witness replay: cases={cases} precondition={exact} different={different}");
        Assert.Equal(10, cases);
    }

    [Test]
    public static void PublicWitnessTrace()
    {
        foreach (bool live in new[] { false, true })
        foreach (bool auto in new[] { false, true })
        foreach (var suffix in new[] { "na", "ni", "nu", "ne", "no" })
        {
            var s = new TestSession(() => new Settings { LiveConversion = live, AutoDetection = auto,
                LearningEnabled = false, PredictiveCandidates = false, AutoCorrectAfterCommit = false },
                timeMs: () => 1000L);
            SessionResult Send(int vk, int ch = 0) =>
                s.Send(new ImeEvent.KeyPressed(new ImeKey { Vk = vk, Ch = ch }), "", "");
            SessionResult? r = null;
            foreach (char c in "nka") r = Send(char.ToUpperInvariant(c), c);
            string first = r?.View?.Text ?? "(empty)";
            r = Send(VirtualKeys.Back);
            string kept = r.View?.Text ?? "(empty)";
            foreach (char c in suffix) r = Send(char.ToUpperInvariant(c), c);
            string before = r.View?.Text ?? "(empty)";
            r = Send(VirtualKeys.Back);
            Console.WriteLine($"PUBLIC_FORMAL_WITNESS live={live} auto={auto} suffix={suffix} first={first} kept={kept} before={before} after={r.View?.Text ?? "(empty)"} typed={r.View?.Typed ?? "(none)"} commits={r.Commits.Count}");
        }
    }
}
