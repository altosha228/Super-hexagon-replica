using UnityEngine;

public enum ColorChangeMode
{
    SmoothShimmer, // плавное переливание
    IntervalSnap   // резкая смена через фиксированный интервал
}

public enum DropPulseColorStyle
{
    AccentColor,      // вспышка в отдельный акцентный цвет
    BrightnessBoost,  // вспышка яркости текущего цвета (к белому)
    NextPaletteColor  // подскок к следующему цвету из палитры
}

[CreateAssetMenu(fileName = "NewLevel", menuName = "SuperHexagon/Level Data")]
public class LevelData : ScriptableObject
{
    [Header("Инфо")]
    public string levelName;
    public string difficulty;
    public AudioClip music;

    [Header("Цвета")]
    public ColorChangeMode colorMode = ColorChangeMode.SmoothShimmer;
    public Color[] shimmerColors = new Color[]
    {
        new Color32(255, 166, 69, 255),
        new Color32(0, 216, 114, 255)
    };
    [Tooltip("true: 1->2->3->4->1 по кругу; false: 1->2->3->4->3->2->1 маятником")]
    public bool loopColors = true;
    [Tooltip("Скорость плавного переливания (для SmoothShimmer)")]
    public float colorTransitionSpeed = 1f;
    [Tooltip("Интервал между сменами цвета в секундах (для IntervalSnap)")]
    public float colorStepInterval = 2f;
    [Tooltip("Длительность резкого перехода в секундах (0 = мгновенно, 0.08 = быстрый щелчок)")]
    public float snapBlendDuration = 0.08f;

    [Header("Пульс цвета на дропе (опция)")]
    public bool pulseColorOnDrop = false;
    public DropPulseColorStyle dropPulseStyle = DropPulseColorStyle.BrightnessBoost;
    public Color pulseAccentColor = Color.white;
    [Range(0f, 1f), Tooltip("Минимальный sectionLevel трека, при котором включается цветовой пульс (0.6-0.75 = только припев/дроп)")]
    public float pulseSectionThreshold = 0.65f;
    [Range(0f, 1f), Tooltip("Максимальная сила окрашивания на пике бочки")]
    public float pulseColorStrength = 0.65f;

    [Header("Камера (наклон)")]
    public float minTilt = -45f;
    public float maxTilt = 0f;
    public float maxYawAngle = 15f;

    [Header("Сложность и вращение")]
    public float base_speed = 8f;
    public bool scaleWithSpeedSection = false;
    public float sectionSpeedMultiplier = 0.5f;
    public float playerMinSpeed = 435f;
    public float minSpinSpeed = 35f;
    public float maxSpinSpeed = 170f;

    [Header("Настройки анализа музыки")]
    public float sectionWindowSec = 4f;
    public float minSectionSec = 6f;
    public float boundaryThreshold = 0.10f;
    public float leadSec = 0.12f;
    public float releaseSec = 0.5f;
}