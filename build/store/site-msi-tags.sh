#!/usr/bin/env bash
# 사이트에 올려 둘 MSI의 릴리스 태그를 한 줄에 하나씩 찍는다 (.github/workflows/pages.yml이 부른다).
#   1) 최근 릴리스 3개
#   2) Store(Foldy Desktop)에 최근에 낸 버전 4개: 지금 공개된 버전과 심사 중인 버전
# Store는 우리가 낸 주소에서 MSI를 받으므로, 공개 중이거나 심사 중인 버전의 MSI가 사이트에서 사라지면 안 된다 (docs/store.md).
# 낸 버전은 submit-desktop.ps1이 남긴 알림 표시(::notice title=Store submission::번호 (Foldy Desktop 1.2.3))에서 읽는다.
# 목록을 못 읽으면 실패로 끝난다: 그때는 사이트를 새로 올리지 않아 예전 사이트와 MSI가 그대로 남는다.
#
# 필요한 것: gh (GH_TOKEN, actions: read), GITHUB_REPOSITORY
set -euo pipefail
repo="${GITHUB_REPOSITORY:?}"
recent="${RECENT_RELEASES:-3}"
submitted="${STORE_SUBMISSIONS:-4}"

releases="$(gh api "repos/$repo/releases?per_page=100" --jq '.[] | select(.draft | not) | .tag_name')"
tags="$(head -n "$recent" <<<"$releases")"

runs="$(gh api "repos/$repo/actions/workflows/store.yml/runs?status=completed&per_page=100" --jq '.workflow_runs[].id')"
found=0
for run in $runs; do
  [ "$found" -lt "$submitted" ] || break
  job="$(gh api "repos/$repo/actions/runs/$run/jobs" --jq '.jobs[0].id // empty')"
  [ -n "$job" ] || continue
  note="$(gh api "repos/$repo/check-runs/$job/annotations" --jq '[.[] | select(.title == "Store submission") | .message][0] // empty')"
  if [[ "$note" =~ \(Foldy\ Desktop\ ([0-9]+\.[0-9]+\.[0-9]+)\) ]]; then
    tag="v${BASH_REMATCH[1]}"
    found=$((found + 1))
    echo "Store에 낸 버전: $tag (실행 $run)" >&2
    if grep -qxF "$tag" <<<"$releases"; then tags+=$'\n'"$tag"; else echo "::warning::Store에 낸 $tag 릴리스가 없음" >&2; fi
  fi
done
[ "$found" -gt 0 ] || echo "::warning::Store에 낸 버전을 못 찾음: 최근 릴리스 ${recent}개만 올림" >&2

awk 'NF && !seen[$0]++' <<<"$tags"
