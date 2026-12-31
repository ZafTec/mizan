#!/usr/bin/env bash
# upload.sh <signed bundle> <release name>: puts a bundle on the internal testing track of Google Play, and on no other.
# PLAY_TOKEN is an access token for the Play Developer API. PLAY_RELEASE_STATUS is "completed" (testers get it)
# or "draft" (someone rolls it out in Play Console), which Google asks for until the app itself is out of draft.
set -euo pipefail

bundle=$1 name=$2
host=${PLAY_API:-https://androidpublisher.googleapis.com}
app=androidpublisher/v3/applications/com.zaftech.mizan

# Nothing changes on Google Play before the last call, so a failure on the way leaves it as it was.
call() {
  local method=$1 path=$2; shift 2
  local answer code
  answer=$(curl --silent --show-error --max-time 600 --request "$method" --write-out '\n%{http_code}' \
    --header @<(printf 'Authorization: Bearer %s' "$PLAY_TOKEN") "$@" "$host/$path")
  code=${answer##*$'\n'} answer=${answer%$'\n'*}
  if [[ $code != 2* ]]; then
    echo "::error::Google Play answered $code: $(jq -r '.error.message // "no reason given"' <<< "$answer" 2> /dev/null || echo "no reason given")" >&2
    return 1
  fi
  printf '%s' "$answer"
}
json=(--header 'Content-Type: application/json')

edit=$(call POST "$app/edits" "${json[@]}" --data '{}' | jq -er .id)
version=$(call POST "upload/$app/edits/$edit/bundles?uploadType=media" \
  --header 'Content-Type: application/octet-stream' --data-binary "@$bundle" | jq -er .versionCode)
# Google's guide calls the internal testing track "qa", and its API has long answered with "internal".
track=$(call GET "$app/edits/$edit/tracks" | jq -er '[.tracks[].track | select(. == "internal" or . == "qa")][0]')
release=$(jq -n --arg track "$track" --arg name "$name" --arg version "$version" --arg status "${PLAY_RELEASE_STATUS:-completed}" \
  '{track: $track, releases: [{name: $name, versionCodes: [$version], status: $status}]}')
call PUT "$app/edits/$edit/tracks/$track" "${json[@]}" --data "$release" > /dev/null
call POST "$app/edits/$edit:commit" "${json[@]}" --data '' > /dev/null
echo "$name (version code $version) is on the track \"$track\" as ${PLAY_RELEASE_STATUS:-completed}."
