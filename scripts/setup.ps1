# One-time per-machine setup (Windows). Safe to re-run.  Usage: ./scripts/setup.ps1
$ErrorActionPreference = "Stop"
Set-Location (git rev-parse --show-toplevel)
if (-not (Get-Command git-lfs -ErrorAction SilentlyContinue)) { throw "Install Git LFS first: https://git-lfs.com" }
git lfs install --local
git config core.hooksPath .githooks
git config pull.rebase true
git config rebase.autoStash true
git config merge.ff only
git config fetch.prune true
$uym = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Data\Tools\UnityYAMLMerge.exe" -ErrorAction SilentlyContinue | Select-Object -Last 1
if ($uym) {
  git config merge.unityyamlmerge.name "Unity SmartMerge"
  git config merge.unityyamlmerge.driver "`"$($uym.FullName)`" merge -p %O %B %A %A"
  git config merge.unityyamlmerge.recursive binary
  Write-Host "UnityYAMLMerge: $($uym.FullName)"
} else { Write-Host "UnityYAMLMerge not found; set it up manually (see README)." }
Write-Host "Setup done. Next: open the project in Unity 6000.6.10f1, then Tools > MCP Unity."
