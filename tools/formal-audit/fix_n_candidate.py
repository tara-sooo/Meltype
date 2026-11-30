# Apply one isolated candidate to the original audit snapshot. No tracked production edits.
from pathlib import Path
import sys
variant = sys.argv[1]
assert variant in ("shared", "narrow", "remove")
root = Path("src/Meltype.Core/Composition")
def once(s, old, new):
    assert s.count(old) == 1, old
    return s.replace(old, new, 1)

p = root / "CompositionCommit.cs"
s = p.read_text()
start = s.index("        // 英語の文脈で英字だけに見えていた入力")
end = s.index("        var english = clauses is not null ?", start)
old = s[start:end]
assert "text = ComposedText.English(shown);" in old and "#127" in old
if variant == "remove":
    p.write_text(s[:start] + s[end:])
    sys.exit(0)
s = s[:start] + '''        if (clauses is null)
        {
            text = CompositionPresentation.ResolveEnglishCommit(input, env, text, out var keptEnglish);
            if (keptEnglish) rules.Add("英語の文脈なので見えていた英字のまま (#127)");
        }
''' + s[end:]
p.write_text(s)
p = root / "CompositionPresentation.cs"
s = p.read_text()
s = once(s, "        var display = selected ?? CurrentComposed(input, env, final: false);", '''        var display = selected ?? CurrentComposed(input, env, final: false);
        var committed = selected ?? CurrentComposed(input, env, final: true);
        if (selected is null && !CompositionLifecycle.IsProtectedInput(scene))
            committed = ResolveEnglishCommit(input, env, committed, out _);''')
s = once(s, "Committed: selected ?? CurrentComposed(input, env, final: true), ContextHint: contextHint,", "Committed: committed, ContextHint: contextHint,")
helper = '''    /// <summary>確定とフロントに見せる確定形に同じ英字維持の決まり (#127) を適用する。</summary>
    internal static ComposedText ResolveEnglishCommit(CompositionInput input, CompositionEnv env, ComposedText text, out bool keptEnglish)
    {
        keptEnglish = false;
        if (input.Text.Mode == DisplayMode.Auto && !input.Text.KanaInput && env.Context().PrecedingEnglish == true &&
            CurrentDisplay(input, env, final: false) is { Length: > 0 } shown &&
            shown.All(char.IsAsciiLetter) && shown != text.Text && text.Text.Any(c => c > 0x7F)NARROW)
        {
            keptEnglish = true;
            return ComposedText.English(shown);
        }
        return text;
    }

'''
# Separate product-policy experiment: don't treat a single pending n as an English word
# merely because the unfinished representation is ASCII. Preserve explicit forms.
narrow = ' && !(shown is "n" or "N" && text.Text == "ん")' if variant == "narrow" else ""
helper = helper.replace("NARROW", narrow)
s = once(s, "    /// <summary>文節の文字。</summary>", helper + "    /// <summary>文節の文字。</summary>")
p.write_text(s)
