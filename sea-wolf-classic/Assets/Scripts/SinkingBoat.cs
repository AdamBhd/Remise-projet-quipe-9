using UnityEngine;

public class SinkingBoat : MonoBehaviour
{
    private const float SinkingStartDelay = 0.5f;

    private float sinkingSpeed;
    private float sinkingDuration;
    private float delayElapsed;
    private float elapsed;
    private bool isSinking;

    public void StartSinking(float speed, float duration)
    {
        sinkingSpeed = speed;
        sinkingDuration = duration;
        delayElapsed = 0f;
        elapsed = 0f;
        isSinking = false;
    }

    private void Update()
    {
        if (!isSinking)
        {
            delayElapsed += Time.deltaTime;
            if (delayElapsed < SinkingStartDelay) return;

            isSinking = true;
        }

        transform.Translate(Vector3.down * sinkingSpeed * Time.deltaTime, Space.World);
        elapsed += Time.deltaTime;

        if (elapsed >= sinkingDuration)
        {
            Destroy(gameObject);
        }
    }
}