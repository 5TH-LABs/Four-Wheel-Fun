#!/usr/bin/env bash
# One-time per-machine setup. Safe to re-run.  Usage: ./scripts/setup.sh
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

command -v git-lfs >/dev/null || { echo "Install Git LFS first: https://git-lfs.com"; exit 1; }
git lfs install --local

git config core.hooksPath .githooks          # strips AI co-author trailers
git config pull.rebase true                  # linear history
git config rebase.autoStash true
git config merge.ff only
git config fetch.prune true
chmod +x .githooks/* scripts/*.sh 2>/dev/null || true

# Unity smart merge driver (optional but recommended)
UYM=""
for c in "${UNITY_PATH:-}" "$HOME"/Unity/Hub/Editor/*/Editor/Data/Tools/UnityYAMLMerge \
         "/Applications/Unity/Hub/Editor/"*/Unity.app/Contents/Tools/UnityYAMLMerge; do
  [ -x "${c:-/nonexistent}" ] && UYM="$c"
done
if [ -n "$UYM" ]; then
  git config merge.unityyamlmerge.name "Unity SmartMerge"
  git config merge.unityyamlmerge.driver "\"$UYM\" merge -p %O %B %A %A"
  git config merge.unityyamlmerge.recursive binary
  echo "UnityYAMLMerge: $UYM"
else
  echo "UnityYAMLMerge not found (set UNITY_PATH to the Editor/Data/Tools/UnityYAMLMerge binary to enable)."
fi
echo "Setup done. Next: open the project in Unity 6000.6.10f1, then Tools > MCP Unity and click your AI's button."
