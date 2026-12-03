using System;
using System.Collections;
using Unity.WebRTC;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace SeaWolf.Voice
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class PipecatMicrophone : MonoBehaviour
    {
        internal const double CapturePrerollSeconds = 0.05;
        private AudioSource source;
        private AudioClip clip;
        private string device;
#if UNITY_ANDROID && !UNITY_EDITOR
        private bool permissionRequested;
        private bool permissionPending;
        private double permissionDeadline;
        private PermissionCallbacks permissionCallbacks;
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        private bool permissionRequested;
        private AsyncOperation permissionOperation;
#endif
        public AudioStreamTrack Track { get; private set; }
        public bool IsPrepared { get; private set; }
        public string ErrorCode { get; private set; }
        public bool PermanentFailure { get; private set; }
        public bool IsRecording
        {
            get
            {
                try { return IsPrepared && !string.IsNullOrEmpty(device) && Microphone.IsRecording(device); }
                catch (Exception) { return false; }
            }
        }
        private int CapturePosition()
        {
            try { return string.IsNullOrEmpty(device) ? -1 : Microphone.GetPosition(device); }
            catch (Exception) { return -1; }
        }

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 1f;
            // Capture runs in this source's audio filter; a muted arcade (AudioListener.volume = 0) must not stop it.
            source.ignoreListenerVolume = true;
        }

        public IEnumerator Prepare(PipecatClientConfig config)
        {
            Release();
            ErrorCode = null;
            PermanentFailure = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                // Android can pause the app while its permission dialog is open. A resumed
                // Prepare must wait for that request instead of treating it as a denial.
                if (!permissionRequested && !RequestAndroidPermission()) yield break;
                while (permissionPending && Time.realtimeSinceStartupAsDouble < permissionDeadline) yield return null;
                permissionPending = false;
                if (!Permission.HasUserAuthorizedPermission(Permission.Microphone)) { Fail("microphone.permission", true); yield break; }
            }
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                if (!permissionRequested)
                {
                    try
                    {
                        permissionOperation = Application.RequestUserAuthorization(UserAuthorization.Microphone);
                        permissionRequested = true;
                    }
                    catch (Exception) { Fail("microphone.permission-request", false); }
                    if (ErrorCode != null) yield break;
                }
                if (permissionOperation != null && !permissionOperation.isDone) yield return permissionOperation;
                if (!Application.HasUserAuthorization(UserAuthorization.Microphone)) { Fail("microphone.permission", true); yield break; }
            }
#endif
            string[] devices = null;
            try { devices = Microphone.devices; }
            catch (Exception) { Fail("microphone.enumeration", false); }
            if (devices == null) yield break;
            if (devices.Length == 0) { Fail("microphone.missing", false); yield break; }
            device = string.IsNullOrWhiteSpace(config.microphoneDeviceName) ? devices[0] : config.microphoneDeviceName;
            if (Array.IndexOf(devices, device) < 0) { Fail("microphone.device-not-found", false); yield break; }
            try
            {
                Microphone.GetDeviceCaps(device, out int minimum, out int maximum);
                int frequency = maximum > 0 ? Math.Min(Math.Max(48000, minimum), maximum) : 48000;
                clip = Microphone.Start(device, true, 1, frequency);
            }
            catch (Exception) { Fail("microphone.start", false); }
            if (clip == null) { Fail("microphone.start", false); yield break; }
            double started = Time.realtimeSinceStartupAsDouble;
            while (CapturePosition() <= 0 && Time.realtimeSinceStartupAsDouble - started < 5) yield return null;
            if (CapturePosition() <= 0) { Fail("microphone.timeout", false); yield break; }
            // The official 3.0 filter sends on the audio thread, then clears local output.
            try
            {
                source.clip = clip;
                // Keep ownership before configuring native properties so an exception cannot
                // orphan the new track or its audio filter.
                Track = new AudioStreamTrack(source);
                Track.Loopback = false;
                Track.Enabled = false;
                SeekBehindCapture();
                // Keep the source paused until explicit intent, in addition to native track gating.
                IsPrepared = true;
            }
            catch (Exception) { Fail("microphone.native-audio", true); }
        }

        private void Fail(string code, bool permanent)
        {
            Release();
            ErrorCode = code;
            PermanentFailure = permanent;
        }
        public bool SetSending(bool enabled)
        {
            try
            {
                if (!enabled)
                {
                    // The source is the hard mute gate even if native state is unavailable.
                    if (source != null) source.Pause();
                    if (Track != null) Track.Enabled = false;
                    return true;
                }
                if (!IsPrepared || Track == null || source == null)
                {
                    Fail("microphone.native-audio", true);
                    return false;
                }
                if (!source.isPlaying)
                {
                    SeekBehindCapture();
                    source.Play();
                }
                Track.Enabled = true;
                return true;
            }
            catch (Exception)
            {
                Fail("microphone.native-audio", true);
                return false;
            }
        }
        private void SeekBehindCapture()
        {
            int position = CapturePosition();
            if (clip == null || position < 0 || clip.samples <= 0) return;
            // The microphone is a circular clip; handle the first 50ms after each wrap.
            int readPosition = (position - (int)(clip.frequency * CapturePrerollSeconds)) % clip.samples;
            source.timeSamples = readPosition < 0 ? readPosition + clip.samples : readPosition;
        }
        public void Release()
        {
            IsPrepared = false;
            // Relinquish ownership first: disposal may run after WebRTC has shut down,
            // and every resource still needs releasing if one native call fails.
            var track = Track;
            Track = null;
            if (source != null)
            {
                try { source.Stop(); source.clip = null; }
                catch (Exception) { /* Native track mute and device release must still run. */ }
            }
            if (track != null)
            {
                try { track.Enabled = false; }
                catch (Exception) { /* Track may already be invalid during native shutdown. */ }
                try { track.Dispose(); }
                catch (Exception) { /* Continue releasing the microphone and clip. */ }
            }
            if (!string.IsNullOrEmpty(device))
            {
                try { if (Microphone.IsRecording(device)) Microphone.End(device); }
                catch (Exception) { /* Device was removed or permission revoked during teardown. */ }
            }
            device = null;
            if (clip != null) { Destroy(clip); clip = null; }
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        private bool RequestAndroidPermission()
        {
            try
            {
                permissionPending = true;
                permissionDeadline = Time.realtimeSinceStartupAsDouble + 30;
                permissionCallbacks = new PermissionCallbacks();
                permissionCallbacks.PermissionGranted += _ => permissionPending = false;
                permissionCallbacks.PermissionDenied += _ => permissionPending = false;
                Permission.RequestUserPermission(Permission.Microphone, permissionCallbacks);
                permissionRequested = true;
                return true;
            }
            catch (Exception)
            {
                permissionPending = false;
                permissionCallbacks = null;
                Fail("microphone.permission-request", false);
                return false;
            }
        }
#endif
        private void OnDestroy() => Release();
    }
}
