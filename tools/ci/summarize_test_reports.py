from __future__ import annotations

import argparse
import html
import sys
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path


@dataclass
class TestSummary:
    label: str
    total: int
    passed: int
    failed: int
    skipped: int
    duration_seconds: float
    failed_tests: list[str]


def _local_name(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _parse_junit(path: Path) -> TestSummary:
    root = ET.parse(path).getroot()
    suites = [root] if _local_name(root.tag) == "testsuite" else list(root.findall(".//testsuite"))

    total = failed = skipped = 0
    duration = 0.0
    failed_tests: list[str] = []

    if suites:
        for suite in suites:
            total += int(float(suite.attrib.get("tests", "0")))
            failed += int(float(suite.attrib.get("failures", "0"))) + int(float(suite.attrib.get("errors", "0")))
            skipped += int(float(suite.attrib.get("skipped", "0")))
            duration += float(suite.attrib.get("time", "0"))
    else:
        total = int(float(root.attrib.get("tests", "0")))
        failed = int(float(root.attrib.get("failures", "0"))) + int(float(root.attrib.get("errors", "0")))
        skipped = int(float(root.attrib.get("skipped", "0")))
        duration = float(root.attrib.get("time", "0"))

    for case in root.findall(".//testcase"):
        has_failure = case.find("failure") is not None or case.find("error") is not None
        if has_failure:
            class_name = case.attrib.get("classname", "").strip()
            test_name = case.attrib.get("name", "").strip()
            if class_name:
                failed_tests.append(f"{class_name}::{test_name}")
            else:
                failed_tests.append(test_name)

    passed = max(total - failed - skipped, 0)
    return TestSummary(
        label=path.name,
        total=total,
        passed=passed,
        failed=failed,
        skipped=skipped,
        duration_seconds=duration,
        failed_tests=sorted(set(filter(None, failed_tests))),
    )


def _parse_trx(path: Path) -> TestSummary:
    root = ET.parse(path).getroot()
    ns = {"t": root.tag.split("}")[0].strip("{")} if "}" in root.tag else {}
    counters = root.find(".//t:Counters", ns) if ns else root.find(".//Counters")

    if counters is None:
        return TestSummary(path.name, 0, 0, 0, 0, 0.0, [])

    total = int(counters.attrib.get("total", "0"))
    passed = int(counters.attrib.get("passed", "0"))
    failed = int(counters.attrib.get("failed", "0")) + int(counters.attrib.get("error", "0"))
    skipped = max(total - passed - failed, 0)

    failed_tests: list[str] = []
    unit_test_results = root.findall(".//t:UnitTestResult", ns) if ns else root.findall(".//UnitTestResult")
    for result in unit_test_results:
        outcome = result.attrib.get("outcome", "").lower()
        if outcome in {"failed", "error", "timeout"}:
            failed_tests.append(result.attrib.get("testName", "").strip())

    return TestSummary(
        label=path.name,
        total=total,
        passed=passed,
        failed=failed,
        skipped=skipped,
        duration_seconds=0.0,
        failed_tests=sorted(set(filter(None, failed_tests))),
    )


def _parse_report(path: Path) -> TestSummary:
    root = ET.parse(path).getroot()
    tag = _local_name(root.tag).lower()
    if tag == "testrun":
        return _parse_trx(path)
    return _parse_junit(path)


def _to_markdown(summaries: list[TestSummary]) -> str:
    total = sum(item.total for item in summaries)
    passed = sum(item.passed for item in summaries)
    failed = sum(item.failed for item in summaries)
    skipped = sum(item.skipped for item in summaries)
    duration = sum(item.duration_seconds for item in summaries)

    lines = [
        "## Test Summary",
        "",
        f"- Total: **{total}**",
        f"- Passed: **{passed}**",
        f"- Failed: **{failed}**",
        f"- Skipped: **{skipped}**",
        f"- Duration (reported): **{duration:.2f}s**",
        "",
        "| Report | Total | Passed | Failed | Skipped |",
        "|---|---:|---:|---:|---:|",
    ]

    for item in summaries:
        lines.append(f"| {html.escape(item.label)} | {item.total} | {item.passed} | {item.failed} | {item.skipped} |")

    failed_entries = [(summary.label, name) for summary in summaries for name in summary.failed_tests]
    if failed_entries:
        lines.extend(["", "### Failed Tests"])
        for report_name, test_name in failed_entries:
            lines.append(f"- `{report_name}`: `{test_name}`")
    else:
        lines.extend(["", "No failed tests were reported."])

    lines.append("")
    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description="Aggregate JUnit/TRX reports into a markdown summary.")
    parser.add_argument("--report", action="append", required=True, type=Path, help="Path to JUnit XML or TRX.")
    parser.add_argument("--output", type=Path, default=None, help="Optional markdown output path.")
    parser.add_argument(
        "--fail-on-failures",
        action="store_true",
        help="Return non-zero exit code when any report contains failures.",
    )
    args = parser.parse_args()

    summaries = []
    for report_path in args.report:
        if not report_path.exists():
            print(f"[warn] Report file not found: {report_path}")
            continue
        summaries.append(_parse_report(report_path))

    markdown = _to_markdown(summaries)
    print(markdown)

    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(markdown, encoding="utf-8")

    has_failures = any(item.failed > 0 for item in summaries)
    if args.fail_on_failures and has_failures:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
