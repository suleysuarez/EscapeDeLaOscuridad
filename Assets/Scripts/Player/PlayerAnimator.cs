using System.Collections.Generic;
using UnityEngine;

// Procedural animation of the player's body (no animation files): it moves the joints of the model with sines and
// noise, from what the player is doing. Everything is a small change (a delta) added to the resting pose that the
// model has, and every joint follows its target smoothly, so the movements are never abrupt or robotic.
//   Idle     breathing, weight shifting from one leg to the other, the head looking around slowly
//   Walk     legs, knees and ankles, arms opposite to the legs, a twist of the hips and a little bob
//   Run      the same, bigger and quicker, leaning forward, arms bent
//   Crouch   (Left Ctrl) hips low, knees bent, back leaning forward, head up
//   Hide     curled up, arms hugging the chest (used when he steps into a wardrobe)
//   Caught   flinching back with the arms up in front of the face, then falling backwards
// The right hand holds the flashlight, so that arm stays almost still and the flashlight keeps pointing ahead.
// The lens of the flashlight in his hand shines when the light is on (F).
// In this model a negative X rotation swings a hanging limb forward, and a positive one swings it back.
public class PlayerAnimator : MonoBehaviour
{
    private enum J
    {
        Hips, Spine, Chest, Neck, Head, ShoulderL, ElbowL, ShoulderR, ElbowR,
        HipL, KneeL, AnkleL, HipR, KneeR, AnkleR
    }

    private enum PoseKind { Normal, Hide, Caught }

    private static readonly string[] Names =
    {
        "Hips", "Spine", "Chest", "Neck", "Head", "ShoulderL", "ElbowL", "ShoulderR", "ElbowR",
        "HipL", "KneeL", "AnkleL", "HipR", "KneeR", "AnkleR"
    };

    private Transform[] joints;
    private Quaternion[] rest;
    private Vector3[] target;
    private Vector3[] current;

    private Transform body;
    private Vector3 bodyRestPosition;
    private Quaternion bodyRestRotation;
    private float bodyY, bodyZ, bodyTilt, bodyShake;

    [Tooltip("The item that makes the flashlight appear in his hand (the name used in PlayerItems).")]
    public string flashlightItem = "Linterna";

    private CharacterController controller;
    private PlayerMotion motion;
    private PlayerRun run;
    private PlayerCrouch crouch;
    private PlayerItems items;
    private CameraViewSwitch viewSwitch;
    private GameObject[] flashlightPieces = new GameObject[0];
    private float carryBlend;

    private Light flashlightLight;
    private Material lensMaterial;

    private PoseKind pose = PoseKind.Normal;
    private float poseTime;

    private float time;
    private float phase;
    private float speedSmooth;
    private float runBlend, crouchBlend, hideBlend, caughtBlend;
    private float lookTimer;
    private float lookTarget;

    // ---------- Called by other scripts ----------

    // Curled up pose (the player stepping into or out of a hiding place).
    public void SetHiding(bool hiding)
    {
        if (pose == PoseKind.Caught) return;
        pose = hiding ? PoseKind.Hide : PoseKind.Normal;
        poseTime = 0f;
    }

    // The monster has caught the player.
    public void PlayCaught()
    {
        pose = PoseKind.Caught;
        poseTime = 0f;
    }

    // ---------- Setup ----------

    void Start()
    {
        controller = GetComponent<CharacterController>();
        motion = PlayerMotion.Of(gameObject);
        run = GetComponent<PlayerRun>();
        crouch = GetComponent<PlayerCrouch>();
        items = GetComponent<PlayerItems>();

        Transform model = transform.Find("Model");
        if (model == null)
        {
            enabled = false;
            return;
        }

        joints = new Transform[Names.Length];
        rest = new Quaternion[Names.Length];
        target = new Vector3[Names.Length];
        current = new Vector3[Names.Length];

        Transform[] all = model.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < Names.Length; i++)
        {
            foreach (Transform t in all)
            {
                if (t.name == Names[i]) { joints[i] = t; rest[i] = t.localRotation; break; }
            }
        }

        foreach (Transform t in all)
        {
            if (t.name == "Body") { body = t; bodyRestPosition = t.localPosition; bodyRestRotation = t.localRotation; break; }
        }

        // The flashlight: its light is a child of the player (it always points where he looks); the lens in his hand
        // shines when that light is on.
        Transform lightObject = transform.Find("Flashlight");
        if (lightObject != null) flashlightLight = lightObject.GetComponent<Light>();

        List<GameObject> pieces = new List<GameObject>();
        foreach (Transform t in all)
        {
            if (t.name == "Flashlight" || t.name == "FlashlightLens") pieces.Add(t.gameObject);

            if (t.name != "FlashlightLens") continue;
            Renderer r = t.GetComponent<Renderer>();
            if (r != null) lensMaterial = r.material; // an own copy, so only this lens changes
        }
        flashlightPieces = pieces.ToArray();
    }

    // ---------- Every frame ----------

    void Update()
    {
        if (joints == null) return;

        float dt = Time.deltaTime;
        time += dt;
        poseTime += dt;

        // What is the player doing?
        // The REAL speed (CharacterController.velocity only shows the gravity move, see PlayerMotion).
        float realSpeed = motion != null && controller != null && controller.enabled ? motion.Speed : 0f;
        speedSmooth = Mathf.Lerp(speedSmooth, realSpeed, 1f - Mathf.Exp(-10f * dt));

        bool running = run != null && run.IsRunning;
        bool crouching = crouch != null && crouch.IsCrouching;

        // The flashlight is in his hand only while he carries it (he has to find it first) and the body is seen.
        bool carrying = items != null && items.Has(flashlightItem);
        if (viewSwitch == null) viewSwitch = FindFirstObjectByType<CameraViewSwitch>();
        bool firstPerson = viewSwitch != null && viewSwitch.IsFirstPerson;
        SetFlashlightVisible(carrying && !firstPerson);
        carryBlend = Mathf.MoveTowards(carryBlend, carrying ? 1f : 0f, 4f * dt);

        runBlend = Mathf.MoveTowards(runBlend, running ? 1f : 0f, 5f * dt);
        crouchBlend = Mathf.MoveTowards(crouchBlend, crouching ? 1f : 0f, 5f * dt);
        hideBlend = Mathf.MoveTowards(hideBlend, pose == PoseKind.Hide ? 1f : 0f, 4f * dt);
        caughtBlend = Mathf.MoveTowards(caughtBlend, pose == PoseKind.Caught ? 1f : 0f, 9f * dt);

        ComputePose(dt);

        // Each joint follows its target (quicker when he is caught).
        float sharpness = pose == PoseKind.Caught ? 16f : 11f;
        float k = 1f - Mathf.Exp(-sharpness * dt);

        for (int i = 0; i < joints.Length; i++)
        {
            if (joints[i] == null) continue;
            current[i] = Vector3.Lerp(current[i], target[i], k);
            joints[i].localRotation = rest[i] * Quaternion.Euler(current[i]);
        }

        if (body != null)
        {
            Vector3 shake = new Vector3(Mathf.Sin(time * 47f), 0f, Mathf.Cos(time * 39f)) * bodyShake;
            body.localPosition = bodyRestPosition + new Vector3(0f, bodyY, bodyZ) + shake;
            body.localRotation = bodyRestRotation * Quaternion.Euler(bodyTilt, 0f, 0f);
        }

        UpdateFlashlightLens();
    }

    void SetFlashlightVisible(bool visible)
    {
        foreach (GameObject piece in flashlightPieces)
        {
            if (piece != null && piece.activeSelf != visible) piece.SetActive(visible);
        }
    }

    // The lens glows when the light is on.
    void UpdateFlashlightLens()
    {
        if (lensMaterial == null || flashlightLight == null) return;

        bool on = flashlightLight.enabled;
        Color glow = on ? new Color(1f, 0.9f, 0.6f) * 2.2f : new Color(0.05f, 0.05f, 0.05f);
        lensMaterial.EnableKeyword("_EMISSION");
        lensMaterial.SetColor("_EmissionColor", glow);
        lensMaterial.SetColor("_BaseColor", on ? new Color(1f, 0.95f, 0.75f) : new Color(0.3f, 0.3f, 0.32f));
    }

    // ---------- The pose ----------

    void ComputePose(float dt)
    {
        for (int i = 0; i < target.Length; i++) target[i] = Vector3.zero;
        bodyY = 0f; bodyZ = 0f; bodyTilt = 0f; bodyShake = 0f;

        float g = Mathf.Clamp01(speedSmooth / 3.2f);   // how much he is walking (0 = standing)
        float r = runBlend, c = crouchBlend, h = hideBlend, caught = caughtBlend;
        float stand = 1f - Mathf.Max(h, caught);

        // ---- standing: breathing, weight shift, looking around ----
        float breathe = Mathf.Sin(time * 1.7f);
        float shift = Mathf.Sin(time * 0.37f) * (1f - g);

        Add(J.Spine, breathe * 0.7f, 0f, -shift * 2f);
        Add(J.Chest, breathe * 1.2f, 0f, 0f);
        Add(J.Hips, 0f, 0f, shift * 3f);
        Add(J.KneeL, Mathf.Max(0f, shift) * 5f * stand, 0f, 0f);
        Add(J.KneeR, Mathf.Max(0f, -shift) * 5f * stand, 0f, 0f);

        // The head looks around now and then (less when he moves).
        lookTimer -= dt;
        if (lookTimer <= 0f)
        {
            lookTimer = Random.Range(2.5f, 5.5f);
            lookTarget = Random.Range(-28f, 28f);
        }
        float look = Mathf.Lerp(0f, lookTarget, 1f - g * 0.7f);
        Add(J.Head, Noise(2f, 0.5f) * 3f, look * stand, Noise(3f, 0.4f) * 2f);

        // The left arm hangs and sways a little; the right one holds the flashlight steady.
        Add(J.ShoulderL, breathe * 0.8f, 0f, 0f);
        Add(J.ElbowL, 0f, 0f, 0f);
        float free = 1f - carryBlend;                     // 1 = empty-handed
        Add(J.ShoulderR, Mathf.Sin(time * 0.9f) * 1.0f + 25f * free, 0f, -8f * free);
        Add(J.ElbowR, Mathf.Sin(time * 1.1f) * 1.2f + 40f * free, 0f, 0f);

        // ---- walking and running ----
        if (g > 0.01f)
        {
            float stride = Mathf.Lerp(1.7f, 2.3f, r) * Mathf.Lerp(1f, 0.7f, c);   // metres per full cycle
            phase += Mathf.PI * 2f * (speedSmooth / stride) * dt;

            float s = Mathf.Sin(phase), cs = Mathf.Cos(phase);
            float legAmp = Mathf.Lerp(26f, 46f, r) * g * Mathf.Lerp(1f, 0.45f, c);
            float kneeAmp = Mathf.Lerp(38f, 74f, r) * g * Mathf.Lerp(1f, 0.6f, c);
            float armAmp = Mathf.Lerp(20f, 52f, r) * g * (1f - c * 0.5f);

            // Left leg forward when s > 0 (forward = negative X); the right one is half a cycle behind.
            float hipL = -s * legAmp, hipR = s * legAmp;
            float kneeL = kneeAmp * Mathf.Max(0f, cs);
            float kneeR = kneeAmp * Mathf.Max(0f, -cs);

            Add(J.HipL, hipL, 0f, 0f);
            Add(J.HipR, hipR, 0f, 0f);
            Add(J.KneeL, kneeL, 0f, 0f);
            Add(J.KneeR, kneeR, 0f, 0f);
            Add(J.AnkleL, -0.4f * (hipL + kneeL), 0f, 0f);   // the foot stays flatter
            Add(J.AnkleR, -0.4f * (hipR + kneeR), 0f, 0f);

            // Hips twist and the shoulders answer the other way; the body rises and falls with every step.
            Add(J.Hips, 0f, s * Mathf.Lerp(5f, 9f, r) * g, 0f);
            Add(J.Spine, Mathf.Lerp(2f, 10f, r) * g, -s * 4f * g, 0f);
            Add(J.Chest, 0f, -s * 3f * g, 0f);
            Add(J.Head, 0f, s * 4f * g, 0f);                 // the head stays looking ahead
            bodyY += -Mathf.Abs(s) * Mathf.Lerp(0.025f, 0.06f, r) * g;

            // The left arm swings against the left leg (bent more when running); the right arm holds the flashlight.
            Add(J.ShoulderL, s * armAmp, 0f, 0f);
            Add(J.ElbowL, -Mathf.Lerp(8f, 42f, r) * g, 0f, 0f);
            Add(J.ShoulderR, cs * Mathf.Lerp(3f, 9f, r) * g * carryBlend - s * armAmp * free, 0f, 0f);
            Add(J.ElbowR, (-Mathf.Lerp(0f, 24f, r) * g + s * 2f * g) * carryBlend - Mathf.Lerp(8f, 42f, r) * g * free, 0f, 0f);
        }

        // ---- crouching ----
        if (c > 0.001f)
        {
            Add(J.HipL, -52f * c, 0f, 0f);
            Add(J.HipR, -52f * c, 0f, 0f);
            Add(J.KneeL, 94f * c, 0f, 0f);
            Add(J.KneeR, 94f * c, 0f, 0f);
            Add(J.AnkleL, -42f * c, 0f, 0f);
            Add(J.AnkleR, -42f * c, 0f, 0f);
            Add(J.Spine, 24f * c, 0f, 0f);
            Add(J.Chest, 8f * c, 0f, 0f);
            Add(J.Neck, -18f * c, 0f, 0f);                    // the head stays up, looking ahead
            Add(J.Head, -8f * c, 0f, 0f);
            Add(J.ShoulderL, -22f * c, 0f, 0f);               // the free hand reaches forward for balance
            Add(J.ElbowL, -25f * c, 0f, 0f);
            Add(J.ShoulderR, 6f * c, 0f, 0f);
            bodyY += -0.30f * c;
            bodyZ += -0.10f * c;
        }

        // ---- hiding: curled up, arms hugging the chest ----
        if (h > 0.001f)
        {
            Add(J.HipL, -72f * h, 0f, 0f);
            Add(J.HipR, -72f * h, 0f, 0f);
            Add(J.KneeL, 112f * h, 0f, 0f);
            Add(J.KneeR, 112f * h, 0f, 0f);
            Add(J.AnkleL, -40f * h, 0f, 0f);
            Add(J.AnkleR, -40f * h, 0f, 0f);
            Add(J.Spine, 36f * h, 0f, 0f);
            Add(J.Chest, 12f * h, 0f, 0f);
            Add(J.Neck, 10f * h, 0f, 0f);
            Add(J.Head, 12f * h, 0f, 0f);
            Add(J.ShoulderL, -28f * h, 0f, 14f * h);
            Add(J.ShoulderR, -2f * h, 0f, -14f * h);
            Add(J.ElbowL, -85f * h, 0f, 0f);
            Add(J.ElbowR, -40f * h, 0f, 0f);
            bodyY += -0.36f * h;
            bodyZ += -0.12f * h;
        }

        // ---- caught: flinches back, arms up in front of the face, then falls backwards ----
        if (caught > 0.001f)
        {
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((poseTime - 0.25f) / 0.4f));

            Add(J.Spine, -22f * caught, 0f, 0f);
            Add(J.Chest, -10f * caught, 0f, 0f);
            Add(J.Neck, -8f * caught, 0f, 0f);
            Add(J.Head, -16f * caught, 28f * caught, 0f);
            Add(J.ShoulderL, -70f * caught, 0f, 18f * caught);
            Add(J.ShoulderR, -42f * caught, 0f, -18f * caught);
            Add(J.ElbowL, -80f * caught, 0f, 0f);
            Add(J.ElbowR, -60f * caught, 0f, 0f);
            Add(J.HipL, -18f * caught, 0f, 0f);
            Add(J.HipR, -10f * caught, 0f, 0f);
            Add(J.KneeL, 45f * caught, 0f, 0f);
            Add(J.KneeR, 38f * caught, 0f, 0f);

            bodyY += -0.12f * caught - 0.10f * fall;
            bodyZ += -0.08f * caught;
            bodyTilt = -34f * fall * caught;
            bodyShake = 0.012f * caught * (1f - fall);
        }
    }

    void Add(J joint, float x, float y, float z)
    {
        target[(int)joint] += new Vector3(x, y, z);
    }

    // Smooth noise in the range -1..1.
    float Noise(float seed, float speed)
    {
        return (Mathf.PerlinNoise(time * speed, seed) - 0.5f) * 2f;
    }
}
