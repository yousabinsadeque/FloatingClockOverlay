#!/bin/bash
# Point the in-app updater at a published release, then deploy the website.
#   scripts/rollout.sh 1.4.1      offer v1.4.1 to everyone
#   scripts/rollout.sh 1.4.0      pull a bad 1.4.1: nobody else is offered it
# Users already on a newer version stay on it; only the offer changes.
set -euo pipefail
cd "$(dirname "$0")/.."

VERSION="${1:?usage: scripts/rollout.sh <version>}"
TAG="v$VERSION"
REPO=yousabinsadeque/FloatingClockOverlay
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

gh release download "$TAG" -R $REPO -p FloatingClockOverlay.dmg -p FloatingClockOverlay.exe -D "$TMP"

# Pop-up notes per platform: the notes file's first paragraph. Falls back to what
# release.sh saved, then to the GitHub release text (older releases).
NOTES=$(gh release view "$TAG" -R $REPO --json body -q .body)
[ -f "build/release-$VERSION/notes.txt" ] && NOTES=$(cat "build/release-$VERSION/notes.txt")
notes_for() {
  for f in "release-notes/$VERSION-$1.md" "build/release-$VERSION/notes-$1.txt"; do
    [ -f "$f" ] && { cat "$f"; return; }
  done
  echo "$NOTES"
}
MAC_NOTES=$(notes_for mac)
WIN_NOTES=$(notes_for windows)

python3 - "$VERSION" "$TAG" "$MAC_NOTES" "$WIN_NOTES" "$TMP" <<'EOF'
import hashlib, json, sys
version, tag, mac_notes, win_notes, tmp = sys.argv[1:]
base = f"https://github.com/yousabinsadeque/FloatingClockOverlay/releases/download/{tag}/"
def popup(notes):
    return notes.replace("\r\n", "\n").strip().split("\n\n")[0].strip()[:300]
def entry(name, notes):
    sha = hashlib.sha256(open(f"{tmp}/{name}", "rb").read()).hexdigest()
    return {"version": version, "url": base + name, "sha256": sha, "notes": popup(notes)}
json.dump({"mac": entry("FloatingClockOverlay.dmg", mac_notes),
           "windows": entry("FloatingClockOverlay.exe", win_notes)},
          open("firebase-public/update.json", "w"), indent=2, ensure_ascii=False)
EOF

firebase deploy --only hosting --project floating-clock-overlay >/dev/null
git add firebase-public/update.json
git commit -m "Roll out $TAG to the in-app updater" >/dev/null && git push -q origin HEAD || true
echo "✓ Users are now offered $TAG"
