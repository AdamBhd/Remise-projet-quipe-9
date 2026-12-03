#!/usr/bin/env bash
set -euo pipefail
# Do not enable shell tracing: activation arguments contain credentials.
set +x

run_unity() {
  xvfb-run --auto-servernum --server-args="-screen 0 640x480x24" \
    unity-editor -batchmode -nographics "$@"
}

if [[ "${1:-}" == "return-license" ]]; then
  if [[ -f Temp/ci-license-activation-attempted ]]; then
    if ! timeout 120s xvfb-run --auto-servernum unity-editor \
      -batchmode -nographics -quit -returnlicense \
      -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -logFile /dev/stdout; then
      echo "Unity license return failed; check the account's activated machines."
    fi
  fi
  exit 0
fi

sh ci/check-unity-setup.sh
if [[ -n "${ANDROID_KEYSTORE_BASE64:-}" ]]; then
  umask 077
  ANDROID_KEYSTORE_FILE=$(mktemp)
  export ANDROID_KEYSTORE_FILE
  printf '%s' "$ANDROID_KEYSTORE_BASE64" | base64 --decode > "$ANDROID_KEYSTORE_FILE"
fi
mkdir -p Builds/Android Logs Temp

sh ci/prepare-unity-container.sh
# GitLab already installs checkout hooks; preserve them while configuring LFS.
git lfs install --local --skip-repo
git lfs pull
git lfs fsck

# Use a blank project for activation; import the game only after licensing succeeds.
activation_project=$(mktemp -d)
mkdir -p "$activation_project/Assets"
touch Temp/ci-license-activation-attempted
run_unity -quit -projectPath "$activation_project" \
  -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -serial "$UNITY_SERIAL" \
  -logFile /dev/stdout

run_unity -quit -projectPath "$CI_PROJECT_DIR" -buildTarget Android \
  -executeMethod QuestApkBuild.Build -logFile /dev/stdout 2>&1 | tee Logs/quest-build.log

# Never report success if Unity exited without producing an APK.
test -s Builds/Android/SeaWolf-Quest3.apk
sha256sum Builds/Android/SeaWolf-Quest3.apk > Builds/Android/SeaWolf-Quest3.apk.sha256
