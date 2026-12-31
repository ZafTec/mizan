#!/usr/bin/env bash
# sign.sh <bundle>: signs an app bundle in place with the upload key, which comes from the environment:
# MIZAN_KEYSTORE_BASE64, MIZAN_KEYSTORE_PASSWORD (also the password of the key) and MIZAN_KEY_ALIAS.
set -euo pipefail

bundle=$1
for name in MIZAN_KEYSTORE_BASE64 MIZAN_KEYSTORE_PASSWORD MIZAN_KEY_ALIAS; do
  [ -n "${!name:-}" ] || { echo "::error::$name is missing in the environment \"play\"."; exit 1; }
done

keystore=$(mktemp)
trap 'rm -f "$keystore"' EXIT
base64 --decode <<< "$MIZAN_KEYSTORE_BASE64" > "$keystore"

if ! said=$(jarsigner -keystore "$keystore" -storepass:env MIZAN_KEYSTORE_PASSWORD -keypass:env MIZAN_KEYSTORE_PASSWORD \
  -sigalg SHA256withRSA -digestalg SHA-256 "$bundle" "$MIZAN_KEY_ALIAS" 2>&1); then
  echo "::error::Signing failed. Check the keystore, its password and the key name. $(tail -n 1 <<< "$said")"
  exit 1
fi

# jarsigner also succeeds for a bundle with no signature, so its words count.
[[ $(jarsigner -verify "$bundle") == *"jar verified"* ]] || { echo "::error::The bundle is not signed."; exit 1; }
echo "Signed $(basename "$bundle")."
