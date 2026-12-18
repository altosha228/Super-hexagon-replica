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

    private bool _inited;
    private bool _openedByUser; // панель открыл пользователь (Start не должен её прятать)

    // Применяем сохранённые настройки при запуске игры, не дожидаясь открытия панели
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplySavedSettingsAtStartup()
    {
        if (PlayerPrefs.HasKey(PrefsVolume))
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsVolume, 1f));
        if (PlayerPrefs.HasKey(PrefsFullscreen))
            Screen.fullScreen = PlayerPrefs.GetInt(PrefsFullscreen, 1) == 1;
        if (PlayerPrefs.HasKey(PrefsVsync))
            QualitySettings.vSyncCount = PlayerPrefs.GetInt(PrefsVsync, 1) == 1 ? 1 : 0;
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
            fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);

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
        Screen.fullScreen = isOn;
        PlayerPrefs.SetInt(PrefsFullscreen, isOn ? 1 : 0);
    }

    void OnVsyncChanged(bool isOn)
    {
        QualitySettings.vSyncCount = isOn ? 1 : 0;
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