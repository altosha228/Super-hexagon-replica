using UnityEngine;

public class GameEffects_scratch : MonoBehaviour
{
    [Header("ссылки")]
    public Wall_spawner_scratch spawner;
    public Map map;
    public Transform cameraPivot;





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




    [Header("Пульс")]
    public float pulseBPM = 140f;
    public float amplitude = 0.25f;
    public float pulseGrowth = 4f;
    public float pulseDecay = 14f;
    [HideInInspector] public float currentPulse;
    [HideInInspector] public float targetPulse;
    private float beatTimer;
    void Start()
    {
        spinDir = 1;
        tilt_reverseTimer = 10f;
        currentTilt = -25f;
        targetTilt = -25f;
    }

    // Update is called once per frame
    void Update()
    {
        if (spawner.IsGameOver) return;

        UpdateSpin();
        UpdateTilt();
        UpdatePulse();

        transform.localRotation = Quaternion.Euler(0, 0, currentSpin);
        cameraPivot.transform.localRotation = Quaternion.Euler(currentTilt, 0, 0);
        map.SetCoreScale(map.baseCoreScale + map.baseCoreScale * currentPulse);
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
    void UpdatePulse()
    {
        float beatInterval = 60f / Mathf.Max(1f, pulseBPM);
        beatTimer += Time.deltaTime;

        if (beatTimer >= beatInterval)
        {
            beatTimer -= beatInterval;
            targetPulse = amplitude; // Запускаем фазу роста
        }

        if (targetPulse > 0f)
        {
            // Быстро тянем вверх со скоростью pulseGrowth
            currentPulse = Mathf.Lerp(currentPulse, targetPulse, Time.deltaTime * pulseGrowth);

            // Когда достигли 95% от пика — переключаемся на спад
            if (currentPulse >= amplitude * 0.95f)
                targetPulse = 0f;
        }
        else
        {
            // Плавно возвращаем в 0 со скоростью pulseDecay
            currentPulse = Mathf.Lerp(currentPulse, 0f, Time.deltaTime * pulseDecay);
        }
    }
}
