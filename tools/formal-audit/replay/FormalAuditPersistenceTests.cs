// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text;
using Meltype.Config;
using Meltype.Dictionary;
namespace Meltype.Tests;

internal static class FormalAuditPersistenceTests
{
    private static void WithRoot(Action<string> test)
    {
        var root = Path.Combine(Path.GetTempPath(), "meltype-formal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { test(root); }
        finally { Directory.Delete(root, recursive: true); }
    }
    private static (string Source, string Target, BackupContents Backup) Setup(string root)
    {
        var source = Path.Combine(root, "source");
        var target = Path.Combine(root, "target");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(source, "config.json"), "{\"Enabled\":true}");
        File.WriteAllText(Path.Combine(source, "userdict.txt"), "あたらしい\t新しい\n");
        File.WriteAllText(Path.Combine(target, "config.json"), "{\"Enabled\":false}");
        File.WriteAllText(Path.Combine(target, "userdict.txt"), "もとのご\t元の語\n");
        return (source, target, Backup.Read(Backup.Create(source, "audit").Content));
    }
    private static bool TryRestore(BackupContents backup, string target)
    {
        try { backup.Restore(target); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    [Test]
    public static void SingleFileWriteFailurePreservesOriginal()
    {
        WithRoot(root =>
        {
            var path = Path.Combine(root, "config.json");
            File.WriteAllText(path, "original");
            try
            {
                DataFile.Write(path, temp =>
                {
                    File.WriteAllText(temp, "partial");
                    throw new IOException("synthetic write failure");
                });
                Assert.True(false, "injected failure did not propagate");
            }
            catch (IOException) { }
            Assert.Equal("original", File.ReadAllText(path));
        });
    }

    [Test]
    public static void FailedRestoreKeepsOriginalBeforeRetry()
    {
        WithRoot(root =>
        {
            var (_, target, backup) = Setup(root);
            var config = Path.Combine(target, "config.json");
            var dict = Path.Combine(target, "userdict.txt");
            Directory.CreateDirectory(dict + ".tmp");
            Assert.True(!TryRestore(backup, target), "fault must interrupt restore");
            Assert.Equal("{\"Enabled\":true}", File.ReadAllText(config), "first file was replaced");
            Assert.Equal("{\"Enabled\":false}", File.ReadAllText(config + ".before-restore"));
            Assert.Equal("もとのご\t元の語\n", File.ReadAllText(dict));
        });
    }

    [Test]
    public static void RetryAfterFailedRestoreRetainsOriginalRecoveryCopy()
    {
        WithRoot(root =>
        {
            var (_, target, backup) = Setup(root);
            var config = Path.Combine(target, "config.json");
            var dict = Path.Combine(target, "userdict.txt");
            var original = File.ReadAllText(config);
            Directory.CreateDirectory(dict + ".tmp");
            Assert.True(!TryRestore(backup, target), "fault must interrupt restore");
            Assert.Equal(original, File.ReadAllText(config + ".before-restore"), "first recovery copy");
            Directory.Delete(dict + ".tmp");
            Assert.Equal(2, backup.Restore(target));
            Assert.Equal("{\"Enabled\":true}", File.ReadAllText(config), "retry installed backup");
            // Strong recovery contract: retry of the same failed operation should retain its initial state.
            var recovery = File.ReadAllText(config + ".before-restore");
            Assert.Equal(original, recovery, "retry overwrote pre-operation recovery copy");
        });
    }

    [Test]
    public static void SnippetSaveFailureDoesNotReportDurableSuccess()
    {
        WithRoot(root =>
        {
            var path = Path.Combine(root, "snippets.json");
            var store = new SnippetStore(path);
            Assert.True(store.Set("old", "original"), "setup");
            Directory.CreateDirectory(path + ".tmp");
            var accepted = store.Set("new", "synthetic");
            Assert.Equal("synthetic", store.Get("new"), "in-memory edit");
            var persisted = new SnippetStore(path).Get("new");
            Assert.True(!accepted || persisted == "synthetic", "Set returned true but a new store cannot recover the edit");
        });
    }
}
