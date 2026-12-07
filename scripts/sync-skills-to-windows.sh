#!/usr/bin/env bash
# Copy Claude Code skills from WSL to Windows, so the Windows Claude Code sees the same skills.
#
#   user level:    WSL ~/.claude/skills/<skill>        -> Windows %USERPROFILE%\.claude\skills\<skill>
#   project level: WSL ~/Gaku/.claude/skills/<skill>   -> Windows Gaku clone\.claude\skills\<skill>
#
# Only folders that contain a SKILL.md are copied; *-workspace folders (eval runs), the
# account-managed "synced" folder and .git folders are skipped. Skills that exist only on
# Windows are never touched. Hardcoded WSL skill paths (e.g. /home/nam/.claude/skills/...)
# inside the copied .md files are rewritten to the Windows path.
#
# Must run inside WSL. From the Windows clone:   wsl -d Ubuntu bash scripts/sync-skills-to-windows.sh
#
# Usage: scripts/sync-skills-to-windows.sh [--dry-run] [--delete]
#   --dry-run   show what would be copied, change nothing
#   --delete    also delete files inside a copied skill that no longer exist in WSL
#
# Overrides (env): WSL_REPO (default ~/Gaku), WIN_HOME (default: Windows %USERPROFILE%),
#                  WIN_REPO (default: HOST_SYSTEM_REPO from $WSL_REPO/.env, else $WIN_HOME/Desktop/Gaku)
set -euo pipefail

log()  { echo "[$(date +%H:%M:%S)] $*"; }
ok()   { echo "  [OK]   $*"; }
fail() { echo "  [FAIL] $*"; FAILED=1; }
warn() { echo "  [WARN] $*"; }

DRY_RUN=0
DELETE=0
for arg in "$@"; do
  case "$arg" in
    --dry-run) DRY_RUN=1 ;;
    --delete)  DELETE=1 ;;
    -h|--help) sed -n '2,22p' "$0"; exit 0 ;;
    *) echo "ERROR: unknown argument '$arg' (see --help)" >&2; exit 2 ;;
  esac
done

# --- Step 1: resolve paths ---------------------------------------------------
log "Step 1: Resolving WSL and Windows paths"

grep -qi microsoft /proc/version 2>/dev/null \
  || { echo "ERROR: this script must run inside WSL" >&2; exit 1; }
command -v rsync >/dev/null || { echo "ERROR: rsync not installed (sudo apt install rsync)" >&2; exit 1; }

WSL_REPO=${WSL_REPO:-$HOME/Gaku}
if [[ -z "${WIN_HOME:-}" ]]; then
  win_profile=$(cd /mnt/c && cmd.exe /c 'echo %USERPROFILE%' 2>/dev/null | tr -d '\r')
  [[ -n "$win_profile" ]] || { echo "ERROR: could not read %USERPROFILE%; set WIN_HOME" >&2; exit 1; }
  WIN_HOME=$(wslpath -u "$win_profile")
fi
if [[ -z "${WIN_REPO:-}" ]]; then
  if [[ -f "$WSL_REPO/.env" ]]; then
    WIN_REPO=$(grep -E '^HOST_SYSTEM_REPO=' "$WSL_REPO/.env" | tail -1 | cut -d= -f2- | tr -d '"'"'"'\r' || true)
  fi
  WIN_REPO=${WIN_REPO:-$WIN_HOME/Desktop/Gaku}
fi

# "source dir|target dir|label"
PAIRS=(
  "$(readlink -f "$HOME/.claude/skills")|$WIN_HOME/.claude/skills|user"
  "$WSL_REPO/.claude/skills|$WIN_REPO/.claude/skills|project"
)

for pair in "${PAIRS[@]}"; do
  IFS='|' read -r src dst label <<<"$pair"
  [[ -d "$src" ]] || { echo "ERROR: $label source not found: $src" >&2; exit 1; }
  [[ -d "$(dirname "$dst")" ]] || { echo "ERROR: $label target parent not found: $(dirname "$dst")" >&2; exit 1; }
  echo "  $label: $src -> $dst"
done
[[ $DRY_RUN -eq 1 ]] && echo "  (dry run: nothing will be changed)"

# Skill folders = direct children with a SKILL.md, minus workspaces and the synced folder.
list_skills() {
  local src=$1 d name
  for d in "$src"/*/; do
    name=$(basename "$d")
    [[ "$name" == synced || "$name" == *-workspace ]] && continue
    [[ -f "$d/SKILL.md" ]] && echo "$name"
  done
}

RSYNC_OPTS=(-rLt --exclude=.git --exclude=__pycache__)
[[ $DELETE -eq 1 ]] && RSYNC_OPTS+=(--delete)
[[ $DRY_RUN -eq 1 ]] && RSYNC_OPTS+=(--dry-run --itemize-changes)

# --- Step 2: copy ------------------------------------------------------------
declare -A COPIED   # label -> space separated skill names
step=2
for pair in "${PAIRS[@]}"; do
  IFS='|' read -r src dst label <<<"$pair"
  log "Step $step: Copying $label-level skills"
  step=$((step + 1))

  # Paths a copied skill may use to reference its siblings, rewritten to the Windows target.
  win_dst=$(wslpath -m "$dst")
  from_paths=("$src" "$HOME/.claude/skills")
  [[ $label == project ]] && from_paths=("$src")

  names=()
  while IFS= read -r name; do names+=("$name"); done < <(list_skills "$src")
  [[ ${#names[@]} -gt 0 ]] || { warn "no skills found in $src"; continue; }

  for name in "${names[@]}"; do
    [[ $DRY_RUN -eq 0 ]] && mkdir -p "$dst/$name"
    # Skip files whose only difference is CRLF (git autocrlf checkouts on Windows),
    # so unchanged tracked files are not rewritten.
    same_list=$(mktemp)
    if [[ -d "$dst/$name" ]]; then
      (cd -L "$src/$name" && find -L . -type f -not -path './.git/*' -print0) |
        while IFS= read -r -d '' rel; do
          [[ -f "$dst/$name/$rel" ]] || continue
          cmp -s <(tr -d '\r' < "$src/$name/$rel") <(tr -d '\r' < "$dst/$name/$rel") \
            && echo "/${rel#./}"
        done > "$same_list"
    fi
    rsync "${RSYNC_OPTS[@]}" --exclude-from="$same_list" "$src/$name/" "$dst/$name/" \
      || { echo "ERROR: rsync failed for $label skill '$name'" >&2; rm -f "$same_list"; exit 1; }
    rm -f "$same_list"

    if [[ $DRY_RUN -eq 0 ]]; then
      while IFS= read -r -d '' f; do
        for p in "${from_paths[@]}"; do
          grep -qF "$p/" "$f" && sed -i "s|$p/|$win_dst/|g" "$f"
        done
      done < <(find "$dst/$name" -type f -name '*.md' -print0)
    fi
    echo "  copied $name"
  done
  COPIED[$label]="${names[*]}"
done

# --- Result ------------------------------------------------------------------
echo ""
echo "=== Result ==="
if [[ $DRY_RUN -eq 1 ]]; then
  echo "  dry run: no checks (nothing was copied)"
  exit 0
fi

FAILED=0
for pair in "${PAIRS[@]}"; do
  IFS='|' read -r src dst label <<<"$pair"
  for name in ${COPIED[$label]:-}; do
    s=$(find -L "$src/$name" -type f -not -path '*/.git/*' -not -path '*/__pycache__/*' | wc -l)
    t=$(find "$dst/$name" -type f -not -path '*/.git/*' -not -path '*/__pycache__/*' | wc -l)
    if [[ ! -f "$dst/$name/SKILL.md" ]]; then
      fail "$label/$name: SKILL.md missing on Windows"
    elif [[ $DELETE -eq 1 && $s -ne $t ]] || [[ $t -lt $s ]]; then
      fail "$label/$name: $t files on Windows, $s in WSL"
    else
      ok "$label/$name ($t files)"
    fi
  done
  # Leftover Linux-only paths will not resolve on Windows.
  leftovers=$(grep -rlE '/home/[a-z_][a-z0-9_-]*/' --include='*.md' \
                $(for n in ${COPIED[$label]:-}; do echo "$dst/$n"; done) 2>/dev/null || true)
  for f in $leftovers; do
    warn "$label: Linux path still referenced in $(wslpath -w "$f"): $(grep -ohE '/home/[^ )`"]*' "$f" | sort -u | tr '\n' ' ')"
  done
done

if [[ $FAILED -eq 0 ]]; then
  echo "All skills copied. Restart Claude Code on Windows (or run /skills) to pick them up."
else
  echo "Some skills failed to copy; see [FAIL] lines above." >&2
  exit 1
fi
