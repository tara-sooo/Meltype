// SPDX-License-Identifier: GPL-3.0-or-later
using Meltype.Composition;
using Meltype.Config;
using Meltype.Dictionary;
using Meltype.Engine;
using Meltype.Ime;
using Meltype.Input;

namespace Meltype.Tests;

internal static class FormalAuditSessionTests
{
    private sealed class Front : IImeEnvironment
    {
        private readonly ImeHost host;
        private readonly Dictionary<string, bool> composing = new();
        public InputMode? InputMethod => null;
        public SnippetStore Snippets { get; } = new(null);
        public string? ClipboardText => null;
        public string? OtherTipVersion => null;
        public int Count => host.SessionCount;

        public Front(IKanjiConverter? converter = null, bool late = false)
        {
            var parts = new SessionParts(CompositionTests.Detector,
                converter ?? new CompositionTests.FakeConverter(), new CompositionServices())
            {
                TimeMs = () => 1000L,
                LateResults = () => late,
            };
            host = new ImeHost(this, parts, () => new Settings { LiveConversion = late });
        }

        public ImeOutput Send(string id, ImeEvent e, bool? composingOverride = null)
        {
            var result = host.Handle(e with
            {
                Instance = id,
                Field = new ImeField { Composing = composingOverride ?? composing.GetValueOrDefault(id) }
            });
            if (e.Version == ImeHost.Version)
            {
                if (e is ImeEvent.InstanceDestroyed) composing.Remove(id);
                else composing[id] = result.Result.View is not null;
            }
            return result;
        }

        public ImeOutput Type(string id, string word)
        {
            ImeOutput result = Send(id, new ImeEvent.JapaneseModeSelected());
            foreach (char c in word) result = Send(id, Key(c));
            return result;
        }

        public void Close() { host.CloseAll(); composing.Clear(); }
    }

    private static ImeEvent Key(char c) => new ImeEvent.KeyPressed(new ImeKey
    {
        Vk = c switch { ' ' => VirtualKeys.Space, '\n' => VirtualKeys.Return, '\b' => VirtualKeys.Back,
                         '\u001b' => VirtualKeys.Escape, _ => char.ToUpperInvariant(c) },
        Ch = char.IsControl(c) ? 0 : c
    });

    [Test]
    public static void RealHostCapacityAndInvalidEvent()
    {
        var f = new Front();
        f.Send("stale", new ImeEvent.JapaneseModeSelected(), composingOverride: true);
        Assert.Equal(0, f.Count);
        f.Send("bad", new ImeEvent.JapaneseModeSelected { Version = ImeHost.Version + 1 });
        Assert.Equal(0, f.Count);
        for (int i = 0; i < 16; i++) f.Send("id" + i, new ImeEvent.JapaneseModeSelected());
        Assert.Equal(16, f.Count);
        f.Send("extra", new ImeEvent.JapaneseModeSelected());
        Assert.Equal(16, f.Count);
        f.Send("id0", new ImeEvent.InstanceDestroyed { Version = ImeHost.Version + 1 });
        Assert.Equal(16, f.Count);
        f.Send("id0", new ImeEvent.InstanceDestroyed());
        Assert.Equal(15, f.Count);
        f.Send("extra", new ImeEvent.JapaneseModeSelected());
        Assert.Equal(16, f.Count);
        f.Close();
        Assert.Equal(0, f.Count);
        var r = f.Send("id0", new ImeEvent.ConversionFinished());
        Assert.Equal(0, f.Count);
        Assert.True(r.Result.View is null && r.Result.Commits.Count == 0, "notification revived destroyed session");
    }

    private record Op(int Id, int Kind);
    private static ImeEvent EventOf(int kind) => kind switch
    {
        0 => Key('a'), 1 => Key('n'), 2 => Key('i'), 3 => Key('h'), 4 => Key('o'),
        5 => Key(' '), 6 => Key('\n'), 7 => Key('\b'), 8 => Key('\u001b'),
        9 => new ImeEvent.JapaneseModeSelected(), 10 => new ImeEvent.AlphanumericModeSelected(),
        11 => new ImeEvent.ConversionFinished(), 12 => new ImeEvent.CommitRequested(),
        13 => new ImeEvent.InstanceDestroyed(), _ => throw new ArgumentOutOfRangeException()
    };

    // Compare one host multiplexing two input fields with two independent hosts.
    // No shared mutable learning stores, no OS, fixed time, synchronous fake converter.
    // Revision is intentionally excluded; it is process-global.
    private static string? Difference(IReadOnlyList<Op> ops)
    {
        var multi = new Front();
        Front[] single = [new Front(), new Front()];
        for (int i = 0; i < ops.Count; i++)
        {
            var op = ops[i];
            string id = op.Id == 0 ? "A" : "B";
            try
            {
                var actual = multi.Send(id, EventOf(op.Kind));
                var reference = single[op.Id].Send(id, EventOf(op.Kind));
                if (actual.Result.ToJson() != reference.Result.ToJson()
                    || actual.State.HandlesInput != reference.State.HandlesInput
                    || actual.State.ImeOpen != reference.State.ImeOpen
                    || actual.State.LanguageMode != reference.State.LanguageMode)
                    return $"step {i}: actual {actual.Result.ToJson()} vs isolated {reference.Result.ToJson()}";
                if (multi.Count != single.Sum(f => f.Count))
                    return $"step {i}: session count mismatch";
            }
            catch (Exception ex) { return $"step {i}: {ex.GetType().Name}: {ex.Message}"; }
        }
        return null;
    }

    [Test]
    public static void MultiplexedSessionsDifferentialFuzz()
    {
        var random = new Random(20261201);
        const int sequences = 256, length = 24;
        for (int seq = 0; seq < sequences; seq++)
        {
            var ops = Enumerable.Range(0, length).Select(_ => new Op(random.Next(2), random.Next(14))).ToList();
            var failure = Difference(ops);
            if (failure is null) continue;
            // Greedy deletion minimizer; it preserves the broad failure predicate, not necessarily the same cause.
            for (int i = 0; i < ops.Count;)
            {
                var reduced = ops.Where((_, index) => index != i).ToList();
                if (Difference(reduced) is not null) { ops = reduced; i = 0; }
                else i++;
            }
            Assert.True(false, $"seed=20261201 sequence={seq}; reduced={string.Join(";", ops.Select(o => $"{o.Id}:{o.Kind}"))}; {Difference(ops)}");
        }
        Console.WriteLine($"formal audit: {sequences} sequences x {length} events; multiplexed vs isolated");
    }

    [Test]
    public static void DelayedConversionDoesNotReviveDestroyedField()
    {
        using var release = new ManualResetEventSlim();
        using var ready = new ManualResetEventSlim();
        using var converter = new BackgroundCallbackConverter(
            (reading, _) =>
            {
                release.Wait(10000);
                return [new ConversionClause(reading, reading == "にほんご" ? "日本語" :
                    reading == "きょう" ? "今日" : reading)];
            }, _ => []);
        converter.ResultReady += ready.Set;
        var f = new Front(converter, late: true);
        try
        {
            var a = f.Type("A", "nihongo");
            Assert.Equal("にほんご", a.Result.View?.Text);
            Assert.True(!ready.IsSet, "answer arrived before releasing gate");
            f.Send("A", new ImeEvent.InstanceDestroyed());
            var b = f.Type("B", "kyou");
            Assert.Equal("きょう", b.Result.View?.Text);
            release.Set();
            Assert.True(ready.Wait(5000), "converter did not signal");
            Assert.True(SpinWait.SpinUntil(() =>
            {
                var old = f.Send("A", new ImeEvent.ConversionFinished());
                Assert.True(old.Result.View is null && old.Result.Commits.Count == 0, "destroyed A revived");
                var current = f.Send("B", new ImeEvent.ConversionFinished());
                Assert.True(current.Result.Commits.Count == 0, "refresh emitted commit");
                Assert.True(current.Result.View?.Text != "日本語", "A text appeared in B");
                Assert.Equal(1, f.Count);
                return current.Result.View?.Text == "今日";
            }, 5000), "B did not receive its own answer");
        }
        finally { release.Set(); }
    }
}
