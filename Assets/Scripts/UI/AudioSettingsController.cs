using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Controls Master, Music (BackgroundMusic), and SFX/Ambience volumes without creating any
// extra AudioSources. Values are persisted in PlayerPrefs and applied immediately on change
// as well as at scene startup.
public class AudioSettingsController : MonoBehaviour
{
    public const string MasterPrefKey = "EscapeDeLaOscuridad.MasterVolume";
    public const string MusicPrefKey = "EscapeDeLaOscuridad.MusicVolume";
    public const string SfxPrefKey = "EscapeDeLaOscuridad.SfxVolume";
    public const int DefaultPercent = 100;

    static AudioSettingsController instance;

    int masterPercent = DefaultPercent;
    int musicPercent = DefaultPercent;
    int sfxPercent = DefaultPercent;

    AudioSource musicSource;
    float baseMusicVolume = 0.2f;
    bool musicBaseCaptured;

    AmbientAudio ambientAudio;
    float baseAmbientVolume = 0.8f;
    bool ambientBaseCaptured;

    readonly Dictionary<MonsterAudio, float> baseMonsterVolumes = new Dictionary<MonsterAudio, float>();

    FearAudio fearAudio;
    float baseFearVolume = 0.8f;
    bool fearBaseCaptured;

    PlayerFootsteps playerFootsteps;
    float baseFootstepsVolume = 0.8f;
    bool footstepsBaseCaptured;

    public static int CurrentMasterPercent
    {
        get { return instance != null ? instance.masterPercent : Mathf.Clamp(PlayerPrefs.GetInt(MasterPrefKey, DefaultPercent), 0, 100); }
    }

    public static int CurrentMusicPercent
    {
        get { return instance != null ? instance.musicPercent : Mathf.Clamp(PlayerPrefs.GetInt(MusicPrefKey, DefaultPercent), 0, 100); }
    }

    public static int CurrentSfxPercent
    {
        get { return instance != null ? instance.sfxPercent : Mathf.Clamp(PlayerPrefs.GetInt(SfxPrefKey, DefaultPercent), 0, 100); }
    }

    public static float SfxScale
    {
        get { return CurrentSfxPercent / 100f; }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        masterPercent = Mathf.Clamp(PlayerPrefs.GetInt(MasterPrefKey, DefaultPercent), 0, 100);
        musicPercent = Mathf.Clamp(PlayerPrefs.GetInt(MusicPrefKey, DefaultPercent), 0, 100);
        sfxPercent = Mathf.Clamp(PlayerPrefs.GetInt(SfxPrefKey, DefaultPercent), 0, 100);

        ApplyAll();
    }

    void Start()
    {
        ApplyAll();
        StartCoroutine(ApplyAfterSceneStart());
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    IEnumerator ApplyAfterSceneStart()
    {
        // AmbientAudio.Start() attaches PlayerFootsteps and MonsterAudio dynamically; re-apply once
        // all Start() methods have finished so every channel reflects the saved SFX preference.
        yield return null;
        ApplySfx();
    }

    public void SetMasterPercent(int value)
    {
        masterPercent = Mathf.Clamp(value, 0, 100);
        PlayerPrefs.SetInt(MasterPrefKey, masterPercent);
        PlayerPrefs.Save();
        ApplyMaster();
    }

    public void SetMusicPercent(int value)
    {
        musicPercent = Mathf.Clamp(value, 0, 100);
        PlayerPrefs.SetInt(MusicPrefKey, musicPercent);
        PlayerPrefs.Save();
        ApplyMusic();
    }

    public void SetSfxPercent(int value)
    {
        sfxPercent = Mathf.Clamp(value, 0, 100);
        PlayerPrefs.SetInt(SfxPrefKey, sfxPercent);
        PlayerPrefs.Save();
        ApplySfx();
    }

    public static void RestoreDefaults()
    {
        if (instance != null)
        {
            instance.SetMasterPercent(DefaultPercent);
            instance.SetMusicPercent(DefaultPercent);
            instance.SetSfxPercent(DefaultPercent);
            return;
        }

        PlayerPrefs.SetInt(MasterPrefKey, DefaultPercent);
        PlayerPrefs.SetInt(MusicPrefKey, DefaultPercent);
        PlayerPrefs.SetInt(SfxPrefKey, DefaultPercent);
        PlayerPrefs.Save();
    }

    void ApplyAll()
    {
        ApplyMaster();
        ApplyMusic();
        ApplySfx();
    }

    void ApplyMaster()
    {
        AudioListener.volume = masterPercent / 100f;
    }

    void ApplyMusic()
    {
        if (musicSource == null)
        {
            GameObject bgm = GameObject.Find("BackgroundMusic");
            if (bgm != null) musicSource = bgm.GetComponent<AudioSource>();
        }

        if (musicSource == null) return;

        if (!musicBaseCaptured)
        {
            baseMusicVolume = musicSource.volume;
            musicBaseCaptured = true;
        }

        musicSource.volume = baseMusicVolume * (musicPercent / 100f);
    }

    void ApplySfx()
    {
        float scale = sfxPercent / 100f;

        if (ambientAudio == null) ambientAudio = FindFirstObjectByType<AmbientAudio>();
        if (ambientAudio != null)
        {
            if (!ambientBaseCaptured)
            {
                baseAmbientVolume = ambientAudio.masterVolume;
                ambientBaseCaptured = true;
            }
            ambientAudio.masterVolume = baseAmbientVolume * scale;
        }

        // The forest has three monsters: the slider must reach every one of them, including the
        // one that is still asleep when the scene starts (it wakes up when the radio is used).
        foreach (MonsterAudio audio in FindObjectsByType<MonsterAudio>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (audio == null) continue;

            float baseVolume;
            if (!baseMonsterVolumes.TryGetValue(audio, out baseVolume))
            {
                baseVolume = audio.masterVolume;
                baseMonsterVolumes[audio] = baseVolume;
            }

            audio.masterVolume = baseVolume * scale;
        }

        if (fearAudio == null) fearAudio = FindFirstObjectByType<FearAudio>();
        if (fearAudio != null)
        {
            if (!fearBaseCaptured)
            {
                baseFearVolume = fearAudio.masterVolume;
                fearBaseCaptured = true;
            }
            fearAudio.masterVolume = baseFearVolume * scale;
        }

        if (playerFootsteps == null) playerFootsteps = FindFirstObjectByType<PlayerFootsteps>();
        if (playerFootsteps != null)
        {
            if (!footstepsBaseCaptured)
            {
                baseFootstepsVolume = playerFootsteps.masterVolume;
                footstepsBaseCaptured = true;
            }
            playerFootsteps.masterVolume = baseFootstepsVolume * scale;
        }
    }
}
