using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using Unity.WebRTC;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.XR;

namespace SeaWolf.Voice
{
    [DisallowMultipleComponent, RequireComponent(typeof(PipecatMicrophone))]
    public sealed class PipecatVoiceClient : MonoBehaviour
    {
        public static PipecatVoiceClient Instance { get; private set; }
        public PipecatClientConfig Config { get; private set; }
        public VoiceConnectionState State { get; private set; } = VoiceConnectionState.Unconfigured;
        public string StatusMessage { get; private set; } = "Configuration...";
        public string DiagnosticCode { get; private set; } = "configuration";
        public bool IsReady => State == VoiceConnectionState.Ready;
        public bool IsMicrophoneEnabled { get; private set; }
        internal VoiceLanguageState LanguageState => languageSync.State;

        private readonly ConcurrentQueue<Action> callbacks = new ConcurrentQueue<Action>();
        private PipecatMicrophone microphone;
        private PipecatLanguageSync languageSync;
        private PipecatPlayerContextSync playerContextSync;
        private PipecatVoiceLanguageRequests voiceLanguages;
        public bool IsPlayerContextSynchronized => playerContextSync != null && playerContextSync.IsSynchronized;
        public void SetPlayerContext(PlayerContextSnapshot snapshot) => playerContextSync?.SetDesired(snapshot);
        private double microphoneAvailableAt;
        private AudioSource playback;
        private RTCPeerConnection peer;
        private RTCDataChannel channel;
        private AudioStreamTrack remoteAudio;
        private UnityWebRequest activeRequest;
        private Coroutine routine;
        private int generation;
        private bool botReady;
        private bool readySent;
        private bool suspended;
        private bool initialized;
        private bool quitting;
        private string readyId;
        private string failure;
        private bool permanentFailure;
        private double nextPing;
        private double nextHealthCheck;
        private InputDevice activeHeadset;
        private bool hadActiveHeadset;
        private double readySince;
        private DateTime overrideWriteTime;
        private double nextConfigCheck;
        private bool agentSpeaking;
        private double agentSpeakingSince;

        // Atténuation des sons de la borne pendant que l'agent parle (voir ArcadeSettings.VoiceDuckingGain)
        private const float DuckAttackSeconds = 0.15f;
        private const float DuckReleaseSeconds = 0.6f;
        // Filet de sécurité si la fin de parole n'arrive jamais : les sons reviennent après ce délai
        private const double MaximumSpeechSeconds = 30.0;

        /// <summary>L'agent est en train de parler (événements RTVI bot-started / bot-stopped-speaking).</summary>
        public bool IsAgentSpeaking => agentSpeaking && Time.realtimeSinceStartupAsDouble - agentSpeakingSince < MaximumSpeechSeconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            microphone = GetComponent<PipecatMicrophone>();
            languageSync = new PipecatLanguageSync(Send, ReportLanguageError);
            playerContextSync = new PipecatPlayerContextSync(Send);
            voiceLanguages = new PipecatVoiceLanguageRequests(Send, languageSync);
            var output = new GameObject("Pipecat Agent Audio");
            output.transform.SetParent(transform, false);
            playback = output.AddComponent<AudioSource>();
            playback.playOnAwake = false;
            playback.spatialBlend = 0f;
            playback.loop = true;
            // The arcade pause (ArcadePause) mutes the game through AudioListener.pause; the agent keeps talking.
            playback.ignoreListenerPause = true;
            // The arcade volume drives AudioListener.volume and may reach 0 %; the agent must stay audible.
            playback.ignoreListenerVolume = true;
        }

        /// <summary>Agent output never drops below this fraction of the arcade volume scale, even when the arcade is muted.</summary>
        public const float MinimumAgentVolume = 0.2f;

        private void ApplyPlaybackVolume()
        {
            if (playback == null || Config == null) return;
            playback.volume = Config.outputVolume * Mathf.Max(ArcadeSettings.MasterVolume, MinimumAgentVolume);
        }

        private void ObserveArcadeSettings()
        {
            ArcadeSettings.Changed -= ApplyArcadeSettings;
            ArcadeSettings.Changed += ApplyArcadeSettings;
            ApplyArcadeSettings();
        }

        private void ApplyArcadeSettings()
        {
            ApplyPlaybackVolume();
            voiceLanguages?.ObserveDesiredLanguage(PipecatProtocol.LanguageCode(ArcadeSettings.CurrentLanguage), Time.realtimeSinceStartupAsDouble);
            if (languageSync.SetDesiredLanguage(PipecatProtocol.LanguageCode(ArcadeSettings.CurrentLanguage)))
                DelayMicrophonePreroll(Time.realtimeSinceStartupAsDouble);
        }

        private void DelayMicrophonePreroll(double now)
        {
            // A fresh press must not send samples recorded while language synchronization blocked input.
            microphoneAvailableAt = now + PipecatMicrophone.CapturePrerollSeconds;
        }

        private void ReportLanguageError(string code, bool reconnect)
        {
            voiceLanguages?.ReportFailure(code, Time.realtimeSinceStartupAsDouble);
            Debug.LogWarning("[Pipecat] Agent language synchronization: " + code);
            if (reconnect) Fail(code);
        }

        // Bootstrap calls this after scene initialization, including reuse with domain reload off.
        public void BeginSession()
        {
            Instance = this;
            quitting = false;
            suspended = false;
            initialized = true;
            if (isActiveAndEnabled) ObserveArcadeSettings();
            ReloadConfiguration();
        }

        /// <summary>Save a launcher selection, then close the old peer and reconnect using that destination.</summary>
        public bool TrySetConnection(PipecatConnectionMode mode, string host, out string error)
        {
            if (!initialized || quitting || Config == null)
            {
                error = "Le service vocal n'est pas encore prêt.";
                return false;
            }
            if (!PipecatClientConfig.TrySaveConnectionSelection(PipecatClientConfig.OverridePath, Config, mode, host, out error))
                return false;
            ReloadConfiguration();
            return true;
        }

        public void ReloadConfiguration()
        {
            StopSession();
            if (Config != null) Destroy(Config);
            Config = PipecatClientConfig.Load(out string warning);
            if (warning != null) Debug.LogWarning("[Pipecat] " + warning);
            Debug.Log("[Pipecat] Runtime configuration: " + PipecatClientConfig.OverridePath);
            overrideWriteTime = ConfigurationWriteTime();
            ApplyPlaybackVolume();
            if (isActiveAndEnabled && !suspended && !quitting) routine = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            if (!Config.autoConnect)
            {
                SetState(VoiceConnectionState.Unconfigured, "configuration.disabled", "Voix désactivée");
                yield break;
            }
            if (!Config.TryGetOfferUri(out Uri endpoint, out string configError))
            {
                SetState(VoiceConnectionState.Unconfigured, "configuration.invalid", "Adresse Pipecat à configurer");
                Debug.LogWarning("[Pipecat] " + configError);
                yield break;
            }
            Debug.Log("[Pipecat] Connection mode: " + Config.connectionMode + "; endpoint: " + endpoint.GetLeftPart(UriPartial.Path));
            int failures = 0;
            while (!suspended && !quitting)
            {
                generation++;
                failure = null;
                permanentFailure = false;
                SetState(failures == 0 ? VoiceConnectionState.Connecting : VoiceConnectionState.Reconnecting,
                    "connection.starting", "Connexion...");
                yield return GuardOperation(microphone.Prepare(Config));
                if (!microphone.IsPrepared)
                    Fail(microphone.ErrorCode ?? "microphone.unavailable", microphone.PermanentFailure);
                if (failure == null) yield return GuardOperation(Connect(endpoint));
                if (failure == null)
                {
                    readySince = Time.realtimeSinceStartupAsDouble;
                    SetState(VoiceConnectionState.Ready, "ready", "Connecté");
                    while (failure == null && !suspended && !quitting)
                    {
                        if (!TransportReady()) { Fail("connection.lost"); break; }
                        if (Time.realtimeSinceStartupAsDouble - readySince >= 30) failures = 0;
                        yield return null;
                    }
                }
                string reason = failure ?? "connection.closed";
                bool permanent = permanentFailure;
                Cleanup();
                if (suspended || quitting) yield break;
                SetState(VoiceConnectionState.Unavailable, reason, FailureLabel(reason));
                if (permanent) yield break;
                failures++;
                float delay = PipecatProtocol.RetryDelay(failures, Config.retryMaxDelaySeconds);
                if (reason == "agent.busy") delay = Mathf.Max(delay, Mathf.Min(15, Config.retryMaxDelaySeconds));
                double retryAt = Time.realtimeSinceStartupAsDouble + delay * UnityEngine.Random.Range(.9f, 1.1f);
                while (Time.realtimeSinceStartupAsDouble < retryAt) yield return null;
            }
        }

        private IEnumerator Connect(Uri endpoint)
        {
            int attempt = generation;
            var servers = Config.iceServers ?? Array.Empty<PipecatIceServer>();
            var ice = new RTCIceServer[servers.Length];
            for (int i = 0; i < servers.Length; i++)
                ice[i] = new RTCIceServer { urls = servers[i].urls, username = servers[i].username, credential = servers[i].credential };
            var rtcConfig = new RTCConfiguration { iceServers = ice };
            try
            {
                peer = new RTCPeerConnection(ref rtcConfig);
                peer.AddTransceiver(microphone.Track, new RTCRtpTransceiverInit { direction = RTCRtpTransceiverDirection.SendRecv });
                channel = peer.CreateDataChannel("chat", new RTCDataChannelInit { ordered = true });
            }
            catch (Exception e)
            {
                Fail("webrtc.initialization", true);
                Debug.LogError("[Pipecat] Native WebRTC initialization failed: " + e.GetType().Name);
            }
            if (failure != null) yield break;
            var connection = peer;
            var data = channel;
            Action<Action> enqueue = action => callbacks.Enqueue(() => { if (generation == attempt && peer == connection) action(); });
            connection.OnConnectionStateChange = state => enqueue(() => {
                if (state == RTCPeerConnectionState.Failed || state == RTCPeerConnectionState.Disconnected || state == RTCPeerConnectionState.Closed)
                    Fail("connection.lost");
            });
            connection.OnTrack = e => enqueue(() => HandleRemoteAudio(e.Track as AudioStreamTrack));
            data.OnClose = () => enqueue(() => Fail("data-channel.closed"));
            data.OnError = error => enqueue(() => Fail("data-channel.error"));
            data.OnMessage = bytes => {
                if (bytes.Length <= 65536)
                {
                    string message = Encoding.UTF8.GetString(bytes);
                    enqueue(() => HandleMessage(message));
                }
            };
            readyId = Guid.NewGuid().ToString("N");
            SetState(VoiceConnectionState.Negotiating, "signaling.offer", "Connexion...");
            var offer = connection.CreateOffer();
            yield return WaitOperation(offer, Config.signalingTimeoutSeconds, "signaling.offer-timeout");
            if (failure != null) yield break;
            if (offer.IsError) { Fail("signaling.offer-invalid", true); yield break; }
            var local = offer.Desc;
            var setLocal = connection.SetLocalDescription(ref local);
            yield return WaitOperation(setLocal, Config.signalingTimeoutSeconds, "signaling.local-timeout");
            if (failure != null) yield break;
            if (setLocal.IsError) { Fail("signaling.local-invalid", true); yield break; }
            double gatherUntil = Time.realtimeSinceStartupAsDouble + Config.iceGatheringTimeoutSeconds;
            while (connection.GatheringState != RTCIceGatheringState.Complete && failure == null && Time.realtimeSinceStartupAsDouble < gatherUntil)
                yield return null;
            if (failure != null) yield break;
            if (connection.GatheringState != RTCIceGatheringState.Complete) { Fail("ice.gathering-timeout"); yield break; }
            var request = new UnityWebRequest(endpoint, "POST");
            activeRequest = request;
            try
            {
                var language = PipecatProtocol.LanguageCode(ArcadeSettings.CurrentLanguage);
                languageSync.SetDesiredLanguage(language);
                var offerJson = PipecatProtocol.Offer(connection.LocalDescription.sdp, language);
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(offerJson));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.redirectLimit = 0;
                request.timeout = Mathf.CeilToInt(Config.signalingTimeoutSeconds);
                var sent = request.SendWebRequest();
                while (!sent.isDone && failure == null) yield return null;
                if (failure != null) { request.Abort(); yield break; }
                if (request.result != UnityWebRequest.Result.Success)
                {
                    bool deterministic = request.responseCode >= 400 && request.responseCode < 500 && request.responseCode != 408 && request.responseCode != 429;
                    Fail("signaling.http-" + request.responseCode, deterministic);
                    yield break;
                }
                if (!PipecatProtocol.TryAnswer(request.downloadHandler.text, out string sdp, out _))
                { Fail("signaling.answer-invalid", true); yield break; }
                var answer = new RTCSessionDescription { type = RTCSdpType.Answer, sdp = sdp };
                var setRemote = connection.SetRemoteDescription(ref answer);
                yield return WaitOperation(setRemote, Config.signalingTimeoutSeconds, "signaling.remote-timeout");
                if (failure != null) yield break;
                if (setRemote.IsError) { Fail("signaling.remote-invalid", true); yield break; }
            }
            finally
            {
                if (ReferenceEquals(activeRequest, request))
                {
                    activeRequest = null;
                    request.Dispose();
                }
            }
            double peerDeadline = Time.realtimeSinceStartupAsDouble + Config.peerConnectionTimeoutSeconds;
            while (!PeerConnected() && failure == null && Time.realtimeSinceStartupAsDouble < peerDeadline) yield return null;
            if (failure != null) yield break;
            if (!PeerConnected()) { Fail("ice.connection-timeout"); yield break; }
            SetState(VoiceConnectionState.WaitingForAgent, "agent.waiting", "Agent en préparation...");
            double agentDeadline = Time.realtimeSinceStartupAsDouble + Config.agentReadyTimeoutSeconds;
            while (!TransportReady() && failure == null && Time.realtimeSinceStartupAsDouble < agentDeadline) yield return null;
            if (failure == null && !TransportReady()) Fail("agent.ready-timeout");
        }

        private void HandleRemoteAudio(AudioStreamTrack track)
        {
            if (track == null || remoteAudio == track) return;
            if (remoteAudio != null)
            {
                // WebRTC destroys the old receiver filter asynchronously. Rebinding the same
                // AudioSource now would reuse a filter that is about to be destroyed.
                track.Dispose();
                Fail("audio.track-replaced");
                return;
            }
            remoteAudio = track;
            playback.SetTrack(track);
            playback.loop = true;
            playback.Play();
        }

        private IEnumerator WaitOperation(AsyncOperationBase operation, float seconds, string reason)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + seconds;
            while (!operation.IsDone && failure == null && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            if (!operation.IsDone && failure == null) Fail(reason);
        }

        // Unity stops a coroutine on an uncaught native/device exception. Flatten nested
        // iterators here so their exceptions reach the normal mute/cleanup/retry path too.
        private IEnumerator GuardOperation(IEnumerator operation)
        {
            var pending = new Stack<IEnumerator>();
            pending.Push(operation);
            try
            {
                while (pending.Count > 0 && failure == null)
                {
                    object yielded = null;
                    bool moved = false;
                    Exception error = null;
                    try
                    {
                        moved = pending.Peek().MoveNext();
                        if (moved) yielded = pending.Peek().Current;
                    }
                    catch (Exception exception) { error = exception; }
                    if (error != null)
                    {
                        Fail("webrtc.operation", error is DllNotFoundException || error is EntryPointNotFoundException || error is BadImageFormatException);
                        Debug.LogWarning("[Pipecat] WebRTC operation failed: " + error.GetType().Name);
                        break;
                    }
                    if (!moved) { DisposeOperation(pending.Pop()); continue; }
                    if (yielded is IEnumerator nested) pending.Push(nested);
                    else yield return yielded;
                }
            }
            finally
            {
                while (pending.Count > 0) DisposeOperation(pending.Pop());
            }
        }

        private static void DisposeOperation(IEnumerator operation)
        {
            try { (operation as IDisposable)?.Dispose(); }
            catch (Exception error) { Debug.LogWarning("[Pipecat] Operation cleanup failed: " + error.GetType().Name); }
        }

        private bool PeerConnected()
        {
            try
            {
                return peer != null && peer.ConnectionState == RTCPeerConnectionState.Connected &&
                    (peer.IceConnectionState == RTCIceConnectionState.Connected || peer.IceConnectionState == RTCIceConnectionState.Completed);
            }
            catch (Exception) { return false; }
        }

        private bool TransportReady()
        {
            try
            {
                return PipecatProtocol.Ready(peer != null && peer.ConnectionState == RTCPeerConnectionState.Connected,
                    peer != null && (peer.IceConnectionState == RTCIceConnectionState.Connected || peer.IceConnectionState == RTCIceConnectionState.Completed),
                    channel != null && channel.ReadyState == RTCDataChannelState.Open, botReady,
                    microphone.IsPrepared && microphone.Track != null && microphone.Track.ReadyState == TrackState.Live,
                    remoteAudio != null && remoteAudio.ReadyState == TrackState.Live);
            }
            catch (Exception) { return false; }
        }

        // Fondu rapide vers l'atténuation quand l'agent parle, retour plus lent quand il se tait
        private void UpdateDucking()
        {
            bool speaking = IsAgentSpeaking;
            float target = speaking ? ArcadeSettings.VoiceDuckingGain : 1f;
            float duration = speaking ? DuckAttackSeconds : DuckReleaseSeconds;
            float speed = (1f - ArcadeSettings.VoiceDuckingGain) / duration;
            ArcadeSettings.SetDucking(Mathf.MoveTowards(ArcadeSettings.Ducking, target, speed * Time.unscaledDeltaTime));
        }

        private void Update()
        {
            while (callbacks.TryDequeue(out var callback))
            {
                try { callback(); }
                catch (Exception error)
                {
                    Fail("webrtc.callback");
                    Debug.LogWarning("[Pipecat] WebRTC callback failed: " + error.GetType().Name);
                }
            }
            UpdateDucking();
            if (!initialized || suspended || quitting) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (channel != null && channel.ReadyState == RTCDataChannelState.Open && failure == null)
            {
                if (!readySent)
                {
                    readySent = Send(PipecatProtocol.TrackStatus(false)) &&
                        Send(PipecatProtocol.ClientReady(readyId, Config.rtviProtocolVersion, Application.platform.ToString()));
                }
                if (now >= nextPing)
                {
                    nextPing = now + 1;
                    Send("ping: " + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                }
                if (botReady && failure == null)
                {
                    bool couldTransmit = languageSync.CanTransmit;
                    languageSync.Tick(now, IsMicrophoneEnabled);
                    playerContextSync.Tick(now);
                    voiceLanguages.Tick(now);
                    if (!couldTransmit && languageSync.CanTransmit) DelayMicrophonePreroll(now);
                }
            }
            if (IsMicrophoneEnabled)
            {
                if (hadActiveHeadset && !activeHeadset.isValid) SetMicrophone(false);
                else
                {
                    var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                    if (head.isValid)
                    {
                        activeHeadset = head;
                        hadActiveHeadset = true;
                        if (head.TryGetFeatureValue(CommonUsages.userPresence, out bool present) && !present)
                            SetMicrophone(false);
                    }
                }
            }
            if (now >= nextHealthCheck)
            {
                nextHealthCheck = now + 1;
                if (microphone.IsPrepared && !microphone.IsRecording) Fail("microphone.device-lost");
            }
            if (now >= nextConfigCheck)
            {
                nextConfigCheck = now + 2;
                if (ConfigurationWriteTime() != overrideWriteTime) ReloadConfiguration();
            }
        }

        private void HandleMessage(string json)
        {
            if (PipecatProtocol.TryCommand(json, out VoiceCommand command))
            {
                if (command.Action == "set_language") {
                    var accepted = voiceLanguages.Execute(command, Time.realtimeSinceStartupAsDouble,
                        () => PipecatVoiceCommands.Execute(command).Ok);
                    Send(PipecatProtocol.CommandResult(command.Id, accepted));
                    return;
                }
                var result = PipecatVoiceCommands.Execute(command);
                Debug.Log($"[Pipecat] Command {command.Action}: {(result.Ok ? "ok" : "failed")} - {result.Message}");
                Send(PipecatProtocol.CommandResult(command.Id, result.Ok, result.Message));
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (botReady && failure == null && playerContextSync.HandleResponse(json, now)) {
                if (playerContextSync.LanguageRequestsSupported)
                    voiceLanguages.Configure(playerContextSync.Epoch, playerContextSync.LanguageRequestTimeoutSeconds);
                return;
            }
            if (botReady && failure == null && voiceLanguages.HandleResponse(json)) return;
            if (botReady && failure == null && languageSync.HandleResponse(json, now))
            {
                DelayMicrophonePreroll(now);
                return;
            }

            switch (PipecatProtocol.Classify(json, readyId))
            {
                case PipecatMessageKind.BotReady:
                    if (!botReady)
                    {
                        botReady = true;
                        languageSync.OnBotReady(now);
                        playerContextSync.OnBotReady(now);
                    }
                    break;
                case PipecatMessageKind.Busy: Fail("agent.busy"); break;
                case PipecatMessageKind.ProtocolError: Fail("agent.protocol-error", true); break;
                case PipecatMessageKind.Error: Fail("agent.error"); break;
                case PipecatMessageKind.Warning:
                    // RTVI fatal=false means the pipeline is still running. Reconnecting here
                    // would discard a healthy conversation after a recoverable STT/LLM/TTS error.
                    Debug.LogWarning("[Pipecat] Agent reported a recoverable error; connection retained.");
                    break;
                case PipecatMessageKind.PeerLeft: Fail("agent.left"); break;
                case PipecatMessageKind.Renegotiate: Fail("connection.renegotiate"); break;
                case PipecatMessageKind.BotStartedSpeaking:
                    agentSpeaking = true;
                    agentSpeakingSince = now;
                    break;
                case PipecatMessageKind.BotStoppedSpeaking: agentSpeaking = false; break;
            }
        }

        /// <summary>
        /// Push-to-talk: called every frame with the right grip state. The microphone transmits only while held.
        /// Language synchronization requires a fresh grip press if the player held it while input was blocked.
        /// </summary>
        public bool IsPushToTalkHeld { get; private set; }

        public void SetPushToTalk(bool held)
        {
            IsPushToTalkHeld = held;
            bool allowsGrip = languageSync.AllowGrip(held);
            if (!held)
            {
                if (IsMicrophoneEnabled) SetMicrophone(false);
                return;
            }
            if (!allowsGrip || IsMicrophoneEnabled || !IsReady || failure != null || !Application.isFocused ||
                Time.realtimeSinceStartupAsDouble < microphoneAvailableAt || !TransportReady()) return;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (head.isValid && head.TryGetFeatureValue(CommonUsages.userPresence, out bool present) && !present) return;
            SetMicrophone(true);
        }

        private void SetMicrophone(bool enabled)
        {
            bool sending = enabled && languageSync.CanTransmit && IsReady && failure == null && TransportReady();
            IsMicrophoneEnabled = sending && microphone.SetSending(sending);
            if (!sending) microphone.SetSending(false);
            if (sending && !IsMicrophoneEnabled)
            {
                Fail(microphone.ErrorCode ?? "microphone.native-audio");
                return;
            }
            if (IsMicrophoneEnabled)
            {
                activeHeadset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                hadActiveHeadset = activeHeadset.isValid;
            }
            else hadActiveHeadset = false;
            if (channel != null && channel.ReadyState == RTCDataChannelState.Open && readySent && failure == null)
                Send(PipecatProtocol.TrackStatus(IsMicrophoneEnabled));
        }

        private bool Send(string text)
        {
            try
            {
                if (channel == null || channel.ReadyState != RTCDataChannelState.Open) return false;
                channel.Send(text);
                return true;
            }
            catch (Exception) { Fail("data-channel.send"); return false; }
        }

        private void Fail(string code, bool permanent = false)
        {
            if (failure != null) return;
            failure = code;
            permanentFailure = permanent;
            languageSync.Disconnect(IsMicrophoneEnabled);
            IsMicrophoneEnabled = false;
            microphone.SetSending(false);
            if (IsReady) SetState(VoiceConnectionState.Unavailable, code, FailureLabel(code));
        }

        private void SetState(VoiceConnectionState state, string code, string message)
        {
            if (State != state || DiagnosticCode != code)
                Debug.Log("[Pipecat] " + state + " (" + code + ")");
            State = state; DiagnosticCode = code; StatusMessage = message;
        }
        private static string FailureLabel(string code) => code.StartsWith("microphone.permission", StringComparison.Ordinal) ? "Autoriser le microphone" :
            code.StartsWith("microphone", StringComparison.Ordinal) ? "Micro indisponible" : code == "agent.busy" ? "Agent occupé" : "Indisponible";

        private static DateTime ConfigurationWriteTime()
        {
            try { return System.IO.File.GetLastWriteTimeUtc(PipecatClientConfig.OverridePath); }
            catch (Exception) { return DateTime.MinValue; }
        }

        private void Cleanup()
        {
            IsPushToTalkHeld = false;
            generation++;
            languageSync?.Disconnect(IsMicrophoneEnabled);
            playerContextSync?.Disconnect();
            voiceLanguages?.Disconnect();
            IsMicrophoneEnabled = false;
            hadActiveHeadset = false;
            if (microphone != null) microphone.SetSending(false);
            if (activeRequest != null)
            {
                var request = activeRequest;
                activeRequest = null;
                ReleaseSafely(request.Abort);
                ReleaseSafely(request.Dispose);
            }
            if (playback != null) playback.Stop();
            // Relinquish ownership before native calls: an invalidated object must not
            // prevent the remaining microphone, channel, and track resources from closing.
            var data = channel;
            channel = null;
            if (data != null)
            {
                ReleaseSafely(() => { data.OnClose = null; data.OnError = null; data.OnMessage = null; });
                ReleaseSafely(data.Close);
                ReleaseSafely(data.Dispose);
            }
            var connection = peer;
            peer = null;
            if (connection != null)
            {
                ReleaseSafely(() => { connection.OnTrack = null; connection.OnConnectionStateChange = null; });
                ReleaseSafely(connection.Close);
                ReleaseSafely(connection.Dispose);
            }
            var audio = remoteAudio;
            remoteAudio = null;
            if (audio != null) ReleaseSafely(audio.Dispose);
            if (microphone != null) microphone.Release();
            botReady = false; readySent = false; readyId = null; nextPing = 0;
            agentSpeaking = false; // Connexion perdue : les sons reviennent progressivement (UpdateDucking)
            while (callbacks.TryDequeue(out _)) { }
        }

        private static void ReleaseSafely(Action release)
        {
            try { release(); }
            catch (Exception error) { Debug.LogWarning("[Pipecat] Native cleanup failed: " + error.GetType().Name); }
        }

        private void StopSession()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            Cleanup();
        }
        private void OnApplicationFocus(bool focus) { if (!focus && microphone != null) SetMicrophone(false); }
        private void OnApplicationPause(bool pause)
        {
            if (suspended == pause) return;
            suspended = pause;
            if (!initialized) return;
            if (pause) { StopSession(); SetState(VoiceConnectionState.Unavailable, "application.paused", "En pause"); }
            else if (isActiveAndEnabled && !quitting)
            {
                StopSession();
                routine = StartCoroutine(Run());
            }
        }
        private void OnXRDeviceDisconnected(InputDevice device)
        {
            // Characteristics are unavailable after disconnection; device identity is stable.
            if (hadActiveHeadset && device == activeHeadset && microphone != null) SetMicrophone(false);
        }
        private void OnEnable()
        {
            if (languageSync == null) return;
            InputDevices.deviceDisconnected += OnXRDeviceDisconnected;
            ObserveArcadeSettings();
            if (initialized && !suspended && !quitting && routine == null)
                routine = StartCoroutine(Run());
        }
        private void OnDisable()
        {
            InputDevices.deviceDisconnected -= OnXRDeviceDisconnected;
            ArcadeSettings.Changed -= ApplyArcadeSettings;
            if (!initialized || microphone == null) return;
            StopSession();
            SetState(VoiceConnectionState.Unavailable, "application.disabled", "Voix en pause");
        }
        private void OnApplicationQuit() { quitting = true; StopSession(); }
        private void OnDestroy()
        {
            if (microphone != null) StopSession();
            if (Instance == this) ArcadeSettings.SetDucking(1f); // Plus personne pour relâcher l'atténuation
            if (Config != null) Destroy(Config);
            if (Instance == this) Instance = null;
            State = VoiceConnectionState.Disposed;
        }
    }
}
