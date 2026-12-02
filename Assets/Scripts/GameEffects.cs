using System;
using UnityEngine;

public class GameEffects : MonoBehaviour
{
    [Header("Ссылки")]
    public Transform cameraPivot;
    public Transform worldRoot; // Сюда перетащить GameManager
    public ArenaGenerator arena;
    public WallSpawner spawner;
    public AudioSource musicSource;
    public PlayerController player;

    [Header("Вращение арены")]
    public float rotationSpeed = 65f;
    public float minReverseInterval = 2.5f;
    public float maxReverseInterval = 5.0f;

    [Header("3D-наклон камеры")]
    public float baseTiltAngle = 22f;
    public float tiltAmplitude = 18f;
    public float minTiltSpeed = 12f;   // Минимальная скорость наклона (град/сек)
    public float maxTiltSpeed = 45f;   // Максимальная скорость наклона (град/сек)

    private float currentTiltX;
    private float targetTiltX;
    private float currentTiltSpeed;
    private float tiltChangeTimer;

    public static float CurrentPulseOffset { get; private set; }

    [Header("Пульсация под ритм")]
    public float fallbackBpm = 140f;
    public float pulseOffsetStrength = 0.25f; // Сдвиг наружу в юнитах (можно крутить смело)
    public float attackSpeed = 35f;
    public float releaseSpeed = 8f;

    void OnDisable()
    {
        CurrentPulseOffset = 0f;
    }

    private float currentBeat;
    private float lastPhase;

    private float currentZAngle;
    private int rotationDir = 1;
    private float reverseTimer;
    private float[] spectrum = new float[64];

    void Start()
    {
        ResetReverseTimer();
        currentTiltX = targetTiltX = baseTiltAngle;
        currentTiltSpeed = minTiltSpeed;
    }

    void Update()
    {
        // 1. Наклон камеры только назад по оси X (перспектива всегда смотрит вверх экрана)
        if (cameraPivot != null)
        {
            if (spawner != null && spawner.IsGameOver)
            {
                targetTiltX = baseTiltAngle;
                currentTiltSpeed = maxTiltSpeed;
            }
            else
            {
                tiltChangeTimer -= Time.deltaTime;
                if (tiltChangeTimer <= 0f)
                {
                    targetTiltX = baseTiltAngle - UnityEngine.Random.Range(0f, tiltAmplitude);
                    currentTiltSpeed = UnityEngine.Random.Range(minTiltSpeed, maxTiltSpeed);
                    tiltChangeTimer = UnityEngine.Random.Range(1.5f, 4.0f);
                }
            }

            currentTiltX = Mathf.MoveTowards(currentTiltX, targetTiltX, currentTiltSpeed * Time.deltaTime);
            cameraPivot.localRotation = Quaternion.Euler(currentTiltX, 0f, 0f);
        }

        // 2. Вращение самой арены вместе с игроком по оси Z
        if (worldRoot != null)
        {
            if (spawner != null && spawner.IsGameOver)
            {
                currentZAngle += rotationSpeed * 0.25f * rotationDir * Time.deltaTime;
            }
            else
            {
                reverseTimer -= Time.deltaTime;
                if (reverseTimer <= 0f)
                {
                    rotationDir *= -1;
                    ResetReverseTimer();
                }
                currentZAngle += rotationSpeed * rotationDir * Time.deltaTime;
            }

            worldRoot.localRotation = Quaternion.Euler(0f, 0f, currentZAngle);
        }


        // 3. Упругая пульсация: быстрая атака и плавный спад
        float targetBeat = (spawner != null && spawner.IsGameOver) ? 0f : GetBeatTarget();
        float speed = (targetBeat > currentBeat) ? attackSpeed : releaseSpeed;
        currentBeat = Mathf.MoveTowards(currentBeat, targetBeat, speed * Time.deltaTime);

        CurrentPulseOffset = currentBeat * pulseOffsetStrength;

        if (worldRoot != null)
        {
            worldRoot.localScale = Vector3.one;
        }

        if (arena != null && arena.centerOuterRadius > 0f)
        {
            float centerScale = (arena.centerOuterRadius + CurrentPulseOffset) / arena.centerOuterRadius;
            arena.SetCenterScale(centerScale);
        }
    }

    float GetBeatTarget()
    {
        if (musicSource != null && musicSource.isPlaying)
        {
            musicSource.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);
            float bass = (spectrum[0] + spectrum[1] + spectrum[2]) * 4f;
            return Mathf.Clamp01(bass);
        }

        float beatsPerSec = fallbackBpm / 60f;
        float phase = (Time.time * beatsPerSec) % 1f;

        // Первые 12% такта держим пик (чтобы атака успела дойти до 1.0), остальное время — возврат к 0
        return (phase < 0.12f) ? 1f : 0f;
    }

    void ResetReverseTimer()
    {
        reverseTimer = UnityEngine.Random.Range(minReverseInterval, maxReverseInterval);
    }
}