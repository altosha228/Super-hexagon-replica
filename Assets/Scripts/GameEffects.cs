using UnityEngine;

public class GameEffects : MonoBehaviour
{
    [Header("ссылки")]
    public Wall_spawner spawner;
    public Map map;
    public Transform cameraPivot;
    public IntensityAnalyzer intensityAnalyzer;
    public Material mat_Foreground;
    public Material mat_Background;
    public Material mat_BackgroundAlt;

    [Header("Звуки")]
    public AudioSource audioSource;
    [Range(0f, 1f)]
    public float musicVolume = 1f;
    public AudioClip deathClip;
    [Range(0f, 1f)]
    public float deathVolume = 1f;
    private AudioSource sfxSource;
    private AudioSource restartSound;
    [Range(4f, 8f)]
    public float restartVolume = 6f;
    public AudioClip restartClip;

    public float minReverseTime = 6f;
    public float maxReverseTime = 18f;

    [Header("кручение")]
    private float currentSpin;
    private float reverseTimer;
    private float spinDir;
    private float currentSpinSpeed;
    private float currentSpeedMagnitude;
    public float minSpinSpeed = 35f;
    public float maxSpinSpeed = 170f;
    public float spinAccelSpeed = 12f;
    [Range(0f, 1f)]
    public float sectionLevel;

    [Header("наклон")]
    private float tilt_reverseTimer;
    public float minTilt = -45f;
    public float maxTilt = 0f;
    public float tiltVelocity = 15f;
    private float currentTilt;
    private float targetTilt;

    [Header("Поворот по Y")]
    public float maxYawAngle = 15f;
    public float yawSpeed = 3f;
    public bool scaleYawBySpinSpeed = true;
    private float currentYaw;

    [Header("Анимация после смерти")]
    public float outroSpinSpeed = 65f;
    public float outroTiltSpeed = 45f;

    [Header("Вспышка при смерти")]
    public float flashDuration = 0.22f;
    public float flashTimer = 0f;
    [Range(0f, 1f)]
    public float flashMaxAlpha = 0.95f;
    private float flashAlpha;
    public bool flash = false;

    [Header("Перелив цвета")]
    public bool enableForegroundShimmer = true;
    public bool syncBackgroundColors = true;
    public Color colorA = new Color32(255, 166, 69, 255);
    public Color colorB = new Color32(0, 216, 114, 255);
    public float colorTransitionSpeed = 1f;
    [Range(0f, 1f)]
    public float bgBrightness = 0.22f;
    [Range(0f, 1f)]
    public float bgAltBrightness = 0.09f;

    private float colorPhase;
    private Color initialForegroundColor;
    private Color initialBgColor;
    private Color initialBgAltColor;
    private bool hasSavedInitialColors;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Авто-пульс")]
    public float amplitude = 0.65f;
    public float maxSectionPulseBoost = 0.5f;
    [Range(1.05f, 1.6f)]
    public float beatSensitivity = 1.22f;
    public float pulseGrowth = 40f;
    public float pulseDecay = 6f;
    public float minBeatInterval = 0.2f;
    [HideInInspector] public float currentPulse;

    private readonly float[] spectrum = new float[1024];
    private float slowBass;
    private float prevKickEnergy;
    private float targetPulse;
    private float beatCooldown;
    private bool isInitialized;

    void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (intensityAnalyzer == null)
            intensityAnalyzer = GetComponent<IntensityAnalyzer>();

        if (intensityAnalyzer != null && intensityAnalyzer.source == null)
            intensityAnalyzer.source = audioSource;
    }

    void Start()
    {
        if (map != null)
        {
            if (mat_Foreground == null) mat_Foreground = map.mat_Foreground;
            if (mat_Background == null) mat_Background = map.mat_Background;
            if (mat_BackgroundAlt == null) mat_BackgroundAlt = map.mat_BackgroundAlt;
        }

        if (mat_Foreground != null) initialForegroundColor = GetMaterialColor(mat_Foreground);
        if (mat_Background != null) initialBgColor = GetMaterialColor(mat_Background);
        if (mat_BackgroundAlt != null) initialBgAltColor = GetMaterialColor(mat_BackgroundAlt);
        hasSavedInitialColors = true;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        restartSound = gameObject.AddComponent<AudioSource>();
        restartSound.playOnAwake = false;

        spinDir = 1f;
        currentSpeedMagnitude = minSpinSpeed;
        tilt_reverseTimer = 10f;
        currentTilt = -25f;
        targetTilt = -25f;

        PlayRandomMusic();
    }

    public void TriggerFlash()
    {
        flashAlpha = flashMaxAlpha;
    }

    public void RestartEffects()
    {
        flashAlpha = 0f;
        isInitialized = false;
        flash = false;
        flashTimer = 0f;
        targetPulse = 0f;
        beatCooldown = 0f;
        reverseTimer = 0f;
        tilt_reverseTimer = 2f;
        targetTilt = Random.Range(minTilt, maxTilt);

        PlayRandomMusic();
    }

    void PlayRandomMusic()
    {
        if (audioSource != null && audioSource.clip != null)
        {
            audioSource.time = Random.Range(0f, Mathf.Max(0f, audioSource.clip.length - audioSource.clip.length / 2));
            audioSource.volume = musicVolume;
            audioSource.Play();
        }
    }

    public void PlayDeathSound()
    {
        if (sfxSource != null && deathClip != null)
        {
            sfxSource.PlayOneShot(deathClip, deathVolume);
        }
    }

    public void PlayRestartSound()
    {
        if (restartSound != null && restartClip != null)
        {
            restartSound.PlayOneShot(restartClip, restartVolume);
        }
    }

    void Update()
    {
        if (flashAlpha > 0f)
        {
            flashTimer += Time.deltaTime;
            if (flashTimer >= flashDuration)
            {
                flashAlpha = 0f;
            }
            if (!flash)
            {
                flashAlpha = flashMaxAlpha;
                flash = true;
            }
        }

        if (spawner != null && spawner.IsGameOver)
        {
            if (audioSource != null && audioSource.isPlaying)
                audioSource.Stop();

            sectionLevel = 0f;

            if (spawner.atLevelMenu)
            {
                currentPulse = Mathf.Lerp(currentPulse, 0f, Time.deltaTime * pulseDecay);
                currentSpin = Mathf.Repeat(currentSpin + outroSpinSpeed * Time.deltaTime, 360f);
                currentTilt = Mathf.MoveTowards(currentTilt, 0f, outroTiltSpeed * Time.deltaTime);
                currentYaw = Mathf.MoveTowards(currentYaw, 0f, outroTiltSpeed * Time.deltaTime);

                transform.localRotation = Quaternion.Euler(0, 0, currentSpin);
                if (cameraPivot != null)
                    cameraPivot.transform.localRotation = Quaternion.Euler(currentTilt, currentYaw, 0f);
            }
            return;
        }

        UpdateArenaColors();
        UpdateSpin();
        UpdateTilt();
        UpdateYaw();
        UpdateAutoAudioPulse();

        transform.localRotation = Quaternion.Euler(0, 0, currentSpin);
        if (cameraPivot != null)
            cameraPivot.transform.localRotation = Quaternion.Euler(currentTilt, currentYaw, 0f);
    }

    void UpdateArenaColors()
    {
        if (!enableForegroundShimmer || mat_Foreground == null) return;

        colorPhase += Time.deltaTime * colorTransitionSpeed;
        float t = Mathf.PingPong(colorPhase, 1f);
        Color fgColor = Color.Lerp(colorA, colorB, t);
        SetMaterialColor(mat_Foreground, fgColor);

        if (syncBackgroundColors)
        {
            if (mat_Background != null)
            {
                Color bg1 = fgColor * bgBrightness;
                bg1.a = 1f;
                SetMaterialColor(mat_Background, bg1);
            }

            if (mat_BackgroundAlt != null)
            {
                Color bg2 = fgColor * bgAltBrightness;
                bg2.a = 1f;
                SetMaterialColor(mat_BackgroundAlt, bg2);
            }
        }
    }

    Color GetMaterialColor(Material mat)
    {
        if (mat.HasProperty(BaseColorId))
            return mat.GetColor(BaseColorId);
        return mat.color;
    }

    void SetMaterialColor(Material mat, Color color)
    {
        if (mat.HasProperty(BaseColorId))
            mat.SetColor(BaseColorId, color);
        mat.color = color;
    }

    void OnDestroy()
    {
        if (!hasSavedInitialColors) return;

        if (mat_Foreground != null) SetMaterialColor(mat_Foreground, initialForegroundColor);
        if (mat_Background != null) SetMaterialColor(mat_Background, initialBgColor);
        if (mat_BackgroundAlt != null) SetMaterialColor(mat_BackgroundAlt, initialBgAltColor);
    }

    void OnGUI()
    {
        if (flashAlpha <= 0f) return;

        Color prevColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, flashAlpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = prevColor;
    }

    void UpdateSpin()
    {
        reverseTimer -= Time.deltaTime;
        if (reverseTimer <= 0f)
        {
            spinDir = -spinDir;
            reverseTimer = Random.Range(minReverseTime, maxReverseTime);
        }

        sectionLevel = (intensityAnalyzer != null) ? intensityAnalyzer.SectionLevel : 0f;

        float targetMagnitude = Mathf.Lerp(minSpinSpeed, maxSpinSpeed, sectionLevel);
        currentSpeedMagnitude = Mathf.Lerp(currentSpeedMagnitude, targetMagnitude, Time.deltaTime * spinAccelSpeed);

        currentSpinSpeed = currentSpeedMagnitude * spinDir;
        currentSpin = Mathf.Repeat(currentSpin + currentSpinSpeed * Time.deltaTime, 360f);
    }

    void UpdateTilt()
    {
        tilt_reverseTimer -= Time.deltaTime;
        if (tilt_reverseTimer <= 0f)
        {
            tilt_reverseTimer = Random.Range(minReverseTime, maxReverseTime);
            targetTilt = Random.Range(minTilt, maxTilt);
        }
        currentTilt = Mathf.MoveTowards(currentTilt, targetTilt, tiltVelocity * Time.deltaTime);
    }

    void UpdateYaw()
    {
        float dirFactor = scaleYawBySpinSpeed
            ? (currentSpinSpeed / Mathf.Max(0.01f, maxSpinSpeed))
            : Mathf.Sign(currentSpinSpeed);

        float targetYaw = -dirFactor * maxYawAngle;
        currentYaw = Mathf.Lerp(currentYaw, targetYaw, Time.deltaTime * yawSpeed);
    }

    void UpdateAutoAudioPulse()
    {
        if (audioSource == null || !audioSource.isPlaying)
        {
            isInitialized = false;
            currentPulse = Mathf.Lerp(currentPulse, 0f, Time.deltaTime * pulseDecay);
            return;
        }

        beatCooldown -= Time.deltaTime;
        audioSource.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);

        float hzPerBin = (AudioSettings.outputSampleRate * 0.5f) / spectrum.Length;
        int startBin = Mathf.Clamp(Mathf.FloorToInt(45f / hzPerBin), 1, spectrum.Length - 1);
        int endBin = Mathf.Clamp(Mathf.CeilToInt(120f / hzPerBin), startBin, spectrum.Length - 1);

        float kickEnergy = 0f;
        for (int i = startBin; i <= endBin; i++)
        {
            kickEnergy += spectrum[i];
        }
        kickEnergy /= (endBin - startBin + 1);

        if (!isInitialized)
        {
            slowBass = kickEnergy;
            prevKickEnergy = kickEnergy;
            isInitialized = true;
            return;
        }

        slowBass = Mathf.Lerp(slowBass, kickEnergy, Time.deltaTime * 4f);

        bool isRising = kickEnergy > prevKickEnergy;
        bool isAboveFloor = kickEnergy > 0.0015f;
        float ratio = (slowBass > 0.0001f) ? (kickEnergy / slowBass) : 0f;

        if (beatCooldown <= 0f && isRising && isAboveFloor && ratio >= beatSensitivity)
        {
            float strength = Mathf.Clamp(ratio / (beatSensitivity * 1.35f), 0.75f, 1.0f);
            float sectionBoost = 1f + Mathf.InverseLerp(0.5f, 1f, sectionLevel) * maxSectionPulseBoost;
            targetPulse = amplitude * sectionBoost * strength;
            beatCooldown = minBeatInterval;
        }

        prevKickEnergy = kickEnergy;

        if (targetPulse > 0f)
        {
            currentPulse = Mathf.Lerp(currentPulse, targetPulse, Time.deltaTime * pulseGrowth);
            if (currentPulse >= targetPulse * 0.92f)
                targetPulse = 0f;
        }
        else
        {
            currentPulse = Mathf.Lerp(currentPulse, 0f, Time.deltaTime * pulseDecay);
        }
    }
}