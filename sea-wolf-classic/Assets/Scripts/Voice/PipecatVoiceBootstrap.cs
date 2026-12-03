using System.Collections;
using UnityEngine;

namespace SeaWolf.Voice
{
    /// <summary>Installs the voice service for every launch scene, including direct Editor Play.</summary>
    [DisallowMultipleComponent]
    public sealed class PipecatVoiceBootstrap : MonoBehaviour
    {
        private Coroutine pendingStart;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            // Finding a surviving component also handles Play Mode with domain AND scene reload disabled.
            var bootstrap = FindAnyObjectByType<PipecatVoiceBootstrap>(FindObjectsInactive.Include);
            var client = FindAnyObjectByType<PipecatVoiceClient>(FindObjectsInactive.Include);
            GameObject root = bootstrap != null ? bootstrap.gameObject
                : client != null ? client.gameObject : new GameObject("Pipecat Voice");
            if (root.transform.parent != null) root.transform.SetParent(null, true);
            DontDestroyOnLoad(root);

            EnsureComponent<PipecatMicrophone>(root);
            EnsureComponent<PipecatVoiceClient>(root);
            EnsureComponent<PipecatPlayerContextPublisher>(root).BeginObservation();
            EnsureComponent<PipecatVoiceInput>(root);
            EnsureComponent<PipecatListeningIndicator>(root);
            bootstrap = EnsureComponent<PipecatVoiceBootstrap>(root);
            if (!root.activeSelf) root.SetActive(true);
            bootstrap.enabled = true;
            bootstrap.QueueSessionStart();
        }

        private static T EnsureComponent<T>(GameObject root) where T : Component
        {
            T component = root.GetComponent<T>();
            return component != null ? component : root.AddComponent<T>();
        }

        private void QueueSessionStart()
        {
            if (pendingStart != null) StopCoroutine(pendingStart);
            pendingStart = StartCoroutine(BeginAfterSceneInitialization());
        }

        private IEnumerator BeginAfterSceneInitialization()
        {
            // Unity.WebRTC initializes its automatic native context AfterSceneLoad.
            // Creating the managed components earlier is safe, but native peers/tracks must wait.
            yield return null;
            pendingStart = null;
            if (isActiveAndEnabled && TryGetComponent<PipecatVoiceClient>(out var client)) client.BeginSession();
        }

        private void OnDisable()
        {
            if (pendingStart == null) return;
            StopCoroutine(pendingStart);
            pendingStart = null;
        }
    }
}
