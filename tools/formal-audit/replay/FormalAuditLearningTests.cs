// SPDX-License-Identifier: GPL-3.0-or-later
using Meltype.Composition;
using Meltype.Config;
using Meltype.Detection;
using Meltype.Dictionary;
using Meltype.Ime;
using Meltype.Learning;
namespace Meltype.Tests;

internal static class FormalAuditLearningTests
{
    private sealed class Fixture
    {
        public readonly ConversionHistory History = new(null);
        public readonly PhraseHistory Phrases = new(null);
        public readonly LanguageMemory Languages = new(null);
        public readonly TestSession Session;
        public Fixture()
        {
            Session = new TestSession(() => new Settings { LiveConversion = false, LearningEnabled = true, PredictiveCandidates = true },
                services: new CompositionServices { History = History, Candidates = CandidateDictionary.Load(null),
                    Languages = Languages, Predictor = new Predictor(Phrases, null, null) },
                timeMs: () => 1000L);
        }
        // Compare semantic records, not wall-clock timestamps.
        public string Snapshot() => System.Text.Json.JsonSerializer.Serialize(new
        {
            conversions = History.Entries().Select(e => (e.Reading, e.Text)).OrderBy(e => e.Reading).Select(e => new { e.Reading, e.Text }).ToArray(),
            phrases = Phrases.Entries().OrderBy(e => e.Reading).ThenBy(e => e.Text).Select(e => new { e.Reading, e.Text }).ToArray(),
            languages = Languages.Entries().OrderBy(e => e.Word).ThenBy(e => e.Key).Select(e => new { e.Word, e.English, e.Count, e.Active, e.Key, e.Context }).ToArray()
        });
    }

    // Same deterministic candidate choice as SessionFacadeTests.PrivateField_RemembersNothing.
    private static void Choose(Fixture f)
    {
        var view = SessionFacadeTests.Type(f.Session, "hashiwo ")[^1].View!;
        var index = view.Candidates.ToList().IndexOf("箸を");
        Assert.True(index > 0, "fixture must expose a non-default candidate");
        for (int i = 0; i < index; i++) SessionFacadeTests.Type(f.Session, " ");
    }
    private static void Commit(Fixture f)
    {
        Assert.Equal("箸を", SessionFacadeTests.Type(f.Session, "\n")[^1].Commits.Single().Text);
    }

    [Test]
    public static void PublicChoicePositiveControl()
    {
        var f = new Fixture();
        Choose(f);
        Commit(f);
        Assert.Equal("箸を", f.History.Get("はしを"));
        Assert.True(f.Phrases.Entries().Any(e => e.Text == "箸を"), "phrase learning control did not activate");
    }

    [Test]
    public static void PrivateChoiceDoesNotChangeLearning()
    {
        var f = new Fixture();
        var initial = f.Snapshot();
        f.Session.Private = true;
        Choose(f);
        Commit(f);
        Assert.Equal(initial, f.Snapshot(), "private choice changed learning");
    }

    [Test]
    public static void PrivateChoiceStaysProtectedAcrossTraitChange()
    {
        var f = new Fixture();
        var initial = f.Snapshot();
        f.Session.Private = true;
        Choose(f);
        // A synthetic frontend reuses the same session ID and changes field metadata.
        // This checks the documented sticky privacy of the ongoing composition.
        f.Session.Private = false;
        Commit(f);
        Assert.Equal(initial, f.Snapshot(), "private composition changed learning");
        Choose(f);
        Commit(f);
        Assert.Equal("箸を", f.History.Get("はしを"), "next public composition must learn normally");
    }

    [Test]
    public static void PairedPrivateInputsHaveEqualLearningObservations()
    {
        var a = new Fixture();
        var b = new Fixture();
        a.Session.Private = b.Session.Private = true;
        Choose(a);
        Commit(a);
        // Different synthetic content, same private trait; verify both commits are real.
        var result = SessionFacadeTests.Type(b.Session, "nihongo \n")[^1];
        Assert.True(result.Commits.Count > 0, "second private input did not commit");
        Assert.Equal(a.Snapshot(), b.Snapshot(), "private input content influenced learning records");
        a.Session.Private = b.Session.Private = false;
        // A common public suffix must still have the same observable learning effect.
        Choose(a); Commit(a);
        Choose(b); Commit(b);
        Assert.Equal(a.Snapshot(), b.Snapshot(), "private input influenced later public learning");
        Assert.Equal("箸を", a.History.Get("はしを"));
    }
}
