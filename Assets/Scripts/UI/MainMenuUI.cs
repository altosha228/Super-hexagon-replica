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

    public bool IsOpen { get; private set; }
    private float bgAngle;

    void Awake()
    {
        if (tapToStartButton != null)
            tapToStartButton.onClick.AddListener(OnTapToStart);
    }

    void Start()
    {
        if (bgHex != null)
        {
            bgHex.SetSectorMultipliers(darkSectorMult, lightSectorMult, darkSectorMult);
            bgHex.SetTargetColor(bgBaseColor, instant: true);
        }

        if (openOnStart)
            OpenMainMenu();
        else
            CloseMainMenu();
    }

    void Update()
    {
        if (!IsOpen) return;

        // Постоянное медленное вращение фоновых секторов
        if (bgSectorsRoot != null)
        {
            bgAngle = Mathf.Repeat(bgAngle + bgRotateSpeed * Time.unscaledDeltaTime, 360f);
            bgSectorsRoot.localRotation = Quaternion.Euler(0f, 0f, bgAngle);
        }

        // Нажатие Space / Enter запускает переход в Stage Select
        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
        {
            OnTapToStart();
        }
    }

    public void OpenMainMenu()
    {
        IsOpen = true;

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);

        if (levelMenuPanel != null)
            levelMenuPanel.SetActive(false);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void CloseMainMenu()
    {
        IsOpen = false;

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);
    }

    public void OnTapToStart()
    {
        if (!IsOpen) return;

        CloseMainMenu();

        if (levelManager != null)
            levelManager.OpenStageSelect();
    }
}