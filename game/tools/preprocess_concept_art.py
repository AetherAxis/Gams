#!/usr/bin/env python3
"""概念图 → 游戏资源预处理（幂等，可重复执行）。

规则见 故事/地图建模方案.md §3.3：
  - 源图：故事/概念图/01~09 *.png（保持不动）
  - 输出：assets/river/river_01_full.webp ~ river_09_full.webp（最长边 1280、WebP q=82）
          + cow_shed_patch.webp（05 图裁出的羽化灵牛棚贴片）
  - 图像编解码交给 Godot 4 的 Image API（不依赖 Pillow）。

用法：
    python tools/preprocess_concept_art.py
环境变量 GODOT 可指定 Godot 可执行文件路径。
"""
from __future__ import annotations

import glob
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ASSET_DIR = ROOT / "assets" / "river"
MAX_TOTAL_BYTES = 5 * 1024 * 1024


def find_godot() -> str:
    env = os.environ.get("GODOT")
    if env and Path(env).exists():
        return env
    for name in ("godot", "godot4", "Godot_v4.8-stable_win64_console", "Godot_v4.8-stable_win64"):
        found = shutil.which(name)
        if found:
            return found
    patterns = [
        str(Path.home() / "AppData/Local/Microsoft/WinGet/Packages/GodotEngine.GodotEngine_*/*console.exe"),
        str(Path.home() / "AppData/Local/Microsoft/WinGet/Packages/GodotEngine.GodotEngine_*/*.exe"),
        "/usr/local/bin/godot*",
        "/usr/bin/godot*",
    ]
    for pat in patterns:
        hits = sorted(glob.glob(pat))
        if hits:
            return hits[0]
    raise SystemExit("找不到 Godot 可执行文件；请设置环境变量 GODOT 指向 Godot 4.8。")


def main() -> int:
    godot = find_godot()
    cmd = [godot, "--headless", "--path", str(ROOT), "--script", "res://tools/preprocess_concept_art.gd"]
    print("run:", " ".join(cmd))
    proc = subprocess.run(cmd)
    if proc.returncode != 0:
        return proc.returncode
    files = sorted(ASSET_DIR.glob("*.webp"))
    total = sum(p.stat().st_size for p in files)
    print(f"assets/river: {len(files)} files, {total / 1024:.1f} KiB ({total / 1024 / 1024:.2f} MiB)")
    for p in files:
        print(f"  {p.name:24s} {p.stat().st_size / 1024:7.1f} KiB")
    if total > MAX_TOTAL_BYTES:
        print(f"ERROR: assets/river total {total} > 5 MiB", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
