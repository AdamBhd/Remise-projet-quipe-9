// Isolated real-backend check. Do not import into the game. See README.md.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using SeaWolf.Voice;
using UnityEditor;
using UnityEngine;
using Unity.WebRTC;

[InitializeOnLoad]
public static class SeaWolfClientInterop
{
    private const string Key = "SeaWolf.PairedRealBackend.Run";
    static SeaWolfClientInterop()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false)) {
                SessionState.SetBool(Key, false);
                new GameObject("Real Backend Pair Check").AddComponent<SeaWolfPairedBackendRunner>();
            }
        };
    }
    public static void Run() { PlayerSettings.companyName="SeaWolfValidation"; PlayerSettings.productName="SeaWolfVoiceInterop-"+Guid.NewGuid().ToString("N"); PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly; SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; }
}
public sealed class SeaWolfPairedBackendRunner : MonoBehaviour
{
    private GameObject voice;
    private bool finished;
    private double deadline;
    private string temporaryConfig;
    private void Start() { Application.runInBackground = true; deadline = Time.realtimeSinceStartupAsDouble + 120; StartCoroutine(Check()); }
    private void Update() { if (!finished && Time.realtimeSinceStartupAsDouble > deadline) Finish(false, "Global timeout"); }
    private static void Field(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static object Get(object target, string name) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Property(object target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    private IEnumerator Check()
    {
        temporaryConfig = Path.Combine(Application.temporaryCachePath, "paired-check-" + Guid.NewGuid().ToString("N") + ".json");
        string modeName = Environment.GetEnvironmentVariable("SEAWOLF_TEST_CONNECTION_MODE") ?? "SameComputer";
        string host = Environment.GetEnvironmentVariable("SEAWOLF_TEST_LAN_HOST") ?? "";
        var requested = new JObject { ["connectionMode"] = modeName, ["lanServerAddress"] = host,
            ["serverBaseUrl"] = "http://192.168.99.99:9999", ["offerPath"] = "/old", ["autoConnect"] = false };
        File.WriteAllText(temporaryConfig, requested.ToString());
        var config = PipecatClientConfig.LoadFromPath(temporaryConfig, out string warning, false, true);
        if (warning != null || !config.autoConnect || config.connectionMode.ToString() != modeName ||
            !config.TryGetOfferUri(out Uri endpoint, out _) || endpoint.Port != 7860 || endpoint.AbsolutePath != "/api/offer" ||
            (config.connectionMode == PipecatConnectionMode.SameComputer && !endpoint.IsLoopback) ||
            (config.connectionMode == PipecatConnectionMode.LocalNetwork && endpoint.IsLoopback))
        { Finish(false, "Old configuration defeated paired endpoint"); yield break; }
        ArcadeSettings.SetLanguage(ArcadeSettings.Language.English);
        voice = new GameObject("Production native client with silent prepared source", typeof(AudioSource), typeof(AudioListener));
        var mic = voice.AddComponent<PipecatMicrophone>();
        var clip = AudioClip.Create("Silent paired connection check", 48000, 1, 48000, false);
        var source = voice.GetComponent<AudioSource>(); source.clip = clip;
        var track = new AudioStreamTrack(source) { Loopback = false, Enabled = false };
        Property(mic, "Track", track); Property(mic, "IsPrepared", true); Field(mic, "clip", clip);
        var client = voice.AddComponent<PipecatVoiceClient>();
        Property(client, "Config", config); Field(client, "initialized", true);
        Field(client, "nextHealthCheck", double.MaxValue); Field(client, "nextConfigCheck", double.MaxValue);
        yield return client.StartCoroutine((IEnumerator)Call(client, "Connect", endpoint));
        string failure = Get(client, "failure") as string;
        if (failure != null || !(bool)Call(client, "TransportReady"))
        { Finish(false, "Real Pipecat readiness: " + (failure ?? "readiness false")); yield break; }
        var peer = Get(client, "peer");
        var sync = (PipecatLanguageSync)Get(client, "languageSync");
        foreach (var language in new[] { ArcadeSettings.Language.English, ArcadeSettings.Language.French, ArcadeSettings.Language.English })
        {
            ArcadeSettings.SetLanguage(language);
            double until = Time.realtimeSinceStartupAsDouble + 15;
            while (!sync.IsSynchronized && Get(client, "failure") == null && Time.realtimeSinceStartupAsDouble < until)
                yield return null;
            if (!sync.IsSynchronized || sync.DesiredLanguage != PipecatProtocol.LanguageCode(language) ||
                !ReferenceEquals(peer, Get(client, "peer")) || !(bool)Call(client, "TransportReady"))
            { Finish(false, "Same-peer language synchronization failed: " + language); yield break; }
        }
        Finish(true, "Real PixelPilot SDP/ICE, remote audio, RTVI readiness, and English → French → English on one peer. Stale connection preferences ignored. Silent microphone source.");
    }
    private void Finish(bool success, string details)
    {
        if (finished) return; finished = true;
        if (!string.IsNullOrEmpty(temporaryConfig) && File.Exists(temporaryConfig)) File.Delete(temporaryConfig);
        try { if (voice) DestroyImmediate(voice); } catch (Exception e) { success = false; details += " Cleanup:" + e.GetType().Name; }
        File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "paired-backend-result.txt"), (success ? "PASS\n" : "FAIL\n") + details);
        Debug.Log("SEAWOLF_PAIRED_BACKEND " + (success ? "PASS " : "FAIL ") + details);
        EditorApplication.Exit(success ? 0 : 1);
    }
}