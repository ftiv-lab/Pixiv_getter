from __future__ import annotations

import argparse
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def _local_name(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _failed_from_junit(path: Path) -> set[str]:
    root = ET.parse(path).getroot()
    failed: set[str] = set()
    for case in root.findall(".//testcase"):
        has_failure = case.find("failure") is not None or case.find("error") is not None
        if not has_failure:
            continue
        class_name = case.attrib.get("classname", "").strip()
        test_name = case.attrib.get("name", "").strip()
        if class_name:
            failed.add(f"{class_name}::{test_name}")
        elif test_name:
            failed.add(test_name)
    return failed


def _failed_from_trx(path: Path) -> set[str]:
    root = ET.parse(path).getroot()
    ns = {"t": root.tag.split("}")[0].strip("{")} if "}" in root.tag else {}
    failed: set[str] = set()
    results = root.findall(".//t:UnitTestResult", ns) if ns else root.findall(".//UnitTestResult")
    for result in results:
        outcome = result.attrib.get("outcome", "").lower()
        if outcome in {"failed", "error", "timeout"}:
            name = result.attrib.get("testName", "").strip()
            if name:
                failed.add(name)
    return failed


def _extract_failed(path: Path) -> set[str]:
    root = ET.parse(path).getroot()
    if _local_name(root.tag).lower() == "testrun":
        return _failed_from_trx(path)
    return _failed_from_junit(path)


def _load_failed(paths: list[Path]) -> set[str]:
    failed: set[str] = set()
    for path in paths:
        if not path.exists():
            print(f"[warn] report not found: {path}")
            continue
        failed.update(_extract_failed(path))
    return failed


def _to_markdown(
    baseline_failed: set[str],
    retry_failed: set[str],
    flaky: set[str],
    persistent: set[str],
    new_failures: set[str],
) -> str:
    lines = [
        "## Flaky Detection",
        "",
        f"- Baseline failed: **{len(baseline_failed)}**",
        f"- Retry failed: **{len(retry_failed)}**",
        f"- Flaky (failed then passed): **{len(flaky)}**",
        f"- Persistent failures: **{len(persistent)}**",
        f"- New failures on retry: **{len(new_failures)}**",
        "",
    ]

    if flaky:
        lines.append("### Flaky Tests")
        for item in sorted(flaky):
            lines.append(f"- `{item}`")
        lines.append("")

    if persistent:
        lines.append("### Persistent Failures")
        for item in sorted(persistent):
            lines.append(f"- `{item}`")
        lines.append("")

    if new_failures:
        lines.append("### New Failures On Retry")
        for item in sorted(new_failures):
            lines.append(f"- `{item}`")
        lines.append("")

    if not (flaky or persistent or new_failures):
        lines.append("No flaky or failing tests detected.")
        lines.append("")

    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description="Detect flaky tests by comparing baseline and retry reports.")
    parser.add_argument("--baseline-report", action="append", default=[], type=Path)
    parser.add_argument("--retry-report", action="append", default=[], type=Path)
    parser.add_argument("--output", type=Path, default=None)
    parser.add_argument("--fail-on-persistent", action="store_true")
    args = parser.parse_args()

    baseline_failed = _load_failed(args.baseline_report)
    retry_failed = _load_failed(args.retry_report)

    flaky = baseline_failed - retry_failed
    persistent = baseline_failed & retry_failed
    new_failures = retry_failed - baseline_failed

    report = _to_markdown(baseline_failed, retry_failed, flaky, persistent, new_failures)
    print(report)

    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(report, encoding="utf-8")

    if args.fail_on_persistent and (persistent or new_failures):
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
