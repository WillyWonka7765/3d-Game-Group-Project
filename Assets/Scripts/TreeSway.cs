using UnityEngine;

public class TreeSway : MonoBehaviour
{
    [SerializeField] float angle = 1.3f;
    [SerializeField] float speed = 0.3f;
    Quaternion start;
    float phase;

    void Awake()
    {
        start = transform.localRotation;
        phase = Random.value * 100f;
    }

    void Update()
    {
        float t = Time.time * speed + phase;
        float x = (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * angle;
        float z = (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * angle;
        transform.localRotation = start * Quaternion.Euler(x, 0f, z);
    }
}
