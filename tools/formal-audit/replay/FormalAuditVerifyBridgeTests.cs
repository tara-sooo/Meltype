// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 Meltype Contributors
using System.Reflection;
using System.Text.Json;
using Meltype.Composition;
using Meltype.Ime;

namespace Meltype.Tests;

internal static class FormalAuditVerifyBridgeTests
{
    static readonly MethodInfo Verify = typeof(ImeSession).GetMethod("Verify",
        BindingFlags.NonPublic | BindingFlags.Static) ?? throw new InvalidOperationException("ImeSession.Verify missing");

    static int[]? Units(string? s) => s?.Select(c => (int)c).ToArray();
    static object Wire(TextEdit e) => new {
        deleteBefore = e.DeleteBefore, text = Units(e.Text), expect = Units(e.Expect),
        current = Units(e.Current), caretBack = e.CaretBack
    };

    // Call the actual private Core verification function; no production patch or
    // duplicate C# implementation. Inputs to this seam can be synthetic.
    [Test]
    public static void ExportVerificationCases()
    {
        string path = Environment.GetEnvironmentVariable("AUDIT_VERIFY_CASES")
            ?? throw new InvalidOperationException("AUDIT_VERIFY_CASES missing");
        using var writer = File.CreateText(path);
        int id = 0, singles = 0, batches = 0;
        void Record(string kind, string? reported, bool canRemove, bool composing, params TextEdit[] proposed)
        {
            var field = new ImeField { Before = reported, CanRemove = canRemove, Composing = composing };
            var state = new ImeSessionState { Field = field };
            var raw = new SessionResult(true, proposed, null);
            var actual = (SessionResult)(Verify.Invoke(null, [state, raw, field])
                ?? throw new InvalidOperationException("Verify returned null"));
            writer.WriteLine(JsonSerializer.Serialize(new {
                id = ++id, kind, reported = Units(reported), canRemove, composing,
                proposed = proposed.Select(Wire).ToArray(), actual = actual.Commits.Select(Wire).ToArray()
            }));
            if (kind == "single") singles++; else batches++;
        }
        foreach (string? before in new string?[] { null, "", "a", "ab", "ba", "日本", "a😀", "😀a" })
        foreach (string? expect in new string?[] { null, "", "a", "b", "ab", "本", "😀", "😀a" })
        foreach (int delete in new[] { 0, 1, 2, 3 })
        foreach (bool permission in new[] { false, true })
        foreach (bool composing in new[] { false, true })
        foreach (string? current in new string?[] { null, "Y" })
        foreach (int caretBack in new[] { 0, 1 })
            Record("single", before, permission, composing, new TextEdit(delete, "XY", expect, current, caretBack));

        // Second edit may refer to the suffix after the first insertion, or
        // to a suffix before the caret is moved inside the inserted brackets.
        // These are protocol-level witnesses, not necessarily emitted by Core.
        foreach (string? before in new string?[] { null, "", "a", "ab", "a😀" })
        foreach (bool permission in new[] { false, true })
        foreach (bool composing in new[] { false, true })
        foreach (int caretBack in new[] { 0, 1 })
        foreach (string expect in new[] { "[", "]", "[]" })
            Record("batch", before, permission, composing,
                new TextEdit(0, "[]", CaretBack: caretBack),
                new TextEdit(expect.Length, "XY", expect, "Y"));
        // Rejection of the first rewrite must not poison the next edit.
        foreach (bool permission in new[] { false, true })
        foreach (string? before in new string?[] { null, "a", "b" })
            Record("batch", before, permission, false,
                new TextEdit(1, "XY", "a", "Y"), new TextEdit(1, "Z", "Y", "Z"));
        Console.WriteLine($"verify vectors: singles={singles}, batches={batches}, total={id}");
        Assert.Equal(4096, singles);
        Assert.Equal(126, batches);
    }
}
