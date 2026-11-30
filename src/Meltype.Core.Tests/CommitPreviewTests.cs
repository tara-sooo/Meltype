// SPDX-License-Identifier: GPL-3.0-or-later
using Meltype.Composition;
using Meltype.Config;
using Meltype.Ime;
using Meltype.Input;

namespace Meltype.Tests;

internal static class CommitPreviewTests
{
    // #127 was a workaround for different segmentation at preview and commit.
    // #1185 unified segmentation; the old workaround must not turn a pending n
    // into ASCII after the frontend has shown ん.
    private static void PendingNAfterEnglish(bool live, bool enter)
    {
        var session = new TestSession(() => new Settings
        {
            LiveConversion = live,
            LearningEnabled = false,
            PredictiveCandidates = false,
            AutoCorrectAfterCommit = false,
            CursorIntoBrackets = false,
        }, timeMs: () => 1000L);
        var before = "";
        SessionResult Send(ImeEvent e)
        {
            var result = session.Send(e, before, "");
            foreach (var edit in result.Commits)
            {
                Assert.Equal(0, edit.DeleteBefore);
                Assert.Equal(0, edit.CaretBack);
                before += edit.Text;
            }
            return result;
        }
        SessionResult Key(int vk, char ch = '\0') =>
            Send(new ImeEvent.KeyPressed(new ImeKey { Vk = vk, Ch = ch }));
        Send(new ImeEvent.JapaneseModeSelected());
        foreach (var ch in "hello") Key(char.ToUpperInvariant(ch), ch);
        Key(VirtualKeys.Space, ' ');
        Assert.Equal("hello ", before);
        var shown = Key('N', 'n').View;
        Assert.Equal("ん", shown?.Text);
        var result = enter ? Key(VirtualKeys.Return) : Send(new ImeEvent.CommitRequested());
        Assert.Equal("hello ん", before, "確定はフロントの表示と一致する");
        Assert.True(result.View is null, "確定後に未確定文字を残さない");
    }

    [Test] public static void PendingNAfterEnglish_Enter() => PendingNAfterEnglish(false, true);
    [Test] public static void PendingNAfterEnglish_CommitRequested() => PendingNAfterEnglish(false, false);
    [Test] public static void PendingNAfterEnglish_LiveEnter() => PendingNAfterEnglish(true, true);
    [Test] public static void PendingNAfterEnglish_LiveCommitRequested() => PendingNAfterEnglish(true, false);
}
