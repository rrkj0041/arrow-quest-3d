#!/usr/bin/env bash
# Re-sign an Android App Bundle with the Play upload key.
# Usage: tools/sign-aab.sh <input.aab> <output.aab> <keystore.jks> <password-file> [alias]
# The input may be debug-signed (Unity build with ARROWQUEST_SIGN_LATER=1); its old
# signature is removed first. Store and key password are both read from <password-file>.
set -euo pipefail
in=$1; out=$2; ks=$3; passfile=$4; alias=${5:-slinqo}
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
cp "$in" "$tmp/bundle.aab"
zip -q -d "$tmp/bundle.aab" 'META-INF/*.SF' 'META-INF/*.RSA' 'META-INF/*.EC' 'META-INF/*.DSA' 'META-INF/MANIFEST.MF' >/dev/null 2>&1 || true
jarsigner -sigalg SHA256withRSA -digestalg SHA-256 \
  -keystore "$ks" -storepass:file "$passfile" -keypass:file "$passfile" \
  -signedjar "$out" "$tmp/bundle.aab" "$alias"
jarsigner -verify "$out" >/dev/null && echo "Signed: $out"
keytool -printcert -jarfile "$out" | grep -E "Owner|SHA256:" | head -3
