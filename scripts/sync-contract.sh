#!/usr/bin/env bash
# Copies CheapHours's public contract into contracts/ and records where it came from.
#
#   scripts/sync-contract.sh [cheaphours-checkout]      (default: ../cheaphours next to this repo)
#
# The copy is taken from the checkout's HEAD commit, not its working tree, so the recorded commit always holds
# exactly the copied bytes (with the line endings CheapHours committed). A checkout whose contract has uncommitted
# changes is refused. Nothing is changed unless every step succeeds.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
src="${1:-$repo_root/../cheaphours}"
repository="${CHEAPHOURS_REPOSITORY:-shakerkamal/cheaphours}"
contract_path="docs/api/openapi.v1.json"
target="$repo_root/contracts/openapi.v1.json"
record="$repo_root/contracts/openapi.v1.source.json"

fail() {
  echo "sync-contract: $*" >&2
  exit 1
}

[[ -f "$src/$contract_path" ]] || fail "no $contract_path in '$src'. Pass the path of a CheapHours checkout."
commit="$(git -C "$src" rev-parse --verify --quiet HEAD)" || fail "'$src' is not a git checkout with a commit."
git -C "$src" diff --quiet HEAD -- "$contract_path" \
  || fail "'$src/$contract_path' has uncommitted changes. Commit or discard them in CheapHours first."

sha256() {
  if command -v sha256sum >/dev/null 2>&1; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi
}

old_commit="none"
if [[ -f "$record" ]]; then
  old_commit="$(sed -n 's/.*"commit": *"\([0-9a-f]*\)".*/\1/p' "$record")"
fi

tmp_contract="$(mktemp "$repo_root/contracts/.openapi.v1.json.XXXXXX")"
tmp_record="$(mktemp "$repo_root/contracts/.openapi.v1.source.json.XXXXXX")"
trap 'rm -f "$tmp_contract" "$tmp_record"' EXIT

git -C "$src" show "HEAD:$contract_path" > "$tmp_contract"
hash="$(sha256 "$tmp_contract")"
printf '{\n  "repository": "%s",\n  "commit": "%s",\n  "path": "%s",\n  "sha256": "%s"\n}\n' \
  "$repository" "$commit" "$contract_path" "$hash" > "$tmp_record"

mv "$tmp_contract" "$target"
mv "$tmp_record" "$record"
trap - EXIT

echo "Synced $contract_path from $repository"
echo "  old commit: $old_commit"
echo "  new commit: $commit"
echo "  sha256:     $hash"
