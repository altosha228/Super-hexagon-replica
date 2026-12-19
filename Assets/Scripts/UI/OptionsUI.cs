using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class OptionsUI : MonoBehaviour
{
    [Header("Панель и кнопки")]
    public GameObject optionsPanel;
    public Button closeButton;

    [Header("Звуки меню")]
    public AudioClip backClip;

    [Header("Элементы настроек")]
    public Slider masterVolumeSlider;
    public TMP_Text masterVolumeValueText;
    public Toggle fullscreenToggle;
    public Toggle vsyncToggle;

    // Настройки открыты, только если панель реально включена в иерархии.
    // Отдельного флага больше нет, поэтому он не может "залипнуть".
    public bool IsOpen => optionsPanel != null && optionsPanel.activeInHierarchy;

    private const string PrefsVolume = "Opt_MasterVolume";
    private const string PrefsFullscreen = "Opt_Fullscreen";
    private const string PrefsVsync = "Opt_VSync";
    private const int FallbackTargetFps = 144;

    private bool _inited;
    private bool _openedByUser; // панель открыл пользователь (Start не должен её прятать)

    // Применяем сохранённые настройки при запуске игры, не дожидаясь открытия панели
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplySavedSettingsAtStartup()
    {
        if (PlayerPrefs.HasKey(PrefsVolume))
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsVolume, 1f));

        bool fullscreen = PlayerPrefs.HasKey(PrefsFullscreen)
            ? PlayerPrefs.GetInt(PrefsFullscreen, 1) == 1
            : Screen.fullScreen;
        ApplyFullscreenMode(fullscreen);

        // По умолчанию VSync выключен, чтобы в .exe не резало FPS вдвое
        bool vsyncOn = PlayerPrefs.GetInt(PrefsVsync, 0) == 1;
        QualitySettings.vSyncCount = vsyncOn ? 1 : 0;
        ApplyFrameRate(vsyncOn);
    }

    static void ApplyFullscreenMode(bool fullscreen)
    {
        Screen.fullScreenMode = fullscreen
            ? FullScreenMode.FullScreenWindow
            : FullScreenMode.Windowed;
    }

    static void ApplyFrameRate(bool vsyncOn)
    {
        if (vsyncOn)
        {
            Application.targetFrameRate = -1;
            return;
        }

        int refresh = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
        Application.targetFrameRate = refresh >= 60 && refresh <= 240 ? refresh : FallbackTargetFps;
    }

    void Awake()
    {
        EnsureInit();
    }

    // Один раз подписываем кнопки и слайдеры. Вызывается и из Awake, и перед первым открытием:
    // если скрипт висит на выключенной панели, Awake сработает только при её первом включении.
    void EnsureInit()
    {
        if (_inited) return;
        _inited = true;

        if (closeButton != null)
            closeButton.onClick.AddListener(CloseOptions);

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.minValue = 0f;
            masterVolumeSlider.maxValue = 1f;
            masterVolumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        }

        if (fullscreenToggle != null)
            fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);

        if (vsyncToggle != null)
            vsyncToggle.onValueChanged.AddListener(OnVsyncChanged);
    }

    void Start()
    {
        // Если панель оказалась включена при старте сцены (забыли выключить), прячем её.
        // Но если её уже открыл пользователь (Start выполнился после первого включения), не трогаем.
        if (!_openedByUser && optionsPanel != null && optionsPanel.activeSelf)
            optionsPanel.SetActive(false);

        #if UNITY_ANDROID && !UNITY_EDITOR
        if (fullscreenToggle != null)
            fullscreenToggle.transform.parent.gameObject.SetActive(false);

        if (vsyncToggle != null)
            vsyncToggle.transform.parent.gameObject.SetActive(false);
        #endif
    }

    void Update()
    {
        if (!IsOpen) return;

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            CloseOptions();
    }

    public void OpenOptions()
    {
        if (optionsPanel == null) return;
        if (IsOpen) return;

        _openedByUser = true;
        EnsureInit();
        optionsPanel.SetActive(true);
        SyncUI();
        ClearSelectedUI();
    }

    public void CloseOptions()
    {
        if (IsOpen && backClip != null)
            MenuAudio.Play(backClip);

        // гасим панель всегда, даже если она уже скрыта вместе с родителем (activeSelf может остаться true)
        if (optionsPanel != null && optionsPanel.activeSelf)
            optionsPanel.SetActive(false);

        PlayerPrefs.Save();
        ClearSelectedUI();
    }

    void SyncUI()
    {
        if (masterVolumeSlider != null)
            masterVolumeSlider.SetValueWithoutNotify(AudioListener.volume);

        UpdateVolumeLabel(AudioListener.volume);

        if (fullscreenToggle != null)
            fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreenMode != FullScreenMode.Windowed);

        if (vsyncToggle != null)
            vsyncToggle.SetIsOnWithoutNotify(QualitySettings.vSyncCount > 0);
    }

    void OnVolumeChanged(float value)
    {
        AudioListener.volume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(PrefsVolume, AudioListener.volume);
        UpdateVolumeLabel(AudioListener.volume);
    }

    void OnFullscreenChanged(bool isOn)
    {
        ApplyFullscreenMode(isOn);
        PlayerPrefs.SetInt(PrefsFullscreen, isOn ? 1 : 0);
    }

    void OnVsyncChanged(bool isOn)
    {
        QualitySettings.vSyncCount = isOn ? 1 : 0;
        ApplyFrameRate(isOn);
        PlayerPrefs.SetInt(PrefsVsync, isOn ? 1 : 0);
    }

    void UpdateVolumeLabel(float value)
    {
        if (masterVolumeValueText != null)
            masterVolumeValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }

    void ClearSelectedUI()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}