from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path


GUI_XAML_KEY_PATTERN = re.compile(r"\[([a-zA-Z0-9_.-]+)\]")
GUI_CS_KEY_PATTERN = re.compile(r'(?:Tr|Format)\("([a-zA-Z0-9_.-]+)"')
PY_I18N_DEFINED_KEY_PATTERN = re.compile(r'"([a-zA-Z0-9_.-]+)"\s*:\s*"')
PY_I18N_USED_KEY_PATTERN = re.compile(r'tr\("([a-zA-Z0-9_.-]+)"')


def _repo_root_from_script() -> Path:
    # tools/ci/check_i18n_keys.py -> repo root is parents[2]
    return Path(__file__).resolve().parents[2]


def _load_json_keys(path: Path) -> set[str]:
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    if not isinstance(data, dict):
        raise ValueError(f"Expected JSON object in {path}")
    return {str(k) for k in data.keys()}


def _extract_gui_used_keys(gui_root: Path) -> set[str]:
    keys: set[str] = set()
    for path in gui_root.rglob("*.xaml"):
        text = path.read_text(encoding="utf-8")
        keys.update(match.group(1) for match in GUI_XAML_KEY_PATTERN.finditer(text))
    for path in gui_root.rglob("*.cs"):
        text = path.read_text(encoding="utf-8")
        keys.update(match.group(1) for match in GUI_CS_KEY_PATTERN.finditer(text))
    return keys


def _extract_python_defined_keys(i18n_py_path: Path) -> set[str]:
    text = i18n_py_path.read_text(encoding="utf-8")
    return {match.group(1) for match in PY_I18N_DEFINED_KEY_PATTERN.finditer(text)}


def _extract_python_used_keys(py_root: Path) -> set[str]:
    keys: set[str] = set()
    for path in py_root.rglob("*.py"):
        text = path.read_text(encoding="utf-8")
        keys.update(match.group(1) for match in PY_I18N_USED_KEY_PATTERN.finditer(text))
    return keys


def _format_key_block(title: str, keys: set[str]) -> str:
    lines = [title]
    for key in sorted(keys):
        lines.append(f"  - {key}")
    return "\n".join(lines)


def run(repo_root: Path) -> int:
    gui_root = repo_root / "gui" / "PixivGetterGui"
    py_root = repo_root / "src" / "pixiv_getter"
    ja_json = gui_root / "Resources" / "i18n" / "ja.json"
    en_json = gui_root / "Resources" / "i18n" / "en.json"
    py_i18n = py_root / "i18n.py"

    ja_keys = _load_json_keys(ja_json)
    en_keys = _load_json_keys(en_json)
    gui_dict_keys = ja_keys | en_keys

    gui_used_keys = _extract_gui_used_keys(gui_root)
    py_defined_keys = _extract_python_defined_keys(py_i18n)
    py_used_keys = _extract_python_used_keys(py_root)

    missing_in_gui_dict = gui_used_keys - gui_dict_keys
    missing_in_ja = en_keys - ja_keys
    missing_in_en = ja_keys - en_keys
    missing_in_py_i18n = py_used_keys - py_defined_keys

    print("=== i18n key check ===")
    print(f"GUI used keys: {len(gui_used_keys)}")
    print(f"GUI dict keys (ja|en): {len(gui_dict_keys)}")
    print(f"Python used tr() keys: {len(py_used_keys)}")
    print(f"Python i18n defined keys: {len(py_defined_keys)}")

    failures: list[str] = []

    if missing_in_gui_dict:
        failures.append(_format_key_block("Missing GUI dictionary keys:", missing_in_gui_dict))
    if missing_in_ja:
        failures.append(_format_key_block("Keys missing in ja.json:", missing_in_ja))
    if missing_in_en:
        failures.append(_format_key_block("Keys missing in en.json:", missing_in_en))
    if missing_in_py_i18n:
        failures.append(_format_key_block("Missing Python i18n keys:", missing_in_py_i18n))

    if failures:
        print()
        for block in failures:
            print(block)
            print()
        return 1

    print("All i18n key checks passed.")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="Validate i18n key consistency for GUI and Python CLI.")
    parser.add_argument("--repo-root", type=Path, default=_repo_root_from_script())
    args = parser.parse_args()
    return run(args.repo_root.resolve())


if __name__ == "__main__":
    sys.exit(main())
