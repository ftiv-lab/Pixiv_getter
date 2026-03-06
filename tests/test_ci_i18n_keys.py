from __future__ import annotations

import importlib.util
from pathlib import Path


def _load_check_i18n_module():
    repo_root = Path(__file__).resolve().parents[1]
    module_path = repo_root / "tools" / "ci" / "check_i18n_keys.py"
    spec = importlib.util.spec_from_file_location("check_i18n_keys", module_path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load module from {module_path}")

    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def test_load_json_keys_accepts_utf8_bom(tmp_path):
    module = _load_check_i18n_module()
    json_path = tmp_path / "ja.json"
    json_path.write_text('{"vm.ready":"ready"}', encoding="utf-8-sig")

    keys = module._load_json_keys(json_path)

    assert keys == {"vm.ready"}
