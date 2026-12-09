using UnityEngine;

public class GameEffects_scratch : MonoBehaviour
{
    [Header("ссылки")]
    public Wall_spawner_scratch spawner;
    public Map map;
    public Transform cameraPivot;
    public AudioSource audioSource;

    public float minReverseTime = 6f;
    public float maxReverseTime = 18f;

    [Header("кручение")]
    private float currentSpin;
    private float reverseTimer;
    private float spinDir;
    private float currentSpinSpeed;
    public float maxSpinSpeed = 10f;
    public float minSpinSpeed = 2f;

    [Header("наклон")]
    private float tilt_reverseTimer;
    public float minTilt = -45f;
    public float maxTilt = 0f;
    public float tiltVelocity = 15f;
    private float currentTilt;
    private float targetTilt;

    [Header("Авто-пульс")]
    public float amplitude = 0.35f;          // Максимальный сдвиг стен на ударе
    [Range(1.05f, 1.6f)]
    public float beatSensitivity = 1.22f;    // Чувствительность (1.15 — ловит всё, 1.35 — только жирные бочки)
    public float pulseGrowth = 32f;          // Скорость рывка наружу
    public float pulseDecay = 12f;           // Скорость сдувания после удара
    public float minBeatInterval = 0.15f;    // Защита от двойного срабатывания на одном ударе (до ~400 BPM)
    [HideInInspector] public float currentPulse;

    private readonly float[] spectrum = new float[1024];
    private float slowBass;
    private float prevKickEnergy;
    private float targetPulse;
    private float beatCooldown;
    private bool isInitialized;

    void Start()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource != null && audioSource.clip != null)
        {
            audioSource.time = Random.Range(0f, Mathf.Max(0f, audioSource.clip.length - 0.1f));
            if (!audioSource.isPlaying)
                audioSource.Play();
        }

        spinDir = 1;
        tilt_reverseTimer = 10f;
        currentTilt = -25f;
        targetTilt = -25f;
    }

    void Update()
    {
        if (spawner != null && spawner.IsGameOver)
        {
            if (audioSource != null && audioSource.isPlaying)
                audioSource.Stop();

            currentPulse = Mathf.Lerp(currentPulse, 0f, Time.deltaTime * pulseDecay);
            return;
        }

        UpdateSpin();
        UpdateTilt();
        UpdateAutoAudioPulse();

        transform.localRotation = Quaternion.Euler(0, 0, currentSpin);
        cameraPivot.transform.localRotation = Quaternion.Euler(currentTilt, 0, 0);
    }

    void UpdateSpin()
    {
        reverseTimer -= Time.deltaTime;
        if (reverseTimer <= 0)
        {
            spinDir = -spinDir;
            currentSpinSpeed = Random.Range(minSpinSpeed, maxSpinSpeed) * spinDir;
            reverseTimer = Random.Range(minReverseTime, maxReverseTime);
        }
        currentSpin = Mathf.Repeat(currentSpin + currentSpinSpeed * Time.deltaTime, 360f);
    }

    void UpdateTilt()
    {
        tilt_reverseTimer -= Time.deltaTime;
        if (tilt_reverseTimer <= 0)
        {
            tilt_reverseTimer = Random.Range(minReverseTime, maxReverseTime);
            targetTilt = Random.Range(minTilt, maxTilt);
        }
        currentTilt = Mathf.MoveTowards(currentTilt, targetTilt, tiltVelocity * Time.deltaTime);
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

        // Берём диапазон 45–120 Гц: чистая бочка без вокала и без саб-гула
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

        // Автоматический уровень фона под текущий кусок песни
        slowBass = Mathf.Lerp(slowBass, kickEnergy, Time.deltaTime * 4f);

        // Ловим момент, когда энергия бочки резко пробивает текущий фон вверх
        bool isRising = kickEnergy > prevKickEnergy;
        bool isAboveFloor = kickEnergy > 0.0015f;
        float ratio = (slowBass > 0.0001f) ? (kickEnergy / slowBass) : 0f;

        if (beatCooldown <= 0f && isRising && isAboveFloor && ratio >= beatSensitivity)
        {
            // Защёлкиваем цель: обычные кики бьют на 75–90%, мощные дропы — на все 100%
            float strength = Mathf.Clamp(ratio / (beatSensitivity * 1.35f), 0.75f, 1.0f);
            targetPulse = amplitude * strength;
            beatCooldown = minBeatInterval;
        }

        prevKickEnergy = kickEnergy;

        // Огибающая с защёлкой: гарантированно долетает до пика, потом сдувается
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