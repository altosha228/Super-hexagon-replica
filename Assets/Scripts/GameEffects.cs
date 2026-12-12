using UnityEngine;

public class GameEffects : MonoBehaviour
{
    [Header("ссылки")]
    public Wall_spawner spawner;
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
    public float maxSpinSpeed = 100f;
    public float minSpinSpeed = 35f;

    [Header("наклон")]
    private float tilt_reverseTimer;
    public float minTilt = -45f;
    public float maxTilt = 0f;
    public float tiltVelocity = 15f;
    private float currentTilt;
    private float targetTilt;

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

    [Header("Авто-пульс")]
    public float amplitude = 0.65f;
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

    void Start()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        spinDir = 1;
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
        flashTimer = 0;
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
            audioSource.time = Random.Range(0f, Mathf.Max(0f, audioSource.clip.length - 0.1f));
            if (!audioSource.isPlaying)
                audioSource.Play();
        }
    }

    void Update()
    {
        if (flashAlpha > 0f)
        {
            flashTimer += Time.deltaTime;
            if (flashTimer >= flashDuration)
            {
                flashAlpha = 0;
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

            if (spawner.atLevelMenu)
            {
                currentPulse = Mathf.Lerp(currentPulse, 0f, Time.deltaTime * pulseDecay);
                currentSpin = Mathf.Repeat(currentSpin + outroSpinSpeed * Time.deltaTime, 360f);
                currentTilt = Mathf.MoveTowards(currentTilt, 0f, outroTiltSpeed * Time.deltaTime);

                transform.localRotation = Quaternion.Euler(0, 0, currentSpin);
                if (cameraPivot != null)
                    cameraPivot.transform.localRotation = Quaternion.Euler(currentTilt, 0, 0);
            }
            return;
        }

        UpdateSpin();
        UpdateTilt();
        UpdateAutoAudioPulse();

        transform.localRotation = Quaternion.Euler(0, 0, currentSpin);
        if (cameraPivot != null)
            cameraPivot.transform.localRotation = Quaternion.Euler(currentTilt, 0, 0);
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
            targetPulse = amplitude * strength;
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