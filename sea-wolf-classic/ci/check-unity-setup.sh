#!/usr/bin/env sh
set -eu

failed=0
for variable in UNITY_EMAIL UNITY_PASSWORD UNITY_SERIAL; do
  # The variable names are fixed above; never print their values.
  eval 'value=${'"$variable"':-}'
  if [ -z "$value" ]; then
    echo "Missing GitLab CI/CD variable: $variable"
    failed=1
  fi
done

project_version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt | tr -d '\r')
if [ "$project_version" != "${UNITY_VERSION:-}" ]; then
  echo "UNITY_VERSION must match ProjectSettings/ProjectVersion.txt ($project_version)."
  failed=1
fi

signing_count=0
for variable in ANDROID_KEYSTORE_BASE64 ANDROID_KEYSTORE_PASSWORD ANDROID_KEY_ALIAS ANDROID_KEY_ALIAS_PASSWORD; do
  eval 'value=${'"$variable"':-}'
  if [ -n "$value" ]; then
    signing_count=$((signing_count + 1))
  fi
done
if [ "$signing_count" -ne 0 ] && [ "$signing_count" -ne 4 ]; then
  echo "Custom signing requires all four ANDROID_KEYSTORE_* / ANDROID_KEY_ALIAS* variables."
  failed=1
fi
if [ -n "${ANDROID_KEYSTORE_BASE64:-}" ] && ! printf '%s' "$ANDROID_KEYSTORE_BASE64" | base64 -d >/dev/null 2>&1; then
  echo "ANDROID_KEYSTORE_BASE64 is not valid base64."
  failed=1
fi

if [ "$failed" -ne 0 ]; then
  echo "See Docs/quest-apk-ci.md. Configure the missing variables, then run the main pipeline again."
  exit 1
fi
echo "Unity CI configuration is present; license activation is checked in the build job."
