using UnityEngine;

/// <summary>
/// A failing street lamp: steady for a few seconds, then it stutters and
/// sometimes goes dark for a moment. Assign its light and its lit bulb.
/// </summary>
public class FlickeringLamp : MonoBehaviour
{
    [SerializeField] Light lamp;
    [SerializeField] Renderer litBulb;
    [SerializeField] Vector2 steadySeconds = new Vector2(3f, 9f);
    [SerializeField] Vector2 darkSeconds = new Vector2(0.4f, 1.6f);
    [SerializeField, Range(0f, 1f)] float darkChance = 0.35f;

    float timer;
    int stutters;
    bool lit = true;

    void OnEnable()
    {
        stutters = 0;
        Set(true);
        timer = Random.Range(steadySeconds.x, steadySeconds.y);
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        // steady spell over: start a burst of stutters
        if (stutters == 0) stutters = Random.Range(2, 5) * 2;

        stutters--;
        Set(!lit);

        if (stutters > 0)
        {
            bool longDark = !lit && stutters == 1 && Random.value < darkChance;
            timer = longDark ? Random.Range(darkSeconds.x, darkSeconds.y) : Random.Range(0.04f, 0.14f);
        }
        else
        {
            timer = Random.Range(steadySeconds.x, steadySeconds.y);
        }
    }

    void Set(bool on)
    {
        lit = on;
        if (lamp != null) lamp.enabled = on;
        if (litBulb != null) litBulb.enabled = on;
    }
}
