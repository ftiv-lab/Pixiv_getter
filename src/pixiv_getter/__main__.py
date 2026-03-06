import sys
import io

# Windows コンソールでの日本語文字化け防止
if sys.platform == "win32" and hasattr(sys.stdout, "buffer"):
    sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")
    sys.stderr = io.TextIOWrapper(sys.stderr.buffer, encoding="utf-8", errors="replace")

from .getter import main


if __name__ == "__main__":
    raise SystemExit(main())

