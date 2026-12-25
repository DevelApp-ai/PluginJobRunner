from __future__ import annotations

import re
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORKFLOWS = (
    ROOT / ".github/workflows/ci.yml",
    ROOT / ".github/workflows/codeql.yml",
    ROOT / ".github/workflows/all-ok.yml",
)
EXPRESSION = re.compile(r"\$\{\{.*?\}\}")


def replace_expressions(text: str) -> str:
    return EXPRESSION.sub("EXPR", text)


def shell_blocks(text: str) -> list[str]:
    """Extract run blocks from the changed, bash-only workflow files."""
    lines = text.splitlines()
    blocks: list[str] = []
    index = 0
    while index < len(lines):
        line = lines[index]
        literal = re.match(r"^(\s*)run:\s*\|\s*$", line)
        if literal:
            parent_indent = len(literal.group(1))
            index += 1
            content: list[str] = []
            while index < len(lines):
                candidate = lines[index]
                if candidate.strip():
                    indent = len(candidate) - len(candidate.lstrip(" "))
                    if indent <= parent_indent:
                        break
                content.append(candidate)
                index += 1
            nonblank_indents = [
                len(item) - len(item.lstrip(" "))
                for item in content
                if item.strip()
            ]
            if nonblank_indents:
                content_indent = min(nonblank_indents)
                block = "\n".join(item[content_indent:] for item in content)
                blocks.append(replace_expressions(block))
            continue
        single = re.match(r"^\s*run:\s*([^|].*)$", line)
        if single:
            blocks.append(replace_expressions(single.group(1)))
        index += 1
    return blocks


class WorkflowStructureTests(unittest.TestCase):
    def test_text_is_utf8_without_control_or_replacement_characters(self):
        for path in WORKFLOWS:
            with self.subTest(workflow=path.name):
                raw = path.read_bytes()
                text = raw.decode("utf-8", errors="strict")
                bad = [
                    ord(character)
                    for character in text
                    if (ord(character) < 32 and character not in "\n\t")
                    or 0x7F <= ord(character) <= 0x9F
                    or ord(character) == 0xFFFD
                ]
                self.assertEqual([], bad)

    def test_each_job_has_one_consistent_step_dash_column(self):
        for path in WORKFLOWS:
            text = path.read_text(encoding="utf-8")
            lines = text.splitlines()
            jobs_index = lines.index("jobs:")
            job_lines = lines[jobs_index + 1 :]
            job_starts = [
                index
                for index, line in enumerate(job_lines)
                if re.match(r"^  [A-Za-z0-9_-]+:\s*$", line)
            ]
            self.assertTrue(job_starts, path.name)
            for position, start in enumerate(job_starts):
                end = job_starts[position + 1] if position + 1 < len(job_starts) else len(lines)
                block = job_lines[start:end]
                job_name = job_lines[start].strip()
                with self.subTest(workflow=path.name, job=job_name):
                    self.assertTrue(any(re.match(r"^    runs-on:", line) for line in block))
                    self.assertTrue(any(re.match(r"^    steps:", line) for line in block))
                    dash_columns = {
                        len(match.group(1))
                        for line in block
                        if (match := re.match(r"^(\s*)- (?:name|uses):", line))
                    }
                    self.assertEqual(1, len(dash_columns), dash_columns)

    def test_github_expressions_are_balanced(self):
        for path in WORKFLOWS:
            with self.subTest(workflow=path.name):
                text = path.read_text(encoding="utf-8")
                self.assertEqual(text.count("${{"), text.count("}}"))

    def test_every_shell_block_passes_bash_parse(self):
        for path in WORKFLOWS:
            blocks = shell_blocks(path.read_text(encoding="utf-8"))
            self.assertTrue(blocks, path.name)
            for index, block in enumerate(blocks, start=1):
                with self.subTest(workflow=path.name, block=index):
                    completed = subprocess.run(
                        ["bash", "-n"],
                        input=block,
                        text=True,
                        capture_output=True,
                        check=False,
                    )
                    self.assertEqual(0, completed.returncode, completed.stderr + "\n" + block)


if __name__ == "__main__":
    unittest.main()
