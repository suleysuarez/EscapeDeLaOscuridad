using System.Collections.Generic;
using UnityEngine;

// Procedural animation of the monster: it moves the joints of the model (Hips, Spine, Neck,
// Head, Shoulder*, Elbow*, Hip*, Knee*, Finger*) with sines and noise, so no animation
// files are needed. The AI only has to call SetState().
// The model faces +Z and every limb hangs along -Y, so a negative X rotation swings a limb forward.
public class MonsterAnimator : MonoBehaviour
{
    public enum AnimState { Idle, Walk, Run, Search, React, Capture }

    public AnimState state = AnimState.Idle;

    [Tooltip("Scales the walking/running rhythm (use the agent speed / its normal speed).")]
    public float speedMultiplier = 1f;

    [Tooltip("How fast the pose follows the target pose. Higher = snappier.")]
    public float blendSharpness = 7f;

    static readonly string[] JointNames =
    {
        "Hips", "Spine", "Neck", "Head",
        "ShoulderL", "ElbowL", "ShoulderR", "ElbowR",
        "HipL", "KneeL", "HipR", "KneeR",
        "FingerL1", "FingerL2", "FingerL3", "FingerL4",
        "FingerR1", "FingerR2", "FingerR3", "FingerR4"
    };

    private readonly Dictionary<string, Transform> joints = new Dictionary<string, Transform>();
    private readonly Dictionary<string, Quaternion> rest = new Dictionary<string, Quaternion>();
    private readonly Dictionary<string, Vector3> target = new Dictionary<string, Vector3>();
    private readonly Dictionary<string, Vector3> current = new Dictionary<string, Vector3>();

    private Transform body;
    private Vector3 bodyRest;
    private float bodyY;
    private float bodyTargetY;
    private float bodyShake;
    private float phase;
    private float time;

    public void SetState(AnimState newState)
    {
        state = newState;
    }

    void Awake()
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);

        foreach (string name in JointNames)
        {
            foreach (Transform t in all)
            {
                if (t.name != name) continue;

                joints[name] = t;
                rest[name] = t.localRotation;
                target[name] = Vector3.zero;
                current[name] = Vector3.zero;
                break;
            }
        }

        foreach (Transform t in all)
        {
            if (t.name == "Body") { body = t; bodyRest = t.localPosition; break; }
        }
    }

    void Update()
    {
#if UNITY_EDITOR
        // Preview keys (Editor only), letters not used by the game (laptops use F1-F12 for brightness...):
        // U Idle, I Walk, O Run, J Search, K React, L Capture.
        if (Input.GetKeyDown(KeyCode.U)) state = AnimState.Idle;
        if (Input.GetKeyDown(KeyCode.I)) state = AnimState.Walk;
        if (Input.GetKeyDown(KeyCode.O)) state = AnimState.Run;
        if (Input.GetKeyDown(KeyCode.J)) state = AnimState.Search;
        if (Input.GetKeyDown(KeyCode.K)) state = AnimState.React;
        if (Input.GetKeyDown(KeyCode.L)) state = AnimState.Capture;
#endif

        time += Time.deltaTime;
        ComputeTargetPose();

        float k = 1f - Mathf.Exp(-blendSharpness * Time.deltaTime);

        foreach (KeyValuePair<string, Transform> pair in joints)
        {
            string name = pair.Key;
            current[name] = Vector3.Lerp(current[name], target[name], k);
            pair.Value.localRotation = rest[name] * Quaternion.Euler(current[name]);
        }

        if (body != null)
        {
            bodyY = Mathf.Lerp(bodyY, bodyTargetY, k);
            body.localPosition = bodyRest + new Vector3(Mathf.Sin(time * 45f) * bodyShake, bodyY, 0f);
        }
    }

    // ---------- Poses ----------

    void ComputeTargetPose()
    {
        foreach (string name in JointNames) target[name] = Vector3.zero;
        bodyTargetY = 0f;
        bodyShake = 0f;

        float curl = -18f, spread = 3f, twitch = 6f;

        switch (state)
        {
            case AnimState.Idle:
                Idle();
                break;

            case AnimState.Walk:
                Gait(1.15f, 28f, 4f, 14f, 0.05f, 14f);
                curl = -25f; spread = 4f; twitch = 10f;
                break;

            case AnimState.Run:
                Gait(2.3f, 52f, 10f, 55f, 0.12f, 6f);
                curl = -35f; spread = 8f; twitch = 4f;
                break;

            case AnimState.Search:
                Search();
                twitch = 14f; spread = 6f;
                break;

            case AnimState.React:
                React();
                curl = -8f; spread = 14f; twitch = 3f;
                break;

            case AnimState.Capture:
                Capture();
                curl = -4f; spread = 22f; twitch = 2f;
                break;
        }

        Fingers(curl, spread, twitch);
    }

    // Standing still: slow breathing, a hunched back and a head that tilts and twitches.
    void Idle()
    {
        float breathe = Mathf.Sin(time * 1.4f);

        Set("Spine", 4f + breathe * 1.5f, 0f, Mathf.Sin(time * 0.5f) * 2f);
        Set("Neck", 10f, 0f, 8f);

        float twitchHead = Noise(3f, 2.2f) > 0.82f ? 12f : 0f; // sudden jerk, now and then
        Set("Head", Noise(2f, 0.4f) * 8f, Noise(1f, 0.3f) * 22f, Mathf.Sin(time * 0.23f) * 6f + 6f + twitchHead);

        Set("ShoulderL", -6f + breathe, 0f, -4f);
        Set("ShoulderR", -4f - breathe, 0f, 4f);
        Set("ElbowL", -14f, 0f, 0f);
        Set("ElbowR", -10f, 0f, 0f);
        bodyTargetY = breathe * 0.01f;
    }

    // Walking or running. Uneven on purpose: the right leg is shorter and the head tilts.
    void Gait(float frequency, float legSwing, float lean, float armSwing, float bob, float headTilt)
    {
        phase += Time.deltaTime * Mathf.PI * 2f * frequency * Mathf.Max(0.2f, speedMultiplier);
        float s = Mathf.Sin(phase);

        Set("HipL", -s * legSwing, 0f, 0f);
        Set("HipR", s * legSwing * 0.75f, 0f, 0f);
        Set("KneeL", 10f + legSwing * 1.1f * Mathf.Max(0f, Mathf.Sin(phase + 1.2f)), 0f, 0f);
        Set("KneeR", 12f + legSwing * 0.9f * Mathf.Max(0f, Mathf.Sin(phase + Mathf.PI + 1.2f)), 0f, 0f);

        Set("ShoulderL", s * armSwing - 8f, 0f, -5f);
        Set("ShoulderR", -s * armSwing * 0.8f - 8f, 0f, 5f);
        Set("ElbowL", -25f - armSwing * 0.6f * Mathf.Max(0f, -s), 0f, 0f);
        Set("ElbowR", -25f - armSwing * 0.6f * Mathf.Max(0f, s), 0f, 0f);

        Set("Hips", 0f, s * 8f, 0f);
        Set("Spine", lean, -s * 6f, s * 4f);
        Set("Neck", lean * 0.6f, 0f, headTilt * 0.5f);
        Set("Head", 4f + Noise(5f, 1.5f) * 4f, Noise(6f, 0.8f) * 12f, headTilt + Noise(7f, 2f) * 5f);

        bodyTargetY = Mathf.Abs(s) * bob + (s > 0f ? 0.02f : 0f);
    }

    // Standing, turning the head slowly from side to side with the arms a little apart.
    void Search()
    {
        Idle();

        float scan = Mathf.Sin(time * 0.45f);
        Set("Spine", 7f, scan * 14f, 0f);
        Set("Neck", 16f, scan * 12f, 4f);
        Set("Head", 14f, scan * 55f, 4f + Noise(9f, 3f) * 6f);
        Set("ShoulderL", -10f, 0f, -14f);
        Set("ShoulderR", -10f, 0f, 14f);
    }

    // Heard something: the body freezes, arches back and the head snaps to one side, trembling.
    void React()
    {
        Set("Spine", -6f, 0f, 0f);
        Set("Neck", -8f, 0f, 0f);
        Set("Head", -4f, 38f + Mathf.Sin(time * 35f) * 2f, 22f);
        Set("ShoulderL", -22f, 0f, -10f);
        Set("ShoulderR", -22f, 0f, 10f);
        Set("ElbowL", -38f, 0f, 0f);
        Set("ElbowR", -38f, 0f, 0f);
        bodyShake = 0.012f;
    }

    // Catching the player: lunge forward with both long arms stretched out.
    void Capture()
    {
        Set("Spine", 32f, 0f, 0f);
        Set("Neck", -12f, 0f, 0f);
        Set("Head", -18f + Mathf.Sin(time * 30f) * 2f, 0f, 0f);
        Set("ShoulderL", -85f, 0f, -12f);
        Set("ShoulderR", -85f, 0f, 12f);
        Set("ElbowL", -8f, 0f, 0f);
        Set("ElbowR", -8f, 0f, 0f);
        Set("HipL", -18f, 0f, 0f);
        Set("HipR", 14f, 0f, 0f);
        bodyTargetY = 0.04f;
        bodyShake = 0.01f;
    }

    // The four long fingers of each hand curl, spread apart and twitch on their own rhythm.
    void Fingers(float curl, float spread, float twitch)
    {
        for (int i = 0; i < 4; i++)
        {
            float wiggle = twitch * Mathf.Sin(time * (3f + i * 1.3f) + i * 1.7f);
            float fan = (i - 1.5f) * spread;

            Set("FingerL" + (i + 1), curl + wiggle, 0f, fan);
            Set("FingerR" + (i + 1), curl - wiggle, 0f, fan);
        }
    }

    void Set(string joint, float x, float y, float z)
    {
        if (target.ContainsKey(joint)) target[joint] = new Vector3(x, y, z);
    }

    // Smooth noise in the range -1..1.
    float Noise(float seed, float speed)
    {
        return (Mathf.PerlinNoise(time * speed, seed) - 0.5f) * 2f;
    }
}
