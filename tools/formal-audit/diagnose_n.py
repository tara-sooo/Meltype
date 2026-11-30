# Diagnostic instrumentation applied only in the disposable CI checkout.
from pathlib import Path
import sys
root = Path("src/Meltype.Core/Composition")
mode = sys.argv[1]
p = root / "CompositionCommit.cs"
s = p.read_text()
def replace_once(s, a, b):
    assert s.count(a) == 1, a
    return s.replace(a,b,1)
s = replace_once(s, '        var input = scene.Input;\n        if (CompositionLifecycle.IsProtectedInput(scene))', '''        var input = scene.Input;
        Console.WriteLine($"COMMIT_START mode={input.Text.Mode} raw={CompositionText.Raw(CompositionText.Read(input.Text, env))} contextEnglish={env.Context().PrecedingEnglish} protected={CompositionLifecycle.IsProtectedInput(scene)}");
        if (CompositionLifecycle.IsProtectedInput(scene))''')
s = replace_once(s, '        // 英語の文脈で英字だけに見えていた入力', '''        Console.WriteLine($"COMMIT_INITIAL text={text.Text} live={env.Settings.LiveConversion} currentFalse={CompositionPresentation.CurrentDisplay(input, env, final: false)} currentTrue={CompositionPresentation.CurrentDisplay(input, env, final: true)}");
        // 英語の文脈で英字だけに見えていた入力''')
s = replace_once(s, '            text = ComposedText.English(shown);', '''            Console.WriteLine($"RULE127 fired shown={shown} original={text.Text}");
            if (Environment.GetEnvironmentVariable("AUDIT_SKIP_127") != "1") text = ComposedText.English(shown);''')
s = replace_once(s,'        var english = clauses is not null ?', '''        Console.WriteLine($"COMMIT_AFTER_RULE text={text.Text}");
        var english = clauses is not null ?''')
p.write_text(s)
p = root / "CompositionPresentation.cs"
s = p.read_text()
s = replace_once(s, '        var display = selected ?? CurrentComposed(input, env, final: false);', '''        var display = selected ?? CurrentComposed(input, env, final: false);
        Console.WriteLine($"VIEW mode={input.Text.Mode} raw={CompositionText.Raw(CompositionText.Read(input.Text, env))} contextEnglish={env.Context().PrecedingEnglish} false={display.Text} true={(selected ?? CurrentComposed(input, env, final: true)).Text}");''')
p.write_text(s)
