# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (C) 2026 Meltype Contributors
"""Apply the narrowly scoped repair only in an audit CI checkout."""
from pathlib import Path

p = Path("src/Meltype.Core/Composition/CompositionText.cs")
s = p.read_text()
old = '        if (segment.IsEnglish) return 1;\n        var fragment = CompositionText.Fragment(segment.Raw ?? "", env);'
new = '''        if (segment.IsEnglish) return 1;
        // 保持した読みの単位と区間の境目が揃うなら、見えている最後の単位を消す。
        // 原文から読み直すのは区間が単位の途中で始まる場合だけ。
        if (segment.Raw is { Length: > 0 } raw &&
            CompositionText.UnitIndexAt(state, CompositionText.Raw(state).Length - raw.Length) is int first && first < state.Units.Count)
            return state.Units[^1].Raw.Length;
        var fragment = CompositionText.Fragment(segment.Raw ?? "", env);'''
assert s.count(old) == 1, "TailLength source changed"
p.write_text(s.replace(old, new).replace(
    'Backspace で消す原文の長さ (英字なら 1 文字、日本語の区間なら区間を読み直した最後の 1 音)。',
    'Backspace で消す原文の長さ (英字なら 1 文字、日本語なら最後の 1 音。単位の途中で区切る場合は読み直す)。'))
