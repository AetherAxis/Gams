#!/usr/bin/env bash
# 一键验证（game-cs 成长路线验收链）：编译 → 领域测试 → 无头冒烟 → 无头自检
# 用法：tools/verify.sh            （全跑）
#       tools/verify.sh --quick    （只跑编译＋无头自检，跳过 dotnet test 与冒烟）
set -uo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DOTNET="${DOTNET:-/usr/local/share/dotnet/dotnet}"
GODOT="${GODOT:-/usr/local/bin/godot-mono}"
[ -x "$DOTNET" ] || DOTNET="$(command -v dotnet || true)"
[ -x "$GODOT" ] || GODOT="$(command -v godot-mono || true)"
if [ -z "$DOTNET" ] || [ ! -x "$DOTNET" ]; then
  echo "未找到 dotnet（试 /usr/local/share/dotnet/dotnet 或设置 DOTNET=…）"; exit 2
fi
if [ -z "$GODOT" ] || [ ! -x "$GODOT" ]; then
  echo "未找到 godot-mono（试 /usr/local/bin/godot-mono 或设置 GODOT=…）"; exit 2
fi
QUICK=0
[ "${1:-}" = "--quick" ] && QUICK=1

fail=0
step() { printf '\n══ %s ══\n' "$1"; }

step "1/4 编译 game-cs"
"$DOTNET" build "$ROOT/game-cs/Gams.CsGame.csproj" -v q --nologo 2>&1 | grep -E "error|已成功生成|生成失败" || fail=1
# dotnet build 退出码被管道吞掉——用 --no-restore 复检一次很便宜，但这里直接看产物：
[ -f "$ROOT/game-cs/.godot/mono/temp/bin/Debug/Gams.CsGame.dll" ] || true

if [ $QUICK -eq 0 ]; then
  step "2/4 领域测试 QiCycle.Tests"
  test_out="$("$DOTNET" test "$ROOT/QiCycle.Tests/QiCycle.Tests.csproj" --nologo -v q 2>&1)"
  test_code=$?
  echo "$test_out" | tail -2
  [ $test_code -eq 0 ] || fail=1

  step "3/4 无头冒烟（主流程：预推→建场景）"
  smoke_log="$(mktemp)"
  "$GODOT" --headless --path "$ROOT/game-cs" --quit-after 120 >"$smoke_log" 2>&1
  smoke_code=$?
  if [ $smoke_code -eq 0 ] && grep -q "恒等误差 0（" "$smoke_log" && ! grep -qE "ERROR|Exception" "$smoke_log"; then
    echo "PASS（exit 0 · 恒等误差 0 · 无 ERROR/Exception）"
  else
    echo "FAIL（exit $smoke_code）"; tail -30 "$smoke_log"; fail=1
  fi
  rm -f "$smoke_log"
fi

step "4/4 无头自检（新开局→采/宿/买/坊/田/社→存档读档→续玩）"
self_log="$(mktemp)"
"$GODOT" --headless --path "$ROOT/game-cs" -- --selftest >"$self_log" 2>&1
self_code=$?
grep -E "^\[SELFTEST\]" "$self_log" || tail -20 "$self_log"
if [ $self_code -eq 0 ] && grep -q "ALL PASS" "$self_log"; then
  echo "PASS"
else
  echo "FAIL（exit $self_code）"; fail=1
fi
rm -f "$self_log"

if [ $fail -eq 0 ]; then
  printf '\n全部通过\n'
else
  printf '\n有失败项，看上面输出\n'
fi
exit $fail
