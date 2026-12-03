using UnityEngine;
using UnityEngine.InputSystem;

namespace SeaWolf.Voice
{
    /// <summary>
    /// Owns one push-to-talk action independently of scene-owned gameplay actions.
    /// Hold the right grip (unused by gameplay) to talk; release to mute.
    /// Holding M does the same, to test the agent in the editor or a desktop build without a headset.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PipecatVoiceInput : MonoBehaviour
    {
        private InputAction pushToTalk;

        private void OnEnable()
        {
            DisposeAction();
            pushToTalk = new InputAction("PushToTalk", InputActionType.Button);
            pushToTalk.AddBinding("<XRController>{RightHand}/{GripButton}");
            pushToTalk.AddBinding("<Keyboard>/m");
            pushToTalk.Enable();
        }

        private void OnDisable()
        {
            PipecatVoiceClient.Instance?.SetPushToTalk(false);
            DisposeAction();
        }

        private void OnDestroy() => DisposeAction();

        private void Update()
        {
            if (pushToTalk == null) return;
            PipecatVoiceClient.Instance?.SetPushToTalk(pushToTalk.IsPressed());
        }

        private void DisposeAction()
        {
            if (pushToTalk == null) return;
            pushToTalk.Disable();
            pushToTalk.Dispose();
            pushToTalk = null;
        }
    }
}
