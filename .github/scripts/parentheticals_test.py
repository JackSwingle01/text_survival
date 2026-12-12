#!/usr/bin/env python3
"""parentheticals.py's reading of comments and docs: python3 .github/scripts/parentheticals_test.py"""

import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import parentheticals as p  # noqa: E402


def comments(source, js=False):
    return [text.strip() for _, text in p.comment_lines(source, js)]


class Opens(unittest.TestCase):
    def test_an_aside_counts(self):
        self.assertEqual(len(p.opens("a fire (or a torch) and a pit (dug)")), 2)

    def test_calls_links_and_code_spans_do_not(self):
        self.assertEqual(p.opens("step(asleep) and [the doc](path.md) and `f (x)` and file(s)"), [])


class CSharp(unittest.TestCase):
    def test_line_doc_and_block_comments(self):
        source = "int a = 1; // one (1)\n/// <summary>doc</summary>\n/* a\n   b */ int c;"
        self.assertEqual(comments(source), ["one (1)", "/ <summary>doc</summary>", "a", "b"])

    def test_slashes_in_strings_are_not_comments(self):
        source = 'var u = "http://x"; var v = @"c:\\""//"""; var w = $"{a}//"; var r = """\n// raw\n"""; // real'
        self.assertEqual(comments(source), ["real"])

    def test_line_numbers_follow_strings_and_blocks(self):
        source = 'var r = """\na\n""";\n/* x\ny */\n// here'
        self.assertEqual(p.comment_lines(source, js=False)[-1], (6, " here"))


class JavaScript(unittest.TestCase):
    def test_templates_and_regexes_are_not_comments(self):
        source = "const t = `a // b ${x}`; const r = /\\/\\/[/]/g; const d = a / b; // real"
        self.assertEqual(comments(source, js=True), ["real"])

    def test_a_template_nested_in_a_template_does_not_end_it(self):
        source = "const t = `a ${x ? `b ${'}'} // no` : \"`\"} c // no`;\n// after (it)"
        self.assertEqual(comments(source, js=True), ["after (it)"])

    def test_a_regex_with_a_quote_inside_a_template_expression_does_not_open_a_string(self):
        source = "const t = `x('${p.replace(/'/g, '\"')}')`;\n// real (one)\nconst u = `\n// not a comment\n`;"
        self.assertEqual(comments(source, js=True), ["real (one)"])

    def test_a_regex_class_and_escape_inside_a_template_expression(self):
        source = "const t = `${a.split(/[/'}]\\/`/)}`;\n// real"
        self.assertEqual(comments(source, js=True), ["real"])

    def test_division_inside_a_template_expression_is_not_a_regex(self):
        source = "const t = `${a / b} and ${c / d}`;\n// real"
        self.assertEqual(comments(source, js=True), ["real"])


class Docs(unittest.TestCase):
    def test_fenced_code_is_left_out(self):
        text = "a (b)\n```bash\ncmd (x)\n```\nc"
        self.assertEqual([t for _, t in p.doc_lines(text)], ["a (b)", "c"])


class Scope(unittest.TestCase):
    def test_evergreen_docs_and_rebuild_code(self):
        for path in [
            "AGENTS.md",
            "documentation/ui-rules.md",
            "rebuild/Web/README.md",
            "rebuild/Sim/Sim.cs",
            "rebuild/Web/App/wwwroot/map.js",
            "rebuild/Web/tools/shots.mjs",
        ]:
            self.assertTrue(p.in_scope(path), path)

    def test_dated_docs_build_output_and_the_old_game_are_out(self):
        for path in [
            "documentation/decisions/2026-01-01-x.md",
            "rebuild/Sim/obj/x.cs",
            "Actors/Player.cs",
            "tools/GameCli/README.md",
        ]:
            self.assertFalse(p.in_scope(path), path)


if __name__ == "__main__":
    unittest.main()
