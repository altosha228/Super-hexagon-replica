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
    public ColorChangeMode colorMode = ColorChangeMode.SmoothShimmer;
    public Color[] shimmerColors = new Color[]
    {
        new Color32(255, 166, 69, 255),
        new Color32(0, 216, 114, 255)
    };
    public bool loopColors = true;
    public float colorTransitionSpeed = 1f;
    public float colorStepInterval = 2f;
    public float snapBlendDuration = 0.08f;
    [Range(0f, 1f)]
    public float bgBrightness = 0.22f;
    [Range(0f, 1f)]
    public float bgAltBrightness = 0.09f;

    private float colorPhase;
    private float snapTimer;
    private int currentColorIdx;
    private int snapDir = 1;
    private Color currentFgColor;
    private Color initialForegroundColor;
    private Color initialBgColor;
    private Color initialBgAltColor;
    private bool hasSavedInitialColors;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("Пульс на бочку")]
    public float amplitude = 0.65f;
    public float maxSectionPulseBoost = 0.5f;
    [Tooltip("Мягкость пульса: меньше = плавнее и ленивее, больше = резче")]
    public float pulseSmooth = 35f;
    public float pulseDecay = 6f; // как быстро гаснет пульс, когда музыка не играет
    [HideInInspector] public float currentPulse;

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

        if (mat_Foreground != null)
        {
            initialForegroundColor = GetMaterialColor(mat_Foreground);
            currentFgColor = initialForegroundColor;
        }
        if (mat_Background != null) initialBgColor = GetMaterialColor(mat_Background);
        if (mat_BackgroundAlt != null) initialBgAltColor = GetMaterialColor(mat_BackgroundAlt);
        hasSavedInitialColors = true;

        if (shimmerColors != null && shimmerColors.Length > 0)
        {
            currentFgColor = shimmerColors[0];
            ApplyPaletteImmediate();
        }

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        restartSound = gameObject.AddComponent<AudioSource>();
        restartSound.playOnAwake = false;

        spinDir = 1f;
        currentSpeedMagnitude = minSpinSpeed;
        tilt_reverseTimer = 10f;
        currentTilt = Mathf.Clamp(-25f, minTilt, maxTilt);
        targetTilt = currentTilt;

        PlayRandomMusic();
    }

    public void TriggerFlash()
    {
        flashAlpha = flashMaxAlpha;
    }

    public void RestartEffects()
    {
        flashAlpha = 0f;
        flash = false;
        flashTimer = 0f;
        currentPulse = 0f;
        reverseTimer = 0f;
        tilt_reverseTimer = 2f;
        targetTilt = Random.Range(minTilt, maxTilt);

        PlayRandomMusic();
    }

    void PlayRandomMusic()
    {
        if (audioSource != null && audioSource.clip != null)
        {
            audioSource.time = Random.Range(0f, audioSource.clip.length - audioSource.clip.length / 2);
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
        UpdateKickPulse();

        transform.localRotation = Quaternion.Euler(0, 0, currentSpin);
        if (cameraPivot != null)
            cameraPivot.transform.localRotation = Quaternion.Euler(currentTilt, currentYaw, 0f);
    }

    void UpdateArenaColors()
    {
        if (!enableForegroundShimmer || mat_Foreground == null) return;
        if (shimmerColors == null || shimmerColors.Length == 0) return;

        int count = shimmerColors.Length;

        if (count == 1)
        {
            currentFgColor = shimmerColors[0];
        }
        else if (colorMode == ColorChangeMode.SmoothShimmer)
        {
            colorPhase += Time.deltaTime * colorTransitionSpeed;

            if (loopColors)
            {
                float pos = Mathf.Repeat(colorPhase, count);
                int idxA = Mathf.FloorToInt(pos);
                int idxB = (idxA + 1) % count;
                currentFgColor = Color.Lerp(shimmerColors[idxA], shimmerColors[idxB], pos - idxA);
            }
            else
            {
                float pos = Mathf.PingPong(colorPhase, count - 1);
                int idxA = Mathf.Min(Mathf.FloorToInt(pos), count - 2);
                currentFgColor = Color.Lerp(shimmerColors[idxA], shimmerColors[idxA + 1], pos - idxA);
            }
        }
        else // ColorChangeMode.IntervalSnap
        {
            snapTimer += Time.deltaTime;
            float interval = Mathf.Max(0.05f, colorStepInterval);

            if (snapTimer >= interval)
            {
                snapTimer -= interval;
                AdvanceSnapColor(count);
            }

            currentColorIdx = Mathf.Clamp(currentColorIdx, 0, count - 1);
            Color targetColor = shimmerColors[currentColorIdx];

            if (snapBlendDuration <= 0.001f)
            {
                currentFgColor = targetColor;
            }
            else
            {
                float t = Mathf.Clamp01(Time.deltaTime / snapBlendDuration);
                currentFgColor = Color.Lerp(currentFgColor, targetColor, t);
            }
        }

        ApplyPaletteImmediate();
    }

    void ApplyPaletteImmediate()
    {
        if (mat_Foreground == null) return;

        SetMaterialColor(mat_Foreground, currentFgColor);

        if (syncBackgroundColors)
        {
            if (mat_Background != null)
            {
                Color bg1 = currentFgColor * bgBrightness;
                bg1.a = 1f;
                SetMaterialColor(mat_Background, bg1);
            }

            if (mat_BackgroundAlt != null)
            {
                Color bg2 = currentFgColor * bgAltBrightness;
                bg2.a = 1f;
                SetMaterialColor(mat_BackgroundAlt, bg2);
            }
        }
    }

    void AdvanceSnapColor(int count)
    {
        if (loopColors)
        {
            currentColorIdx = (currentColorIdx + 1) % count;
        }
        else
        {
            int next = currentColorIdx + snapDir;
            if (next >= count)
            {
                snapDir = -1;
                next = Mathf.Max(0, count - 2);
            }
            else if (next < 0)
            {
                snapDir = 1;
                next = Mathf.Min(count - 1, 1);
            }
            currentColorIdx = next;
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
        targetTilt = Mathf.Clamp(targetTilt, minTilt, maxTilt);
        currentTilt = Mathf.MoveTowards(currentTilt, targetTilt, tiltVelocity * Time.deltaTime);
    }

    void UpdateYaw()
    {
        if (Mathf.Approximately(maxYawAngle, 0f))
        {
            currentYaw = Mathf.Lerp(currentYaw, 0f, Time.deltaTime * yawSpeed);
            return;
        }

        float dirFactor = scaleYawBySpinSpeed
            ? (currentSpinSpeed / Mathf.Max(0.01f, maxSpinSpeed))
            : Mathf.Sign(currentSpinSpeed);

        float targetYaw = -dirFactor * maxYawAngle;
        currentYaw = Mathf.Lerp(currentYaw, targetYaw, Time.deltaTime * yawSpeed);
    }

    // Пульс = удары бочки, посчитанные заранее в IntensityAnalyzer.
    // Форма (атака, затухание, сдвиг по времени, слабые удары) настраивается в Settings анализатора.
    void UpdateKickPulse()
    {
        if (audioSource == null || !audioSource.isPlaying || intensityAnalyzer == null)
        {
            currentPulse = Mathf.Lerp(currentPulse, 0f, Time.deltaTime * pulseDecay);
            return;
        }

        float sectionBoost = 1f + Mathf.InverseLerp(0.5f, 1f, sectionLevel) * maxSectionPulseBoost;
        float target = amplitude * sectionBoost * intensityAnalyzer.KickPulse;

        float k = 1f - Mathf.Exp(-pulseSmooth * Time.deltaTime); // не зависит от FPS
        currentPulse = Mathf.Lerp(currentPulse, target, k);
    }

    public void ApplyLevel(LevelData level)
    {
        if (level == null) return;

        colorMode = level.colorMode;
        if (level.shimmerColors != null && level.shimmerColors.Length > 0)
            shimmerColors = level.shimmerColors;

        loopColors = level.loopColors;
        colorTransitionSpeed = level.colorTransitionSpeed;
        colorStepInterval = level.colorStepInterval;
        snapBlendDuration = level.snapBlendDuration;

        colorPhase = 0f;
        snapTimer = 0f;
        currentColorIdx = 0;
        snapDir = 1;
        if (shimmerColors != null && shimmerColors.Length > 0)
        {
            currentFgColor = shimmerColors[0];
            ApplyPaletteImmediate();
        }

        minTilt = level.minTilt;
        maxTilt = level.maxTilt;
        maxYawAngle = level.maxYawAngle;
        targetTilt = Random.Range(minTilt, maxTilt);

        minSpinSpeed = level.minSpinSpeed;
        maxSpinSpeed = level.maxSpinSpeed;

        if (intensityAnalyzer != null)
            intensityAnalyzer.SetLevel(level);

        if (audioSource != null && level.music != null && audioSource.clip != level.music)
        {
            audioSource.Stop();
            audioSource.clip = level.music;
        }
    }
}