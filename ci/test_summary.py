#!/usr/bin/env python3
"""Turns Unity NUnit XML results into a Markdown summary (job summary + release notes)."""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def summarize(path: Path, title: str):
    if not path.exists():
        return f"### {title}\n\nNo results file (the step did not run or crashed).\n", False
    root = ET.parse(path).getroot()
    total = int(root.get("total", 0))
    passed = int(root.get("passed", 0))
    failed = int(root.get("failed", 0))
    skipped = int(root.get("skipped", 0))
    ok = failed == 0 and total > 0
    lines = [f"### {title}: {'OK' if ok else 'FAILED'}", "",
             f"{passed}/{total} passed, {failed} failed, {skipped} skipped", ""]
    for case in root.iter("test-case"):
        result = case.get("result")
        name = case.get("fullname") or case.get("name")
        mark = "✅" if result == "Passed" else ("⏭️" if result == "Skipped" else "❌")
        line = f"- {mark} `{name}`"
        if result == "Failed":
            msg = case.find("./failure/message")
            if msg is not None and msg.text:
                line += f" — {msg.text.strip().splitlines()[0][:200]}"
        output = case.find("./output")
        if output is not None and output.text:
            for out in output.text.splitlines():
                if out.startswith("[Test]"):
                    line += f"  \n  {out[7:]}"
        lines.append(line)
    lines.append("")
    return "\n".join(lines), ok


def main():
    parts = []
    all_ok = True
    for f, title in (("Logs/editmode.xml", "Tests EditMode"), ("Logs/playmode.xml", "Tests PlayMode")):
        text, ok = summarize(Path(f), title)
        parts.append(text)
        all_ok &= ok
    report = "\n".join(parts)
    Path("Logs/test-summary.md").write_text(report, encoding="utf-8")
    print(report)
    return 0 if all_ok else 1


if __name__ == "__main__":
    sys.exit(main())
