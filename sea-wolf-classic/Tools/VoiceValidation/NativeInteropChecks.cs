// Isolated synthetic validation only. Copy to a temporary Editor folder; do not import into the game.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using SeaWolf.Voice;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Unity.WebRTC;

[InitializeOnLoad]
public static class SeaWolfClientInterop
{
    private const string Key="SeaWolf.ClientInterop.Run";
    static SeaWolfClientInterop()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key,false))
            {
                SessionState.SetBool(Key,false);
                new GameObject("Interop Runner").AddComponent<SeaWolfClientInteropRunner>();
            }
        };
    }
    public static void Run() { PlayerSettings.companyName="SeaWolfValidation"; PlayerSettings.productName="SeaWolfVoiceInterop-"+Guid.NewGuid().ToString("N"); PlayerSettings.insecureHttpOption=InsecureHttpOption.DevelopmentOnly; SessionState.SetBool(Key,true); EditorApplication.isPlaying=true; }
}
public sealed class SeaWolfClientInteropRunner : MonoBehaviour
{
    private PipecatVoiceClient client;
    private GameObject voice;
    private bool finished;
    private string fixture=Environment.GetEnvironmentVariable("SEAWOLF_WEBRTC_FIXTURE_URL") ?? "http://127.0.0.1:17860";
    private double deadline;
    private JObject stats;
    private static bool LegacyAgent => Environment.GetEnvironmentVariable("SEAWOLF_TEST_LEGACY_AGENT") == "1";
    private int disposedOperations;
    private string preferencesPath;
    private void Start() { Application.runInBackground=true; deadline=Time.realtimeSinceStartupAsDouble+90; StartCoroutine(Check()); }
    private void Update() { if(!finished && Time.realtimeSinceStartupAsDouble>deadline) Finish(false,"Global timeout"); }
    private static void Field(object target,string name,object value) => target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);
    private static object Get(object target,string name) => target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
    private static void Property(object target,string name,object value) => target.GetType().GetProperty(name).SetValue(target,value);
    private static object Call(object target,string name,params object[] args) => target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);
    private IEnumerator Check()
    {
        if(Application.companyName!="SeaWolfValidation" || !Application.productName.StartsWith("SeaWolfVoiceInterop-",StringComparison.Ordinal))
        { Finish(false,"Persistent preferences are not isolated from the real game"); yield break; }
        preferencesPath=PipecatClientConfig.OverridePath;
        if(File.Exists(preferencesPath) || Directory.Exists(preferencesPath))
        { Finish(false,"Fresh validation preference path already exists"); yield break; }
        Directory.CreateDirectory(Path.GetDirectoryName(preferencesPath));
        File.WriteAllText(preferencesPath,new JObject { ["outputVolume"]=0.37, ["microphoneDeviceName"]="fixture-microphone" }.ToString());
        ArcadeSettings.SetLanguage(ArcadeSettings.Language.English);
        voice=new GameObject("Production client, synthetic microphone",typeof(AudioSource),typeof(AudioListener));
        var mic=voice.AddComponent<PipecatMicrophone>();
        var source=voice.GetComponent<AudioSource>();
        var track=PrepareSyntheticMicrophone(mic,source);
        // Source stays paused until production SetSending(true), matching startup hard mute.
        client=voice.AddComponent<PipecatVoiceClient>();
        var config=ScriptableObject.CreateInstance<PipecatClientConfig>(); config.serverBaseUrl=fixture;
        config.iceGatheringTimeoutSeconds=15; config.peerConnectionTimeoutSeconds=20; config.agentReadyTimeoutSeconds=20;
        Property(client,"Config",config); Field(client,"initialized",true);
        Field(client,"nextHealthCheck",double.MaxValue); Field(client,"nextConfigCheck",double.MaxValue);
        yield return client.StartCoroutine((IEnumerator)Call(client,"GuardOperation",NestedFailure()));
        if((string)Get(client,"failure")!="webrtc.operation" || disposedOperations!=1 || source.isPlaying || track.Enabled)
        { Finish(false,"Nested exception did not unwind, mute, and report failure"); yield break; }
        Field(client,"failure",null); Field(client,"permanentFailure",false);
        yield return client.StartCoroutine((IEnumerator)Call(client,"GuardOperation",NestedSuccess()));
        if(disposedOperations!=2 || Get(client,"failure")!=null)
        { Finish(false,"Successful nested operation failed to complete and dispose"); yield break; }
        yield return client.StartCoroutine((IEnumerator)Call(client,"Connect",new Uri(fixture+"/api/offer")));
        var failure=Get(client,"failure") as string;
        if(failure!=null) { Finish(false,"Production Connect: "+failure); yield break; }
        if(!(bool)Call(client,"TransportReady")) { Finish(false,"Readiness false after Connect"); yield break; }
        Call(client,"SetState",VoiceConnectionState.Ready,"ready","Test ready");
        if(track.Enabled || client.IsMicrophoneEnabled) { Finish(false,"Unexpected initial microphone transmission"); yield break; }
        if (LegacyAgent) yield return WaitForLegacyAgent();
        else yield return WaitForLanguage(ArcadeSettings.Language.English);
        if (finished) yield break;
        yield return new WaitForSecondsRealtime(2);
        yield return ReadStats();
        if(stats==null) yield break;
        int initialLoud=(int)stats["loud_frames"];
        if(initialLoud!=0) { Finish(false,"Audio leaked before unmute: "+initialLoud); yield break; }
        client.SetPushToTalk(true);
        if(!Application.isFocused) Call(client,"SetMicrophone",true); // Batch-editor focus bypass, not a hardware-input test.
        if(!track.Enabled || !client.IsMicrophoneEnabled) { Finish(false,"Actual native track did not unmute"); yield break; }
        yield return new WaitForSecondsRealtime(3);
        yield return ReadStats();
        if(stats==null) yield break;
        int enabledLoud=(int)stats["loud_frames"];
        if(enabledLoud-initialLoud<10) { Finish(false,"Synthetic speech not received: "+stats); yield break; }
        object livePeer=Get(client,"peer");
        var liveConfig=client.Config;
        string savedPreferences=File.ReadAllText(preferencesPath);
        if(client.TrySetConnection(PipecatConnectionMode.LocalNetwork,"127.0.0.1",out string selectionError) ||
            string.IsNullOrEmpty(selectionError) || !client.IsReady || !client.IsMicrophoneEnabled ||
            !ReferenceEquals(livePeer,Get(client,"peer")) || !ReferenceEquals(liveConfig,client.Config) ||
            !track.Enabled || File.ReadAllText(preferencesPath)!=savedPreferences)
        { Finish(false,"Invalid destination changed the ready session or its preferences"); yield break; }
        bool rejectedWrite=false;
        string blockedBackup=preferencesPath+".blocked-write";
        File.Move(preferencesPath,blockedBackup);
        Directory.CreateDirectory(preferencesPath);
        try
        {
            rejectedWrite=!client.TrySetConnection(PipecatConnectionMode.LocalNetwork,"192.168.50.10",out selectionError);
        }
        finally
        {
            Directory.Delete(preferencesPath);
            File.Move(blockedBackup,preferencesPath);
        }
        if(!rejectedWrite || string.IsNullOrEmpty(selectionError) || !client.IsReady || !client.IsMicrophoneEnabled ||
            !ReferenceEquals(livePeer,Get(client,"peer")) || !ReferenceEquals(liveConfig,client.Config) ||
            !track.Enabled || File.ReadAllText(preferencesPath)!=savedPreferences)
        { Finish(false,"Failed preference write changed the ready session"); yield break; }
        client.SetPushToTalk(false);
        yield return new WaitForSecondsRealtime(1);
        yield return ReadStats();
        if(stats==null) yield break;
        int afterMute=(int)stats["loud_frames"];
        yield return new WaitForSecondsRealtime(2);
        yield return ReadStats();
        if(stats==null) yield break;
        if((int)stats["loud_frames"]-afterMute>2) { Finish(false,"Audio continued after mute: "+stats); yield break; }
        if(!(bool)stats["ready"] || (int)stats["pings"]<2) { Finish(false,"Missing RTVI readiness/keepalive"); yield break; }
        if(client.State!=VoiceConnectionState.Ready || client.IsMicrophoneEnabled || track.Enabled) { Finish(false,"Mute disconnected the ready client"); yield break; }
        if (LegacyAgent)
        {
            var originalPeer = Get(client, "peer");
            var sync = (PipecatLanguageSync)Get(client, "languageSync");
            ArcadeSettings.SetLanguage(ArcadeSettings.Language.French);
            yield return new WaitForSecondsRealtime(0.2f);
            if (!sync.CanTransmit || sync.IsSynchronized || sync.State != VoiceLanguageState.Legacy ||
                !ReferenceEquals(originalPeer, Get(client, "peer")))
            { Finish(false, "Changing the UI language broke older-agent conversation"); yield break; }
            client.SetPushToTalk(false);
            client.SetPushToTalk(true);
            if (!Application.isFocused) Call(client, "SetMicrophone", true);
            if (!client.IsMicrophoneEnabled || !track.Enabled)
            { Finish(false, "Older-agent fallback did not permit native microphone input"); yield break; }
            yield return new WaitForSecondsRealtime(2);
            client.SetPushToTalk(false);
            yield return ReadStats();
            if (stats == null) yield break;
            var requests = (JArray)stats["language_requests"];
            bool sentSet = false;
            foreach (var languageRequest in requests)
                sentSet |= (string)languageRequest == "set-language";
            if ((int)stats["loud_frames"] - afterMute < 10 || requests.Count > 3 || sentSet)
            { Finish(false, "Older-agent voice failed or unsupported commands kept sending: " + stats); yield break; }
            Call(client, "Cleanup");
            Finish(true, "Older-agent WebRTC/RTVI connection + bounded capability probe + actual native microphone mute/unmute/mute + conversation after a Unity language change, without unsupported set-language packets or a fake confirmed language. Synthetic fixture only. Stats: " + stats.ToString(Newtonsoft.Json.Formatting.None));
            yield break;
        }

        foreach (var language in new[] { ArcadeSettings.Language.French, ArcadeSettings.Language.English })
        {
            ArcadeSettings.SetLanguage(language);
            Call(client, "SetMicrophone", true);
            if (client.IsMicrophoneEnabled || track.Enabled)
            { Finish(false, "Microphone could transmit during a pending language change"); yield break; }
            yield return WaitForLanguage(language);
            if (finished) yield break;
            if (!ReferenceEquals(livePeer, Get(client, "peer")) || client.IsMicrophoneEnabled)
            { Finish(false, "Changing language replaced the peer or opened the microphone"); yield break; }
        }
        yield return CheckDestinationSwitch(mic,source);
        if(finished) yield break;
        track=mic.Track;
        yield return WaitForLanguage(ArcadeSettings.Language.French);
        if (finished) yield break;
        yield return ReadStats();
        if (stats == null) yield break;
        if (!JToken.DeepEquals(stats["offer_languages"], new JArray("en", "fr")) ||
            !JToken.DeepEquals(stats["language_changes"], new JArray("fr", "en")))
        { Finish(false, "Unexpected offer languages or same-connection switch packets: " + stats); yield break; }
        Call(client,"SetMicrophone",true);
        Call(client,"HandleMessage","{\"label\":\"rtvi-ai\",\"type\":\"error\",\"data\":{\"fatal\":false,\"error\":\"Synthetic recoverable service error\"}}");
        if(!client.IsReady || !client.IsMicrophoneEnabled || Get(client,"failure")!=null)
        { Finish(false,"Nonfatal agent error restarted or muted a live conversation"); yield break; }
        var originalRemote=Get(client,"remoteAudio");
        Call(client,"HandleRemoteAudio",new AudioStreamTrack());
        if((string)Get(client,"failure")!="audio.track-replaced" || client.IsMicrophoneEnabled || track.Enabled || source.isPlaying || !ReferenceEquals(originalRemote,Get(client,"remoteAudio")))
        { Finish(false,"Replacement track did not mute/recover without rebinding the old renderer"); yield break; }
        Field(client,"failure",null); Field(client,"permanentFailure",false);
        Call(client,"SetState",VoiceConnectionState.Ready,"ready","Test ready");
        // Restore synchronization after the injected failure so the callback test starts unmuted.
        ((PipecatLanguageSync)Get(client, "languageSync")).OnBotReady(Time.realtimeSinceStartupAsDouble);
        yield return WaitForLanguage(ArcadeSettings.Language.French);
        if (finished) yield break;
        Call(client,"SetMicrophone",true);
        if (!client.IsMicrophoneEnabled) { Finish(false, "Could not start callback test unmuted"); yield break; }
        ((System.Collections.Concurrent.ConcurrentQueue<Action>)Get(client,"callbacks")).Enqueue(() => throw new InvalidOperationException("Synthetic callback failure"));
        Call(client,"Update");
        if((string)Get(client,"failure")!="webrtc.callback" || client.IsMicrophoneEnabled || track.Enabled || source.isPlaying)
        { Finish(false,"Callback failure did not immediately hard-mute"); yield break; }
        ((AudioStreamTrack)Get(client,"remoteAudio")).Dispose();
        if((bool)Call(client,"TransportReady"))
        { Finish(false,"Invalidated remote track incorrectly remains ready"); yield break; }
        Call(client,"Cleanup"); Call(client,"Cleanup");
        if(mic.IsPrepared || mic.Track!=null || Get(client,"peer")!=null || Get(client,"channel")!=null)
        { Finish(false,"Repeated cleanup retained native resources"); yield break; }
        Finish(true,"Production Connect SDP/ICE + bidirectional audio negotiation + RTVI ready + keepalive + actual native mute/unmute/mute + same-peer English/French switching + language gate + saved language on reconnect + invalid destination/write preservation + valid destination persistence/native disposal/muted recovery + public push-to-talk release + nested coroutine failure/disposal + recoverable RTVI error + replacement-track recovery + callback hard mute + invalidated-track readiness + repeated cleanup passed; synthetic fixture, no real model or physical microphone. Stats: "+stats.ToString(Newtonsoft.Json.Formatting.None));
    }
    private static AudioStreamTrack PrepareSyntheticMicrophone(PipecatMicrophone mic,AudioSource source)
    {
        var clip=AudioClip.Create("Synthetic 440Hz input",48000,1,48000,false);
        var samples=new float[48000];
        for(int i=0;i<samples.Length;i++) samples[i]=.15f*Mathf.Sin(2*Mathf.PI*440*i/48000f);
        clip.SetData(samples,0);
        source.clip=clip; source.loop=true;
        var track=new AudioStreamTrack(source) { Loopback=false,Enabled=false };
        Property(mic,"Track",track); Property(mic,"IsPrepared",true); Field(mic,"clip",clip);
        return track;
    }
    private static bool NativeHandleReleased(object wrapper)
    {
        for(Type type=wrapper.GetType();type!=null;type=type.BaseType)
        {
            var field=type.GetField("self",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
            if(field!=null) return (IntPtr)field.GetValue(wrapper)==IntPtr.Zero;
        }
        throw new InvalidOperationException("Pinned WebRTC wrapper native-handle field was not found");
    }
    private IEnumerator CheckDestinationSwitch(PipecatMicrophone mic,AudioSource source)
    {
        object priorPeer=Get(client,"peer");
        object priorChannel=Get(client,"channel");
        var priorTrack=mic.Track;
        var priorConfig=client.Config;
        // Simulate suspension before saving: Reload must dispose the live session,
        // but must not auto-connect to the saved port7860 destination or acquire a device.
        Field(client,"suspended",true);
        if(!client.TrySetConnection(PipecatConnectionMode.LocalNetwork,"192.168.50.10",out string error))
        { Finish(false,"Valid destination was not saved: "+error); yield break; }
        var saved=JObject.Parse(File.ReadAllText(preferencesPath));
        if((string)saved["connectionMode"]!="LocalNetwork" || (string)saved["lanServerAddress"]!="192.168.50.10" ||
            Math.Abs((double)saved["outputVolume"]-0.37)>0.0001 || (string)saved["microphoneDeviceName"]!="fixture-microphone" ||
            client.Config.connectionMode!=PipecatConnectionMode.LocalNetwork || client.Config.lanServerAddress!="192.168.50.10" ||
            ReferenceEquals(priorConfig,client.Config) || Get(client,"peer")!=null || Get(client,"channel")!=null ||
            mic.IsPrepared || mic.Track!=null || client.IsMicrophoneEnabled || source.isPlaying ||
            !NativeHandleReleased(priorPeer) || !NativeHandleReleased(priorChannel) || !NativeHandleReleased(priorTrack))
        { Finish(false,"Destination reload failed to preserve preferences or dispose the old native session"); yield break; }
        yield return null;
        yield return null; // Package audio filters are destroyed at the end of the frame.
        PrepareSyntheticMicrophone(mic,source);
        ArcadeSettings.SetLanguage(ArcadeSettings.Language.French);
        client.Config.serverBaseUrl=fixture;
        Field(client,"suspended",false);
        Field(client,"nextHealthCheck",double.MaxValue); Field(client,"nextConfigCheck",double.MaxValue);
        yield return client.StartCoroutine((IEnumerator)Call(client,"Connect",new Uri(fixture+"/api/offer")));
        if(Get(client,"failure")!=null || !(bool)Call(client,"TransportReady") || client.IsMicrophoneEnabled || mic.Track.Enabled)
        { Finish(false,"Fresh fixture connection did not recover muted after destination reload"); yield break; }
        Call(client,"SetState",VoiceConnectionState.Ready,"ready","Test ready after destination switch");
    }
    private IEnumerator WaitForLegacyAgent()
    {
        var sync = (PipecatLanguageSync)Get(client, "languageSync");
        double until = Time.realtimeSinceStartupAsDouble + 20;
        while (sync.State != VoiceLanguageState.Legacy && Get(client, "failure") == null &&
            Time.realtimeSinceStartupAsDouble < until)
            yield return null;
        if (!sync.CanTransmit || sync.IsSynchronized || sync.State != VoiceLanguageState.Legacy)
            Finish(false, "Older agent did not become available for ordinary conversation");
    }

    private IEnumerator WaitForLanguage(ArcadeSettings.Language language)
    {
        var sync = (PipecatLanguageSync)Get(client, "languageSync");
        double until = Time.realtimeSinceStartupAsDouble + 10;
        while (!sync.IsSynchronized && Get(client, "failure") == null && Time.realtimeSinceStartupAsDouble < until)
            yield return null;
        if (!sync.IsSynchronized || sync.DesiredLanguage != PipecatProtocol.LanguageCode(language))
            Finish(false, "Language did not synchronize: " + language);
    }

    private IEnumerator NestedFailure()
    {
        try { yield return ThrowAfterFrame(); }
        finally { disposedOperations++; }
    }
    private IEnumerator ThrowAfterFrame()
    {
        yield return null;
        throw new InvalidOperationException("Synthetic native/device operation failure");
    }
    private IEnumerator NestedSuccess()
    {
        try { yield return OneFrame(); }
        finally { disposedOperations++; }
    }
    private IEnumerator OneFrame() { yield return null; }
    private IEnumerator ReadStats()
    {
        using(var request=UnityWebRequest.Get(fixture+"/stats"))
        {
            yield return request.SendWebRequest();
            if(request.result!=UnityWebRequest.Result.Success) { stats=null; Finish(false,"Fixture stats HTTP: "+request.error); yield break; }
            stats=JObject.Parse(request.downloadHandler.text);
        }
    }
    private void Finish(bool success,string details)
    {
        if(finished) return;
        finished=true;
        try { if(voice) DestroyImmediate(voice); } catch(Exception ex) { success=false; details+=" Cleanup: "+ex; }
        if(!string.IsNullOrEmpty(preferencesPath) && File.Exists(preferencesPath)) File.Delete(preferencesPath);
        File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(),"client-interop-result.txt"),(success?"PASS\n":"FAIL\n")+details);
        Debug.Log("SEAWOLF_CLIENT_INTEROP "+(success?"PASS ":"FAIL ")+details);
        EditorApplication.Exit(success?0:1);
    }
}