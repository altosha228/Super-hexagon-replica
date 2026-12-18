using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class MainMenuUI : MonoBehaviour
{
    [Header("Ссылки")]
    public LevelManager levelManager;
    public Wall_spawner spawner;
    public GameObject mainMenuPanel;
    public GameObject levelMenuPanel;
    public Button tapToStartButton;
    public Button optionsButton;
    public Button quitButton;
    public OptionsUI optionsUI;

    [Header("Звуки меню")]
    public AudioClip introClip;
    public AudioClip enterClip;
    public AudioClip switchClip;
    public AudioClip backClip;
    public bool playIntroOnStart = true;

    [Header("Вращающийся фон (6 секторов)")]
    public RectTransform bgSectorsRoot;
    [Tooltip("Скорость вращения фона (градусов в секунду, отрицательная = по часовой)")]
    public float bgRotateSpeed = -12f;

    [Header("Цвета секторов (как в оригинале)")]
    public StageSelectHexUI bgHex;
    public Color bgBaseColor = Color.white;
    [Range(0f, 1f)] public float darkSectorMult = 0.125f;   // ~#202020
    [Range(0f, 1f)] public float lightSectorMult = 0.165f;  // ~#2A2A2A

    [Header("Настройки")]
    public bool openOnStart = true;

    [Header("Диагностика")]
    [Tooltip("Писать в консоль, почему нажатие кнопки было проигнорировано и что происходит со звуком")]
    public bool debugLog = false;

    // состояние берём из реальной видимости панели, чтобы оно не могло разойтись с тем, что на экране
    public bool IsOpen => mainMenuPanel != null ? mainMenuPanel.activeInHierarchy : _openFlag;

    // Настройки открыты, только если флаг true И панель реально включена.
    bool OptionsOpen
    {
        get
        {
            if (optionsUI == null || !optionsUI.IsOpen) return false;
            if (!optionsUI.gameObject.activeInHierarchy)
            {
                Log("рассинхрон: optionsUI.IsOpen == true, но панель настроек выключена. Считаю, что настройки закрыты");
                return false;
            }
            return true;
        }
    }

    private bool _openFlag;
    private bool starting;   // идёт переход в выбор уровня
    private float bgAngle;

    void Awake()
    {
        if (tapToStartButton != null)
            tapToStartButton.onClick.AddListener(OnTapToStart);

        if (optionsButton != null)
            optionsButton.onClick.AddListener(OnOptionsClicked);

        if (quitButton != null)
            quitButton.onClick.AddListener(OnQuitClicked);
    }

    void OnDisable()
    {
        // если корутина перехода оборвалась из-за деактивации объекта, флаг не должен остаться включённым
        starting = false;
    }

    void Start()
    {
        if (bgHex != null)
        {
            bgHex.SetSectorMultipliers(darkSectorMult, lightSectorMult, darkSectorMult);
            bgHex.SetTargetColor(bgBaseColor, instant: true);
        }

        if (openOnStart)
        {
            OpenMainMenu();

            if (playIntroOnStart)
                PlayIntro();
        }
        else
        {
            CloseMainMenu();
        }
    }

    void Update()
    {
        if (!IsOpen) return;

        // Если выбор уровня уже открыт (например, по Escape из LevelManager), главное меню не должно висеть поверх
        if (levelManager != null && levelManager.IsStageSelectOpen)
        {
            Log("StageSelect уже открыт, скрываю главное меню");
            CloseMainMenu();
            return;
        }

        // Постоянное медленное вращение фоновых секторов
        if (bgSectorsRoot != null)
        {
            bgAngle = Mathf.Repeat(bgAngle + bgRotateSpeed * Time.unscaledDeltaTime, 360f);
            bgSectorsRoot.localRotation = Quaternion.Euler(0f, 0f, bgAngle);
        }

        if (starting) return;

        // Если открыты настройки, не перехватываем Space / Enter
        if (OptionsOpen)
            return;

        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
        {
            OnTapToStart();
        }
    }

    void PlayIntro()
    {
        if (introClip == null)
        {
            Debug.LogWarning("[MainMenuUI] introClip не назначен, вступительный звук не играет.");
            return;
        }

        if (AudioListener.volume < 0.01f)
            Debug.LogWarning("[MainMenuUI] AudioListener.volume почти 0 (возможно, в настройках сохранена нулевая громкость), звука не будет слышно.");

        MenuAudio.Play(introClip);

        if (debugLog)
        {
            bool hasListener = FindFirstObjectByType<AudioListener>() != null;
            Log($"вступление запущено: clip={introClip.name}, длина={introClip.length:F2} c, " +
                $"AudioListener.volume={AudioListener.volume:F2}, AudioListener в сцене: {hasListener}");
        }
    }

    public void OpenMainMenu()
    {
        _openFlag = true;
        starting = false;

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);

        if (levelMenuPanel != null)
            levelMenuPanel.SetActive(false);

        // сбрасываем настройки, даже если флаг "залип" (в том числе при выключенной панели)
        if (optionsUI != null && optionsUI.IsOpen)
            optionsUI.CloseOptions();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void CloseMainMenu()
    {
        _openFlag = false;

        if (optionsUI != null && optionsUI.IsOpen)
            optionsUI.CloseOptions();

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);
    }

    public void OnTapToStart()
    {
        if (!IsOpen) { Log("TAP TO START проигнорирован: главное меню не открыто"); return; }
        if (starting) { Log("TAP TO START проигнорирован: переход уже идёт"); return; }
        if (OptionsOpen) { Log("TAP TO START проигнорирован: открыты настройки"); return; }
        if (levelManager == null) { Log("TAP TO START проигнорирован: не назначен levelManager"); return; }

        if (enterClip != null)
            MenuAudio.Play(enterClip);
        else
            Log("enterClip не назначен");

        StartCoroutine(OpenStageSelectNextFrame());
    }

    // Открываем выбор уровня на СЛЕДУЮЩИЙ кадр: нажатие Space/Enter не должно дойти до LevelManager в этом же кадре
    // (иначе он тут же запустит игру через PlayCurrentStage).
    IEnumerator OpenStageSelectNextFrame()
    {
        starting = true;
        yield return null;

        if (levelManager != null)
        {
            levelManager.OpenStageSelect();

            if (levelManager.IsStageSelectOpen)
            {
                CloseMainMenu();
            }
            else
            {
                // выбор уровня не открылся: главное меню оставляем, чтобы пользователь не остался без экрана
                bool atMenu = spawner != null && spawner.atLevelMenu;
                Log($"OpenStageSelect не открылся (spawner.atLevelMenu = {atMenu}), главное меню оставлено");
            }
        }

        starting = false;
    }

    public void OnOptionsClicked()
    {
        if (!IsOpen) { Log("OPTIONS проигнорирован: главное меню не открыто"); return; }
        if (optionsUI == null) { Log("OPTIONS проигнорирован: не назначен optionsUI"); return; }

        if (switchClip != null)
            MenuAudio.Play(switchClip);
        else
            Log("switchClip не назначен");

        // если флаг залип (IsOpen == true при выключенной панели), сначала сбрасываем его
        if (optionsUI.IsOpen && !optionsUI.gameObject.activeInHierarchy)
        {
            Log("рассинхрон настроек: сбрасываю флаг через CloseOptions()");
            optionsUI.CloseOptions();
        }

        optionsUI.OpenOptions();
    }

    public void OnQuitClicked()
    {
        if (!IsOpen) { Log("QUIT проигнорирован: главное меню не открыто"); return; }
        if (OptionsOpen) { Log("QUIT проигнорирован: открыты настройки"); return; }

        if (backClip != null)
            MenuAudio.Play(backClip);

        Log("выход из игры");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Log(string msg)
    {
        if (debugLog) Debug.Log("[MainMenuUI] " + msg);
    }
}