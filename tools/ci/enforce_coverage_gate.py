from __future__ import annotations

import argparse
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def _parse_cobertura_line_rate(path: Path) -> float:
    root = ET.parse(path).getroot()
    line_rate = root.attrib.get("line-rate")
    if line_rate is not None:
        return float(line_rate) * 100.0

    lines_covered = root.attrib.get("lines-covered")
    lines_valid = root.attrib.get("lines-valid")
    if lines_covered is not None and lines_valid is not None and float(lines_valid) > 0:
        return (float(lines_covered) / float(lines_valid)) * 100.0

    raise ValueError(f"Could not determine line coverage from {path}")


def _build_summary(dotnet_cov: float, python_cov: float, dotnet_threshold: float, python_threshold: float) -> str:
    dotnet_ok = dotnet_cov >= dotnet_threshold
    python_ok = python_cov >= python_threshold
    gate_ok = dotnet_ok and python_ok

    lines = [
        "## Coverage Gate",
        "",
        "| Target | Coverage | Threshold | Result |",
        "|---|---:|---:|---|",
        f"| .NET | {dotnet_cov:.2f}% | {dotnet_threshold:.2f}% | {'PASS' if dotnet_ok else 'FAIL'} |",
        f"| Python | {python_cov:.2f}% | {python_threshold:.2f}% | {'PASS' if python_ok else 'FAIL'} |",
        "",
        f"Overall: **{'PASS' if gate_ok else 'FAIL'}**",
        "",
    ]
    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description="Enforce coverage thresholds for .NET and Python Cobertura XML reports.")
    parser.add_argument("--dotnet", required=True, type=Path, help="Path to .NET Cobertura XML.")
    parser.add_argument("--python", required=True, type=Path, help="Path to Python Cobertura XML.")
    parser.add_argument("--dotnet-threshold", type=float, default=75.0)
    parser.add_argument("--python-threshold", type=float, default=85.0)
    parser.add_argument("--summary", type=Path, default=None, help="Optional markdown summary output path.")
    args = parser.parse_args()

    dotnet_cov = _parse_cobertura_line_rate(args.dotnet)
    python_cov = _parse_cobertura_line_rate(args.python)
    summary = _build_summary(dotnet_cov, python_cov, args.dotnet_threshold, args.python_threshold)

    print(summary)
    if args.summary:
        args.summary.parent.mkdir(parents=True, exist_ok=True)
        args.summary.write_text(summary, encoding="utf-8")

    if dotnet_cov < args.dotnet_threshold or python_cov < args.python_threshold:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
