// SPDX-License-Identifier: GPL-3.0-or-later
using Meltype.Dictionary;
namespace Meltype.Tests;

internal static class FormalAuditHistoricalTests
{
    [Test]
    public static void SnippetReadFailureRetainsAndRetries()
    {
        var root = Path.Combine(Path.GetTempPath(), "meltype-history-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "snippets.json");
        try
        {
            File.WriteAllText(path, "{\"sig\":\"original\"}");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-5));
            var store = new SnippetStore(path);
            Assert.Equal("original", store.Get("sig"));
            File.WriteAllText(path, "{\"sig\":\"updated\"}");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-2));
            string? during;
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                bool denied = false;
                try { File.ReadAllText(path); } catch (IOException) { denied = true; }
                Assert.True(denied, "fixture must cause an actual read failure");
                store.Refresh();
                during = store.Get("sig");
            }
            store.Refresh(); // no timestamp change after releasing the lock
            Assert.True(during == "original" && store.Get("sig") == "updated",
                $"read-failure invariant: during={during ?? "<null>"}; after={store.Get("sig") ?? "<null>"}");
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
