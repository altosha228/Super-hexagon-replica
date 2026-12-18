using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class CustomLevelSettingsUI : MonoBehaviour
{
    [Header("Ссылки")]
    public LevelData customLevel;
    public LevelManager levelManager;
    public GameObject settingsPanel;
    public Button closeButton;
    public Button resetButton;

    [Header("Звуки меню")]
    public AudioClip backClip;
    public AudioClip switchClip;

    [Header("Цвета")]
    public TMP_Dropdown colorModeDropdown;
    [Tooltip("HEX-цвета через запятую или пробел, например: #FFA645, #00D872")]
    public TMP_InputField shimmerColorsInput;
    public Slider colorStepIntervalSlider;
    public TMP_Text colorStepIntervalValue;
    public Slider colorTransitionSpeedSlider;
    public TMP_Text colorTransitionSpeedValue;
    public Slider bgBrightnessSlider;
    public TMP_Text bgBrightnessValue;
    public Slider bgAltBrightnessSlider;
    public TMP_Text bgAltBrightnessValue;

    [Header("Пульс на дропе")]
    public Toggle pulseColorOnDropToggle;
    public TMP_Dropdown dropPulseStyleDropdown;
    public Slider pulseSectionThresholdSlider;
    public TMP_Text pulseSectionThresholdValue;

    [Header("Камера")]
    public Slider minTiltSlider;
    public TMP_Text minTiltValue;
    public Slider maxTiltSlider;
    public TMP_Text maxTiltValue;
    public Slider maxYawSlider;
    public TMP_Text maxYawValue;

    [Header("Сложность и вращение")]
    public Slider baseSpeedSlider;
    public TMP_Text baseSpeedValue;
    public Slider gatesSpaceSlider;
    public TMP_Text gatesSpaceValue;
    public Slider patternSpaceMultSlider;
    public TMP_Text patternSpaceMultValue;
    public Toggle scaleWithSpeedSectionToggle;
    public Slider sectionSpeedMultiplierSlider;
    public TMP_Text sectionSpeedMultiplierValue;
    public Slider playerMinSpeedSlider;
    public TMP_Text playerMinSpeedValue;
    public Slider minSpinSpeedSlider;
    public TMP_Text minSpinSpeedValue;
    public Slider maxSpinSpeedSlider;
    public TMP_Text maxSpinSpeedValue;

    public bool IsOpen => settingsPanel != null && settingsPanel.activeInHierarchy;

    private const string PrefsKey = "CustomLevel_Settings_v1";

    [Serializable]
    private class CustomSettingsSave
    {
        public int colorMode;
        public string[] shimmerHex;
        public float colorStepInterval;
        public float colorTransitionSpeed;
        public float bgBrightness;
        public float bgAltBrightness;
        public bool pulseColorOnDrop;
        public int dropPulseStyle;
        public float pulseSectionThreshold;
        public float minTilt;
        public float maxTilt;
        public float maxYawAngle;
        public float base_speed;
        public float gatesSpace = 5f;
        public float patternSpaceMult = 1f;
        public bool scaleWithSpeedSection;
        public float sectionSpeedMultiplier;
        public float playerMinSpeed;
        public float minSpinSpeed;
        public float maxSpinSpeed;
    }

    private CustomSettingsSave defaults;
    private bool _inited;
    private bool _openedByUser;

    void Awake()
    {
        CacheDefaults();
        LoadSavedSettings();
        EnsureInit();
    }

    void Start()
    {
        if (!_openedByUser && settingsPanel != null && settingsPanel.activeSelf)
            settingsPanel.SetActive(false);
    }

    void Update()
    {
        if (!IsOpen) return;

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            CloseSettings();
    }

    void CacheDefaults()
    {
        if (customLevel == null || defaults != null) return;
        defaults = CaptureFromLevel(customLevel);
    }

    void EnsureInit()
    {
        if (_inited) return;
        _inited = true;

        if (closeButton != null)
            closeButton.onClick.AddListener(CloseSettings);
        if (resetButton != null)
            resetButton.onClick.AddListener(ResetToDefaults);

        SetupEnumDropdown(colorModeDropdown, typeof(ColorChangeMode));
        SetupEnumDropdown(dropPulseStyleDropdown, typeof(DropPulseColorStyle));

        if (colorModeDropdown != null)
            colorModeDropdown.onValueChanged.AddListener(v =>
            {
                if (customLevel == null) return;
                customLevel.colorMode = (ColorChangeMode)v;
                SaveAndRefresh();
            });

        if (shimmerColorsInput != null)
            shimmerColorsInput.onEndEdit.AddListener(OnShimmerColorsEdited);

        BindSlider(colorStepIntervalSlider, 0.1f, 10f, v => { customLevel.colorStepInterval = v; }, colorStepIntervalValue, "0.00 с");
        BindSlider(colorTransitionSpeedSlider, 0.05f, 5f, v => { customLevel.colorTransitionSpeed = v; }, colorTransitionSpeedValue, "0.00");
        BindSlider(bgBrightnessSlider, 0f, 1f, v => { customLevel.bgBrightness = v; }, bgBrightnessValue, "0.00");
        BindSlider(bgAltBrightnessSlider, 0f, 1f, v => { customLevel.bgAltBrightness = v; }, bgAltBrightnessValue, "0.00");

        if (pulseColorOnDropToggle != null)
            pulseColorOnDropToggle.onValueChanged.AddListener(v =>
            {
                if (customLevel == null) return;
                customLevel.pulseColorOnDrop = v;
                SaveAndRefresh();
            });

        if (dropPulseStyleDropdown != null)
            dropPulseStyleDropdown.onValueChanged.AddListener(v =>
            {
                if (customLevel == null) return;
                customLevel.dropPulseStyle = (DropPulseColorStyle)v;
                SaveAndRefresh();
            });

        BindSlider(pulseSectionThresholdSlider, 0f, 1f, v => { customLevel.pulseSectionThreshold = v; }, pulseSectionThresholdValue, "0.00");

        BindSlider(minTiltSlider, -80f, 0f, v => { customLevel.minTilt = v; }, minTiltValue, "0°");
        BindSlider(maxTiltSlider, -80f, 30f, v => { customLevel.maxTilt = v; }, maxTiltValue, "0°");
        BindSlider(maxYawSlider, 0f, 60f, v => { customLevel.maxYawAngle = v; }, maxYawValue, "0°");

        BindSlider(baseSpeedSlider, 1f, 25f, v => { customLevel.base_speed = v; }, baseSpeedValue, "0.0");
        BindSlider(gatesSpaceSlider, 1f, 15f, v => { customLevel.gatesSpace = v; }, gatesSpaceValue, "0.0");
        BindSlider(patternSpaceMultSlider, 0.3f, 3f, v => { customLevel.patternSpaceMult = v; }, patternSpaceMultValue, "0.00x");

        if (scaleWithSpeedSectionToggle != null)
            scaleWithSpeedSectionToggle.onValueChanged.AddListener(v =>
            {
                if (customLevel == null) return;
                customLevel.scaleWithSpeedSection = v;
                SaveAndRefresh();
            });

        BindSlider(sectionSpeedMultiplierSlider, 0f, 3f, v => { customLevel.sectionSpeedMultiplier = v; }, sectionSpeedMultiplierValue, "0.00");
        BindSlider(playerMinSpeedSlider, 100f, 1000f, v => { customLevel.playerMinSpeed = v; }, playerMinSpeedValue, "0");
        BindSlider(minSpinSpeedSlider, 0f, 300f, v => { customLevel.minSpinSpeed = v; }, minSpinSpeedValue, "0");
        BindSlider(maxSpinSpeedSlider, 0f, 400f, v => { customLevel.maxSpinSpeed = v; }, maxSpinSpeedValue, "0");
    }

    void SetupEnumDropdown(TMP_Dropdown dropdown, Type enumType)
    {
        if (dropdown == null) return;
        dropdown.ClearOptions();
        dropdown.AddOptions(new List<string>(Enum.GetNames(enumType)));
    }

    void BindSlider(Slider slider, float min, float max, Action<float> setter, TMP_Text label, string format)
    {
        if (slider == null) return;
        slider.minValue = min;
        slider.maxValue = max;
        slider.onValueChanged.AddListener(v =>
        {
            if (customLevel == null) return;
            setter(v);
            UpdateLabel(label, v, format);
            SaveAndRefresh();
        });
    }

    public void OpenSettings()
    {
        if (settingsPanel == null || customLevel == null) return;
        if (IsOpen) return;

        _openedByUser = true;
        CacheDefaults();
        EnsureInit();
        settingsPanel.SetActive(true);
        SyncUI();
        ClearSelectedUI();
    }

    public void CloseSettings()
    {
        if (IsOpen && backClip != null)
            MenuAudio.Play(backClip);

        if (settingsPanel != null && settingsPanel.activeSelf)
            settingsPanel.SetActive(false);

        PlayerPrefs.Save();
        ClearSelectedUI();
    }

    public void ResetToDefaults()
    {
        if (customLevel == null || defaults == null) return;

        if (switchClip != null)
            MenuAudio.Play(switchClip);

        ApplyToLevel(defaults, customLevel);
        PlayerPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.Save();
        SyncUI();

        if (levelManager != null)
            levelManager.RefreshCurrentStageVisuals();
    }

    void OnShimmerColorsEdited(string raw)
    {
        if (customLevel == null) return;

        Color[] parsed = ParseHexColors(raw);
        if (parsed.Length > 0)
        {
            customLevel.shimmerColors = parsed;
            SaveAndRefresh();
        }

        if (shimmerColorsInput != null)
            shimmerColorsInput.SetTextWithoutNotify(FormatHexColors(customLevel.shimmerColors));
    }

    void SaveAndRefresh()
    {
        if (customLevel == null) return;

        CustomSettingsSave data = CaptureFromLevel(customLevel);
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(data));

        if (levelManager != null)
            levelManager.RefreshCurrentStageVisuals();
    }

    void LoadSavedSettings()
    {
        if (customLevel == null) return;
        if (!PlayerPrefs.HasKey(PrefsKey)) return;

        string json = PlayerPrefs.GetString(PrefsKey, "");
        if (string.IsNullOrEmpty(json)) return;

        try
        {
            CustomSettingsSave data = JsonUtility.FromJson<CustomSettingsSave>(json);
            if (data != null)
                ApplyToLevel(data, customLevel);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[CustomLevelSettingsUI] Не удалось прочитать сохранённые настройки: {e.Message}");
        }
    }

    void SyncUI()
    {
        if (customLevel == null) return;

        if (colorModeDropdown != null)
            colorModeDropdown.SetValueWithoutNotify((int)customLevel.colorMode);
        if (shimmerColorsInput != null)
            shimmerColorsInput.SetTextWithoutNotify(FormatHexColors(customLevel.shimmerColors));

        SetSlider(colorStepIntervalSlider, customLevel.colorStepInterval, colorStepIntervalValue, "0.00 с");
        SetSlider(colorTransitionSpeedSlider, customLevel.colorTransitionSpeed, colorTransitionSpeedValue, "0.00");
        SetSlider(bgBrightnessSlider, customLevel.bgBrightness, bgBrightnessValue, "0.00");
        SetSlider(bgAltBrightnessSlider, customLevel.bgAltBrightness, bgAltBrightnessValue, "0.00");

        if (pulseColorOnDropToggle != null)
            pulseColorOnDropToggle.SetIsOnWithoutNotify(customLevel.pulseColorOnDrop);
        if (dropPulseStyleDropdown != null)
            dropPulseStyleDropdown.SetValueWithoutNotify((int)customLevel.dropPulseStyle);
        SetSlider(pulseSectionThresholdSlider, customLevel.pulseSectionThreshold, pulseSectionThresholdValue, "0.00");

        SetSlider(minTiltSlider, customLevel.minTilt, minTiltValue, "0°");
        SetSlider(maxTiltSlider, customLevel.maxTilt, maxTiltValue, "0°");
        SetSlider(maxYawSlider, customLevel.maxYawAngle, maxYawValue, "0°");

        SetSlider(baseSpeedSlider, customLevel.base_speed, baseSpeedValue, "0.0");
        SetSlider(gatesSpaceSlider, customLevel.gatesSpace, gatesSpaceValue, "0.0");
        SetSlider(patternSpaceMultSlider, customLevel.patternSpaceMult, patternSpaceMultValue, "0.00x");

        if (scaleWithSpeedSectionToggle != null)
            scaleWithSpeedSectionToggle.SetIsOnWithoutNotify(customLevel.scaleWithSpeedSection);

        SetSlider(sectionSpeedMultiplierSlider, customLevel.sectionSpeedMultiplier, sectionSpeedMultiplierValue, "0.00");
        SetSlider(playerMinSpeedSlider, customLevel.playerMinSpeed, playerMinSpeedValue, "0");
        SetSlider(minSpinSpeedSlider, customLevel.minSpinSpeed, minSpinSpeedValue, "0");
        SetSlider(maxSpinSpeedSlider, customLevel.maxSpinSpeed, maxSpinSpeedValue, "0");
    }

    void SetSlider(Slider slider, float value, TMP_Text label, string format)
    {
        if (slider != null)
            slider.SetValueWithoutNotify(value);
        UpdateLabel(label, value, format);
    }

    void UpdateLabel(TMP_Text label, float value, string format)
    {
        if (label != null)
            label.text = value.ToString(format);
    }

    CustomSettingsSave CaptureFromLevel(LevelData level)
    {
        string[] hex = null;
        if (level.shimmerColors != null && level.shimmerColors.Length > 0)
        {
            hex = new string[level.shimmerColors.Length];
            for (int i = 0; i < level.shimmerColors.Length; i++)
                hex[i] = "#" + ColorUtility.ToHtmlStringRGB(level.shimmerColors[i]);
        }

        return new CustomSettingsSave
        {
            colorMode = (int)level.colorMode,
            shimmerHex = hex,
            colorStepInterval = level.colorStepInterval,
            colorTransitionSpeed = level.colorTransitionSpeed,
            bgBrightness = level.bgBrightness,
            bgAltBrightness = level.bgAltBrightness,
            pulseColorOnDrop = level.pulseColorOnDrop,
            dropPulseStyle = (int)level.dropPulseStyle,
            pulseSectionThreshold = level.pulseSectionThreshold,
            minTilt = level.minTilt,
            maxTilt = level.maxTilt,
            maxYawAngle = level.maxYawAngle,
            base_speed = level.base_speed,
            gatesSpace = level.gatesSpace,
            patternSpaceMult = level.patternSpaceMult,
            scaleWithSpeedSection = level.scaleWithSpeedSection,
            sectionSpeedMultiplier = level.sectionSpeedMultiplier,
            playerMinSpeed = level.playerMinSpeed,
            minSpinSpeed = level.minSpinSpeed,
            maxSpinSpeed = level.maxSpinSpeed
        };
    }

    void ApplyToLevel(CustomSettingsSave data, LevelData level)
    {
        if (Enum.IsDefined(typeof(ColorChangeMode), data.colorMode))
            level.colorMode = (ColorChangeMode)data.colorMode;

        if (data.shimmerHex != null && data.shimmerHex.Length > 0)
        {
            var list = new List<Color>();
            for (int i = 0; i < data.shimmerHex.Length; i++)
            {
                if (ColorUtility.TryParseHtmlString(data.shimmerHex[i], out Color c))
                    list.Add(new Color(c.r, c.g, c.b, 1f));
            }
            if (list.Count > 0)
                level.shimmerColors = list.ToArray();
        }

        level.colorStepInterval = Mathf.Max(0.05f, data.colorStepInterval);
        level.colorTransitionSpeed = Mathf.Max(0.01f, data.colorTransitionSpeed);
        level.bgBrightness = Mathf.Clamp01(data.bgBrightness);
        level.bgAltBrightness = Mathf.Clamp01(data.bgAltBrightness);

        level.pulseColorOnDrop = data.pulseColorOnDrop;
        if (Enum.IsDefined(typeof(DropPulseColorStyle), data.dropPulseStyle))
            level.dropPulseStyle = (DropPulseColorStyle)data.dropPulseStyle;
        level.pulseSectionThreshold = Mathf.Clamp01(data.pulseSectionThreshold);

        level.minTilt = data.minTilt;
        level.maxTilt = data.maxTilt;
        level.maxYawAngle = Mathf.Max(0f, data.maxYawAngle);

        level.base_speed = Mathf.Max(0.1f, data.base_speed);
        level.gatesSpace = Mathf.Max(0.5f, data.gatesSpace);
        level.patternSpaceMult = Mathf.Max(0.1f, data.patternSpaceMult);
        level.scaleWithSpeedSection = data.scaleWithSpeedSection;
        level.sectionSpeedMultiplier = Mathf.Max(0f, data.sectionSpeedMultiplier);
        level.playerMinSpeed = Mathf.Max(1f, data.playerMinSpeed);
        level.minSpinSpeed = Mathf.Max(0f, data.minSpinSpeed);
        level.maxSpinSpeed = Mathf.Max(0f, data.maxSpinSpeed);
    }

    static string FormatHexColors(Color[] colors)
    {
        if (colors == null || colors.Length == 0) return "";
        string[] parts = new string[colors.Length];
        for (int i = 0; i < colors.Length; i++)
            parts[i] = "#" + ColorUtility.ToHtmlStringRGB(colors[i]);
        return string.Join(", ", parts);
    }

    static Color[] ParseHexColors(string raw)
    {
        var list = new List<Color>();
        if (string.IsNullOrWhiteSpace(raw)) return list.ToArray();

        string[] tokens = raw.Split(new[] { ',', ';', ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < tokens.Length; i++)
        {
            string t = tokens[i].Trim();
            if (!t.StartsWith("#")) t = "#" + t;
            if (ColorUtility.TryParseHtmlString(t, out Color c))
                list.Add(new Color(c.r, c.g, c.b, 1f));
        }
        return list.ToArray();
    }

    void ClearSelectedUI()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}