# Quest 3 APK builds in GitLab

Every push to `main`, including a completed merge into `main`, runs the
pipeline in `.gitlab-ci.yml`. Branch pushes, tags, and unmerged merge requests
do not start it. You can also select **Build > Pipelines > New pipeline** with
`main` to retry setup without another commit.

The build uses `unityci/editor:6000.6.0f1-android-3`, matching the editor version
committed on main. Update `UNITY_VERSION` in the YAML whenever
`ProjectSettings/ProjectVersion.txt` changes and confirm that the corresponding
GameCI Android image exists.

## Required setup

In **Settings > CI/CD > Variables**, add the following variables with environment
scope `*`. Mark credentials **Masked and hidden** and **Protected**; ensure
`main` is a protected branch so its jobs can access them. Never commit credentials.

| Variable | Type | Value |
| --- | --- | --- |
| `UNITY_EMAIL` | Variable | Email of the Unity account licensed for the CI build |
| `UNITY_PASSWORD` | Variable | That account's password |
| `UNITY_SERIAL` | Variable | Unity license serial usable for automated activation |

[GameCI's current GitLab activation guide](https://game.ci/docs/gitlab/activation/)
covers Personal and paid license serial setup. Account credentials alone do not
supply a license. Floating license servers need a separate activation integration.
The build returns the activated license in `after_script`, including after a
failed build.

The lightweight `check_unity_setup` job lists missing variable names before the
large Unity image is downloaded. It checks presence, not whether credentials
are accepted by Unity.

Enable GitLab-hosted Linux runners with available compute quota in
**Settings > CI/CD > Runners**. The Unity job requests
`saas-linux-medium-amd64` (4 vCPU / 16 GB). For a self-managed Linux Docker
runner, replace that tag with your runner's tag and provide enough RAM, disk,
network access, and a job timeout of at least two hours. The image includes Unity,
Android SDK/NDK, OpenJDK, and Git LFS; no local Unity installation is needed on a
Docker runner.

Unity 6.6+ also requires at least 1025 MiB available in `/dev/shm`.
The script enlarges this container-local mount to 2 GiB on GitLab's privileged
`saas-linux-*` runners. For an unprivileged self-managed Docker runner, set
`shm_size = 2147483648` under `[runners.docker]` in the runner's `config.toml`
before starting the job; the script then uses that allocation without remounting.
See [GitLab's hosted runner configuration](https://docs.gitlab.com/ci/runners/hosted_runners/linux/#docker-in-docker-support)
and [runner shared memory settings](https://docs.gitlab.com/runner/configuration/advanced-configuration/#the-runnersdocker-section).

## APK behavior

The build entry point is `Assets/Editor/QuestApkBuild.cs`. It builds the enabled
scenes from `EditorBuildSettings`, in order, for Android ARM64 with IL2CPP.
Existing Quest/OpenXR, package identifier, and Android API settings are retained.
The output is a single APK, with Android version code `CI_PIPELINE_IID`.

This is a **development APK for sideloading**. The existing Pipecat build policy
requires development mode for its HTTP LAN connection. CI switches the packaged
voice template to LAN mode and restores the source asset afterward.
`PIPECAT_LAN_SERVER_ADDRESS` defaults to **192.168.1.100 as a placeholder**.
Set that non-secret CI/CD variable to the voice laptop's private IPv4 address,
without a scheme, port, or path. The headset's voice settings menu can change
the address after installation. The laptop service must be running and reachable
on the same LAN for voice to connect.

Unity's development signing works without providing an Android keystore or
Meta account credentials. Ephemeral runners may generate different development
keys, so updating an existing headset installation can require uninstalling it
first (which deletes app data). For a stable signing identity, configure all four
optional variables:

| Variable | Type | Value |
| --- | --- | --- |
| `ANDROID_KEYSTORE_BASE64` | Variable | Base64-encoded binary keystore, on one line |
| `ANDROID_KEYSTORE_PASSWORD` | Variable | Keystore password |
| `ANDROID_KEY_ALIAS` | Variable | Signing key alias |
| `ANDROID_KEY_ALIAS_PASSWORD` | Variable | Signing key password |

Generate `ANDROID_KEYSTORE_BASE64` locally with `base64 -w 0 your.keystore`
(Linux) or `[Convert]::ToBase64String([IO.File]::ReadAllBytes("your.keystore"))`
(PowerShell), and paste it directly into GitLab's variable editor. Mark the
base64 value and passwords masked/hidden and protected. CI decodes the keystore
into a private temporary file outside the repository and artifacts.

A release/store build also requires changing the existing voice HTTP policy
and endpoint; custom signing alone does not change that policy.

## Download and install

Open the latest successful `main` pipeline and download the
`build_quest_apk` job artifacts:

- `Builds/Android/SeaWolf-Quest3.apk`
- `Builds/Android/SeaWolf-Quest3.apk.sha256`
- `Builds/Android/build-info.txt`
- `Logs/quest-build.log` (also uploaded after build failures)

Artifacts expire after 14 days. If the APK exceeds your project's artifact upload
limit, a GitLab administrator must raise that limit. Imported assets and Gradle
dependencies are cached to speed up later runs.

With Quest Developer Mode enabled, install using Meta Quest Developer Hub or:

```sh
adb install -r SeaWolf-Quest3.apk
```

Launch it from the headset's **Unknown Sources** app list. The pipeline creates
the APK; it does not deploy to a connected headset or publish to the Meta store.
