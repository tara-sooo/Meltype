// SPDX-License-Identifier: GPL-3.0-or-later
// Copy into src/Meltype.Core.Tests only in an isolated audit checkout.
using Meltype.Input;
namespace Meltype.Tests;
internal static class FormalAuditKeyCounterTests
{
    [Test]
    public static void Import_ExplicitTotalDoesNotOverflow()
    {
        var counter = new KeyCounter(null);
        counter.Import("Total=9223372036854775807");
        Assert.Equal(long.MaxValue, counter.Total);
        counter.Import("Total=1");
        Assert.True(counter.Total >= 0, $"total became {counter.Total}");
    }

    [Test]
    public static void Import_BareGroupedTotalDiagnostic()
    {
        // The bare grouped total syntax overlaps with numeric-key CSV syntax.
        // This test documents the total-only interpretation, not a settled grammar.
        var counter = new KeyCounter(null);
        var result = counter.Import("1,000");
        Assert.Equal(1000L, result.Total);
    }

    [Test]
    public static void Import_ExplicitGroupedTotalControl()
    {
        var counter = new KeyCounter(null);
        Assert.Equal(1000L, counter.Import("Total=1,000").Total);
    }
}
