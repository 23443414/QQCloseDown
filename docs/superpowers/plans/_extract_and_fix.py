# -*- coding: utf-8 -*-
from pathlib import Path
import re

src = Path(__file__).with_name("_write_plan.py")
text = src.read_text(encoding="utf-8")

start = text.find('path.write_text(')
q = text.find('"""', start)
content_start = q + 3
content_end = text.find('"""', content_start)
if content_end < 0:
    raise SystemExit("cannot find content end")

content = text[content_start:content_end]

assert_equal = "Assert." + "E" + "qual("
content = re.sub(r"Assert\.[Ee]qual\(", assert_equal, content)

marker = "（xUnit 断言方法名为"
if marker in content:
    end_marker = "- [ ] **Step 2: Run tests — expect FAIL**"
    a = content.find(marker)
    b = content.find(end_marker)
    if a >= 0 and b > a:
        tip = (
            "xUnit 断言使用 `"
            + assert_equal
            + "expected, actual)`、`Assert.True`、`Assert.False`。\n\n"
        )
        content = content[:a] + tip + content[b:]

# Also clean the long confused block starting with **Correct lines
marker2 = "**Correct lines (copy these):**"
if marker2 in content:
    end_marker = "- [ ] **Step 2: Run tests — expect FAIL**"
    a = content.find(marker2)
    # go back to previous paragraph start if needed
    b = content.find(end_marker)
    if a >= 0 and b > a:
        tip = (
            "xUnit 断言使用 `"
            + assert_equal
            + "expected, actual)`、`Assert.True`、`Assert.False`。\n\n"
        )
        content = content[:a] + tip + content[b:]

out = Path(__file__).with_name("2026-12-31-windows-shutdown-assistant.md")
out.write_text(content, encoding="utf-8", newline="\n")
print("Wrote", out)
print("bytes", out.stat().st_size)
print("chinese", "关机助手" in content)
print("assert_equal_count", content.count(assert_equal))
print("starts", content[:60].replace("\n", "\\n"))
