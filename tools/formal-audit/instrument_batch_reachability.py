#!/usr/bin/env python3
"""Instrument the actual pre-Verify response on a disposable CI checkout."""
from pathlib import Path
p = Path("src/Meltype.Core/Ime/ImeSession.cs")
s = p.read_text()
needle = "        if (!result.Commits.Any(edit => edit.DeleteBefore > 0)) return result;"
assert s.count(needle) == 1
s = s.replace(needle, "        AuditBatchProbe.Observe(result);\n" + needle)
s += r'''

// Audit-only instrumentation: no change to the returned response.
internal static class AuditBatchProbe
{
    private static long calls, nonempty, deletes, caret, multi, hazardous;
    private static int max;
    static AuditBatchProbe()
    {
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            string? path = Environment.GetEnvironmentVariable("AUDIT_BATCH_STATS");
            if (path is not null)
                System.IO.File.WriteAllText(path,
                    $"verify={calls} nonempty={nonempty} deletes={deletes} caret={caret} multi={multi} caretThenDelete={hazardous} max={max}\n");
        };
    }
    public static void Observe(SessionResult result)
    {
        calls++;
        if (result.Commits.Count > 0) nonempty++;
        max = Math.Max(max, result.Commits.Count);
        bool priorCaret = false, hazard = false;
        foreach (var edit in result.Commits)
        {
            if (edit.DeleteBefore > 0) { deletes++; if (priorCaret) hazard = true; }
            if (edit.CaretBack > 0) { caret++; priorCaret = true; }
        }
        if (hazard) hazardous++;
        if (result.Commits.Count > 1)
        {
            multi++;
            Console.WriteLine($"AUDIT_RAW_BATCH hazardous={hazard} " +
                string.Join(" | ", result.Commits.Select(e => $"delete={e.DeleteBefore} caret={e.CaretBack} textLength={e.Text.Length}")));
        }
    }
}
'''
p.write_text(s)
