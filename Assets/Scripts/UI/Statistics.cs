using UnityEngine;
using TMPro;

public class Statistics : MonoBehaviour
{
    [Header("Ссылки")]
    public Wall_spawner wallSpawner;
    public TextMeshProUGUI bestText;     // BestTimeScore (в RawImage)
    public TextMeshProUGUI timeText;     // TimeScore (в RawImage)
    public TextMeshProUGUI menuLastText; // LastTimeText (в LastBar)
    public TextMeshProUGUI menuBestText; // BestTimeText (в BestBar)

    [Header("Панели (показ меню / HUD)")]
    public GameObject levelMenuPanel;
    public GameObject gameplayHudPanel;  // RawImage с BEST / TIME

    private float lastTime = 0f;
    private string currentLastKey;

    private float currentTime = 0f;
    [SerializeField] private float bestTime = 0f;
    private bool wasGameOver = true;
    private string currentScoreKey;
    private bool hasUnsavedBest;

    private bool panelsInitialized;
    private bool lastShowMenu;

    public static string BestScoreKey(LevelData level) => $"BestScore_{level.name}";
    public static string LastScoreKey(LevelData level) => $"LastScore_{level.name}";

    public static float GetBestTime(LevelData level)
    {
        return level != null ? PlayerPrefs.GetFloat(BestScoreKey(level), 0f) : 0f;
    }

    void Start()
    {
        if (string.IsNullOrEmpty(currentScoreKey))
        {
            currentScoreKey = "BestScore_default";
            bestTime = PlayerPrefs.GetFloat(currentScoreKey, 0f);
            currentLastKey = "LastScore_default";
            lastTime = PlayerPrefs.GetFloat(currentLastKey, 0f);
            UpdateBestText();
            UpdateMenuTexts();
        }

        if (timeText != null)
            timeText.text = FormatTime(0f, smallCenti: true);

        if (wallSpawner != null)
        {
            wasGameOver = wallSpawner.IsGameOver;
            UpdatePanels(wallSpawner.atLevelMenu);
        }
    }

    void Update()
    {
        if (wallSpawner == null) return;

        UpdatePanels(wallSpawner.atLevelMenu);

        bool isGameOver = wallSpawner.IsGameOver;

        // 1. Игра только что началась / перезапустилась
        if (wasGameOver && !isGameOver)
        {
            currentTime = 0f;
            if (timeText != null)
                timeText.text = FormatTime(0f, smallCenti: true);
        }

        // 2. Идёт активная игра — считаем время и проверяем рекорд
        if (!isGameOver)
        {
            currentTime += Time.deltaTime;
            if (timeText != null)
                timeText.text = FormatTime(currentTime, smallCenti: true);

            if (currentTime > bestTime)
            {
                bestTime = currentTime;
                hasUnsavedBest = true;
                UpdateBestText();
            }
        }

        // 3. Игрок только что проиграл — сохраняем LAST и BEST
        if (!wasGameOver && isGameOver)
        {
            bool needSave = false;

            if (currentTime > 0f)
            {
                lastTime = currentTime;
                if (!string.IsNullOrEmpty(currentLastKey))
                {
                    PlayerPrefs.SetFloat(currentLastKey, lastTime);
                    needSave = true;
                }
            }

            if (hasUnsavedBest && !string.IsNullOrEmpty(currentScoreKey))
            {
                PlayerPrefs.SetFloat(currentScoreKey, bestTime);
                hasUnsavedBest = false;
                needSave = true;
            }

            if (needSave)
                PlayerPrefs.Save();

            UpdateMenuTexts();
        }

        wasGameOver = isGameOver;
    }

    void UpdatePanels(bool showMenu)
    {
        if (panelsInitialized && showMenu == lastShowMenu) return;

        panelsInitialized = true;
        lastShowMenu = showMenu;

        if (levelMenuPanel != null) levelMenuPanel.SetActive(showMenu);
        if (gameplayHudPanel != null) gameplayHudPanel.SetActive(!showMenu);
    }

    public void ApplyLevel(LevelData level)
    {
        if (level == null) return;

        if (hasUnsavedBest && !string.IsNullOrEmpty(currentScoreKey))
            SaveBestScore();

        currentScoreKey = BestScoreKey(level);
        bestTime = PlayerPrefs.GetFloat(currentScoreKey, 0f);
        currentLastKey = LastScoreKey(level);
        lastTime = PlayerPrefs.GetFloat(currentLastKey, 0f);
        hasUnsavedBest = false;
        currentTime = 0f;

        if (timeText != null)
            timeText.text = FormatTime(0f, smallCenti: true);

        UpdateBestText();
        UpdateMenuTexts();
    }

    void UpdateBestText()
    {
        if (bestText != null)
            bestText.text = "BEST<size=80%>:</size> " + FormatTime(bestTime, smallCenti: false);
    }

    void UpdateMenuTexts()
    {
        if (menuLastText != null)
            menuLastText.text = FormatTime(lastTime, smallCenti: true);
        if (menuBestText != null)
            menuBestText.text = FormatTime(bestTime, smallCenti: true);
    }

    void SaveBestScore()
    {
        if (string.IsNullOrEmpty(currentScoreKey)) return;

        PlayerPrefs.SetFloat(currentScoreKey, bestTime);
        PlayerPrefs.Save();
        hasUnsavedBest = false;
    }

    void OnDisable()
    {
        if (hasUnsavedBest)
            SaveBestScore();
    }

    string FormatTime(float time, bool smallCenti)
    {
        int totalCenti = Mathf.FloorToInt(Mathf.Max(0f, time) * 100f);
        int seconds = totalCenti / 100;
        int centi = totalCenti % 100;

        return smallCenti
            ? $"{seconds}<size=40%>:</size><size=60%>{centi:00}</size>"
            : $"{seconds}<size=70%>:</size>{centi:00}";
    }
}