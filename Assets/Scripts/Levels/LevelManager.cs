using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class LevelManager : MonoBehaviour
{
    [Header("Уровни")]
    public LevelData[] levels;
    public int currentIndex = 0;

    [Header("Ссылки")]
    public Wall_spawner spawner;
    public GameEffects gameEffects;
    public Player player;
    public Statistics statistics;
    public SongPickerUI songPicker;
    public MainMenuUI mainMenu;
    public CustomLevelSettingsUI customSettingsUI;

    [Header("Звуки меню")]
    public AudioClip backClip;
    public AudioClip switchClip;

    [Header("Панели и кнопки")]
    public GameObject levelMenuPanel;
    public GameObject stageSelectPanel;
    public StageSelectHexUI stageSelectHex; // свой UI-шестиугольник в StageSelectPanel
    public PolygonGraphic blackBannerPolygon; // PolygonGraphic на BlackBanner
    public Button stageSelectButton;        // кнопка STAGE SELECT в LevelMenuPanel
    public Button prevStageButton;          // стрелка влево в StageSelectPanel
    public Button nextStageButton;          // стрелка вправо в StageSelectPanel
    public Button playStageButton;          // кнопка TAP TO START / PLAY в StageSelectPanel
    public Button backStageButton;          // кнопка BACK / MAIN MENU в StageSelectPanel
    public Button customSettingsButton;     // кнопка EDIT / SETTINGS (только для Custom)

    [Header("Тексты выбора уровня")]
    public TMP_Text levelNameText;
    public TMP_Text difficultyText;
    public TMP_Text stageBestText;

    [Header("Анимация текста (не используется при резком переключении)")]
    public RectTransform stageInfoRoot;
    public CanvasGroup stageInfoGroup;
    public float stageInfoSlideDistance = 45f;
    public float stageInfoAnimDuration = 0.16f;

    [Header("Цветовая тема UI при смене уровня")]
    [Tooltip("Плашки и кнопки, у которых красится основной цвет (color)")]
    public Graphic[] themeAccentGraphics;
    [Tooltip("Плашки PolygonGraphic, у которых красится обводка (outlineColor)")]
    public PolygonGraphic[] themeOutlinePolygons;
    [Tooltip("Значение по умолчанию (для уровней берётся из LevelData)")]
    [Range(0f, 1.5f)]
    public float themeFillBrightness = 0.45f;
    [Tooltip("Значение по умолчанию (для уровней берётся из LevelData)")]
    [Range(0f, 1.5f)]
    public float themeOutlineBrightness = 1f;
    [Tooltip("Скорость плавного перетекания при СМЕНЕ уровня (сейчас переключение мгновенное)")]
    public float themeColorLerpSpeed = 6f;
    [Tooltip("Скорость переливания палитры shimmerColors (отрезков палитры в секунду)")]
    public float shimmerCycleSpeed = 0.35f;
    [Tooltip("Включено: переливание туда-обратно плавным \"дыханием\" (без рывка с последнего цвета на первый)")]
    public bool shimmerPingPong = true;
    [Tooltip("Убирает ступеньки 8-битного цвета при медленном переливании (шум в полступеньки)")]
    public bool themeDither = true;

    [Header("Диагностика")]
    [Tooltip("Писать в консоль кадры, которые заметно длиннее обычного")]
    public bool debugFrameSpikes = false;

    public bool IsStageSelectOpen { get; private set; }
    public bool BlockMenuStart =>
        IsStageSelectOpen ||
        Time.frameCount == lastClosedFrame ||
        startBlockTimer > 0f ||
        (songPicker != null && songPicker.BlockMenuStart) ||
        (mainMenu != null && mainMenu.IsOpen) ||
        (customSettingsUI != null && customSettingsUI.IsOpen);

    private int lastClosedFrame = -1;
    private float startBlockTimer;
    private Vector2 stageInfoBasePos;
    private Coroutine stageInfoAnim;

    private Color currentThemeColor = Color.white;
    private Color lastAppliedThemeColor = new Color(-1f, -1f, -1f, -1f);
    private Color[] activeShimmerColors;
    private float shimmerPhase;
    private bool themeColorInitialized;
    private bool activeThemeUsePalette = true;
    private Color activeThemeSolidColor = Color.white;

    private float activeFillBrightness = 0.45f;
    private float activeOutlineBrightness = 1f;
    private float transitionFromFill = 0.45f;
    private float transitionFromOutline = 1f;

    private Color transitionFrom = Color.white;
    private float transitionBlend;

    private float titleSwitchTimer;
    private int titleSwitchIndex;

    private float avgDt = 0.016f;
    private int pendingLevelIndex = -1;

    private readonly Dictionary<PolygonGraphic, float> baseOutlineThickness = new Dictionary<PolygonGraphic, float>();
    private PolygonGraphic prevPoly;
    private PolygonGraphic nextPoly;
    private PolygonGraphic playPoly;
    private PolygonGraphic backPoly;
    private LevelData currentLevelData;

    void Awake()
    {
        if (stageInfoRoot != null)
            stageInfoBasePos = stageInfoRoot.anchoredPosition;

        activeFillBrightness = themeFillBrightness;
        activeOutlineBrightness = themeOutlineBrightness;

        prevPoly = CachePolygon(prevStageButton);
        nextPoly = CachePolygon(nextStageButton);
        playPoly = CachePolygon(playStageButton);
        backPoly = CachePolygon(backStageButton);
        CachePolygon(blackBannerPolygon);

        if (stageSelectButton != null)
            stageSelectButton.onClick.AddListener(OpenStageSelectFromLevelMenu);
        if (prevStageButton != null)
            prevStageButton.onClick.AddListener(PrevLevel);
        if (nextStageButton != null)
            nextStageButton.onClick.AddListener(NextLevel);
        if (playStageButton != null)
            playStageButton.onClick.AddListener(PlayCurrentStage);
        if (backStageButton != null)
            backStageButton.onClick.AddListener(BackToLevelMenu);
        if (customSettingsButton != null)
            customSettingsButton.onClick.AddListener(OpenCustomSettings);

        if (stageSelectPanel != null)
            stageSelectPanel.SetActive(false);
    }

    PolygonGraphic CachePolygon(Button btn)
    {
        if (btn == null) return null;
        return CachePolygon(btn.GetComponent<PolygonGraphic>());
    }

    PolygonGraphic CachePolygon(PolygonGraphic poly)
    {
        if (poly != null && !baseOutlineThickness.ContainsKey(poly))
            baseOutlineThickness[poly] = poly.outlineThickness;
        return poly;
    }

    void Start()
    {
        if (levels != null && levels.Length > 0)
            SelectLevel(currentIndex, smoothVisuals: false);
    }

    void Update()
    {
        if (debugFrameSpikes)
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > avgDt * 2.2f && Time.frameCount > 10)
                Debug.Log($"[LevelManager] долгий кадр #{Time.frameCount}: {dt * 1000f:F1} мс (обычно ~{avgDt * 1000f:F1} мс)");
            avgDt = Mathf.Lerp(avgDt, Mathf.Min(dt, avgDt * 1.5f), 0.05f);
        }

        if (startBlockTimer > 0f)
            startBlockTimer -= Time.deltaTime;

        UpdateThemeColors();
        UpdateTitleSwitch();

        if (spawner == null) return;

        if (IsStageSelectOpen && !spawner.atLevelMenu)
        {
            CloseStageSelect(returnToLevelMenu: false);
            return;
        }

        if (!spawner.atLevelMenu) return;

        // Пока открыто главное меню, выбор песни или настройки Custom — не перехватываем клавиши
        if ((mainMenu != null && mainMenu.IsOpen) ||
            (songPicker != null && songPicker.IsOpen) ||
            (customSettingsUI != null && customSettingsUI.IsOpen))
            return;

        var kb = Keyboard.current;
        if (kb == null) return;

        if (!IsStageSelectOpen)
        {
            if (kb.escapeKey.wasPressedThisFrame)
                OpenStageSelectFromLevelMenu();
            return;
        }

        if (kb.escapeKey.wasPressedThisFrame)
        {
            BackToLevelMenu();
        }
        else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
        {
            PrevLevel();
        }
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
        {
            NextLevel();
        }
        else if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            PlayCurrentStage();
        }
    }

    public void OpenCustomSettings()
    {
        if (!IsStageSelectOpen || customSettingsUI == null) return;
        if (!IsCurrentLevelCustom()) return;

        if (switchClip != null)
            MenuAudio.Play(switchClip);

        customSettingsUI.OpenSettings();
    }

    public void RefreshCurrentStageVisuals()
    {
        if (currentLevelData == null) return;

        if (gameEffects != null) gameEffects.ApplyLevel(currentLevelData);
        if (spawner != null) spawner.ApplyLevel(currentLevelData);
        if (player != null) player.ApplyLevel(currentLevelData);

        RefreshStageUI(currentLevelData, smoothTheme: false);
    }

    bool IsCurrentLevelCustom()
    {
        if (currentLevelData == null) return false;
        if (customSettingsUI != null && customSettingsUI.customLevel != null)
            return currentLevelData == customSettingsUI.customLevel;

        string n = string.IsNullOrEmpty(currentLevelData.levelName) ? currentLevelData.name : currentLevelData.levelName;
        return string.Equals(n, "CUSTOM", System.StringComparison.OrdinalIgnoreCase);
    }

    public void OpenStageSelectFromLevelMenu()
    {
        if (IsStageSelectOpen || spawner == null || !spawner.atLevelMenu) return;
        if (songPicker != null && songPicker.IsOpen) return;

        if (backClip != null)
            MenuAudio.Play(backClip);

        OpenStageSelect();
    }

    public void OpenStageSelect()
    {
        if (IsStageSelectOpen || spawner == null || !spawner.atLevelMenu) return;
        if (songPicker != null && songPicker.IsOpen) return;

        if (stageSelectPanel == null)
        {
            Debug.LogWarning("LevelManager: не назначено поле Stage Select Panel.");
            return;
        }

        IsStageSelectOpen = true;
        if (levelMenuPanel != null) levelMenuPanel.SetActive(false);
        stageSelectPanel.SetActive(true);

        RefreshStageUI(level: null, smoothTheme: false);
        ResetStageInfoTransform();
        ClearSelectedUI();
    }

    public void BackToLevelMenu()
    {
        if (!IsStageSelectOpen) return;

        if (backClip != null)
            MenuAudio.Play(backClip);

        if (mainMenu != null)
        {
            CloseStageSelect(returnToLevelMenu: false);
            mainMenu.OpenMainMenu();
        }
        else
        {
            CloseStageSelect(returnToLevelMenu: true);
        }
    }

    public void PlayCurrentStage()
    {
        if (!IsStageSelectOpen) return;

        if (pendingLevelIndex >= 0)
        {
            int idx = pendingLevelIndex;
            pendingLevelIndex = -1;
            SelectLevel(idx, smoothVisuals: false);
        }

        CloseStageSelect(returnToLevelMenu: false);

        if (spawner != null)
            spawner.RestartGame();
    }

    void CloseStageSelect(bool returnToLevelMenu)
    {
        IsStageSelectOpen = false;
        lastClosedFrame = Time.frameCount;
        startBlockTimer = 0.15f;
        pendingLevelIndex = -1;

        if (customSettingsUI != null && customSettingsUI.IsOpen)
            customSettingsUI.CloseSettings();

        if (stageInfoAnim != null)
        {
            StopCoroutine(stageInfoAnim);
            stageInfoAnim = null;
        }
        ResetStageInfoTransform();

        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (returnToLevelMenu && levelMenuPanel != null) levelMenuPanel.SetActive(true);

        ClearSelectedUI();
    }

    public void NextLevel() => StepLevel(1);
    public void PrevLevel() => StepLevel(-1);

    void StepLevel(int direction)
    {
        if (levels == null || levels.Length <= 1 || direction == 0) return;

        // Игнорируем инпут, пока текущее переключение уровня не завершится
        if (pendingLevelIndex >= 0) return;

        int step = direction > 0 ? 1 : -1;
        int nextIndex = ((currentIndex + step) % levels.Length + levels.Length) % levels.Length;
        pendingLevelIndex = nextIndex;

        ClearSelectedUI();

        if (stageSelectHex != null)
        {
            stageSelectHex.StepRotate(step, () =>
            {
                if (pendingLevelIndex != nextIndex) return;
                pendingLevelIndex = -1;

                if (switchClip != null)
                    MenuAudio.Play(switchClip);

                SelectLevel(nextIndex, smoothVisuals: false);
                ResetStageInfoTransform();
            });
        }
        else
        {
            pendingLevelIndex = -1;

            if (switchClip != null)
                MenuAudio.Play(switchClip);

            SelectLevel(nextIndex, smoothVisuals: false);
            ResetStageInfoTransform();
        }
    }

    public void SelectLevel(int index)
    {
        SelectLevel(index, smoothVisuals: false);
    }

    public void SelectLevel(int index, bool smoothVisuals)
    {
        if (levels == null || levels.Length == 0) return;

        currentIndex = Mathf.Clamp(index, 0, levels.Length - 1);
        LevelData level = levels[currentIndex];
        if (level == null) return;

        if (statistics != null) statistics.ApplyLevel(level);
        if (gameEffects != null) gameEffects.ApplyLevel(level);
        if (songPicker != null) songPicker.ApplySavedSongForLevel(level);
        if (spawner != null) spawner.ApplyLevel(level);
        if (player != null) player.ApplyLevel(level);

        RefreshStageUI(level, smoothTheme: smoothVisuals);
    }

    void RefreshStageUI(LevelData level = null, bool smoothTheme = false)
    {
        if (level == null && levels != null && levels.Length > 0)
            level = levels[Mathf.Clamp(currentIndex, 0, levels.Length - 1)];
        if (level == null) return;

        currentLevelData = level;

        if (customSettingsButton != null)
            customSettingsButton.gameObject.SetActive(IsCurrentLevelCustom());

        if (levelNameText != null)
            levelNameText.text = string.IsNullOrEmpty(level.levelName) ? level.name.ToUpperInvariant() : level.levelName;

        if (difficultyText != null)
        {
            string diff = string.IsNullOrWhiteSpace(level.difficulty) ? "" : level.difficulty.Trim();
            if (diff.StartsWith("DIFFICULTY:", System.StringComparison.OrdinalIgnoreCase) ||
                diff.StartsWith("DIFFICULTY :", System.StringComparison.OrdinalIgnoreCase))
            {
                difficultyText.text = diff;
            }
            else
            {
                difficultyText.text = $"DIFFICULTY: {diff}";
            }
        }

        if (stageBestText != null)
        {
            float best = Statistics.GetBestTime(level);
            int totalCenti = Mathf.FloorToInt(Mathf.Max(0f, best) * 100f);
            stageBestText.text = $"BEST TIME: {totalCenti / 100}<size=70%>:</size>{totalCenti % 100:00}";
        }

        if (stageSelectHex != null)
            stageSelectHex.SetSectorMultipliers(level.bgAltBrightness, level.bgBrightness, level.innerFillMult);

        ApplyOutlineToggle(prevPoly, level.showPrevNextOutline);
        ApplyOutlineToggle(nextPoly, level.showPrevNextOutline);
        ApplyOutlineToggle(playPoly, level.showPlayOutline);
        ApplyOutlineToggle(backPoly, level.showBackOutline);
        ApplyOutlineToggle(blackBannerPolygon, level.showBlackBannerOutline);

        titleSwitchTimer = 0f;
        titleSwitchIndex = 0;

        if (levelNameText != null)
        {
            if (level.titleColorMode == LevelData.TitleColorMode.Solid)
            {
                levelNameText.color = new Color(level.titleSolidColor.r, level.titleSolidColor.g, level.titleSolidColor.b, levelNameText.color.a);
            }
            else if (level.titleColorMode == LevelData.TitleColorMode.SwitchPalette && level.shimmerColors != null && level.shimmerColors.Length > 0)
            {
                Color c = level.shimmerColors[0];
                levelNameText.color = new Color(c.r, c.g, c.b, levelNameText.color.a);
            }
        }

        SetThemeTarget(level, instant: !smoothTheme);
    }

    void ApplyOutlineToggle(PolygonGraphic poly, bool show)
    {
        if (poly == null) return;
        float target = show && baseOutlineThickness.TryGetValue(poly, out float baseVal) ? baseVal : 0f;
        if (!Mathf.Approximately(poly.outlineThickness, target))
        {
            poly.outlineThickness = target;
            poly.SetVerticesDirty();
        }
    }

    void UpdateTitleSwitch()
    {
        if (!IsStageSelectOpen || levelNameText == null || currentLevelData == null) return;
        if (currentLevelData.titleColorMode != LevelData.TitleColorMode.SwitchPalette) return;

        Color[] cols = currentLevelData.shimmerColors;
        if (cols == null || cols.Length <= 1) return;

        titleSwitchTimer += Time.deltaTime * Mathf.Max(0.01f, currentLevelData.titleSwitchSpeed);
        if (titleSwitchTimer >= 1f)
        {
            titleSwitchTimer -= Mathf.Floor(titleSwitchTimer);
            titleSwitchIndex = (titleSwitchIndex + 1) % cols.Length;
            Color c = cols[titleSwitchIndex];
            levelNameText.color = new Color(c.r, c.g, c.b, levelNameText.color.a);
        }
    }

    Color PaletteColor(int i)
    {
        int n = activeShimmerColors.Length;
        if (shimmerPingPong)
            return activeShimmerColors[Mathf.Clamp(i, 0, n - 1)];
        return activeShimmerColors[((i % n) + n) % n];
    }

    static Color CatmullRom(Color a, Color b, Color c, Color d, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        Vector4 A = a, B = b, C = c, D = d;
        Vector4 r = 0.5f * ((2f * B)
                          + (-A + C) * t
                          + (2f * A - 5f * B + 4f * C - D) * t2
                          + (-A + 3f * B - 3f * C + D) * t3);
        return new Color(Mathf.Clamp01(r.x), Mathf.Clamp01(r.y), Mathf.Clamp01(r.z), 1f);
    }

    Color SamplePalette(float phase)
    {
        if (!activeThemeUsePalette)
            return activeThemeSolidColor;

        int n = activeShimmerColors != null ? activeShimmerColors.Length : 0;
        if (n == 0) return currentThemeColor;
        if (n == 1) return activeShimmerColors[0];

        float t;
        if (shimmerPingPong)
        {
            float period = 2f * (n - 1);
            float s = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * Mathf.Repeat(phase, period) / period);
            t = s * (n - 1);
        }
        else
        {
            t = Mathf.Repeat(phase, n);
        }

        int i1 = Mathf.FloorToInt(t);
        float f = t - i1;
        if (shimmerPingPong && i1 >= n - 1) { i1 = n - 2; f = 1f; }

        return CatmullRom(PaletteColor(i1 - 1), PaletteColor(i1), PaletteColor(i1 + 1), PaletteColor(i1 + 2), f);
    }

    void SetThemeTarget(LevelData level, bool instant)
    {
        activeThemeUsePalette = level.themeUsePalette;
        activeThemeSolidColor = new Color(level.themeSolidColor.r, level.themeSolidColor.g, level.themeSolidColor.b, 1f);
        activeShimmerColors = level.shimmerColors;
        shimmerPhase = 0f;

        if (activeThemeUsePalette && (activeShimmerColors == null || activeShimmerColors.Length == 0))
            return;

        Color start = SamplePalette(shimmerPhase);
        start.a = 1f;

        if (!themeColorInitialized || instant)
        {
            currentThemeColor = start;
            activeFillBrightness = level.themeFillBrightness;
            activeOutlineBrightness = level.themeOutlineBrightness;
            transitionBlend = 0f;
            themeColorInitialized = true;
            ApplyThemeColorsImmediate(currentThemeColor, force: true);
        }
        else
        {
            transitionFrom = currentThemeColor;
            transitionFromFill = activeFillBrightness;
            transitionFromOutline = activeOutlineBrightness;
            transitionBlend = 1f;
        }
    }

    bool ThemeAnimating =>
        transitionBlend > 0f ||
        (IsStageSelectOpen && activeThemeUsePalette && activeShimmerColors != null && activeShimmerColors.Length > 1);

    void UpdateThemeColors()
    {
        if (!themeColorInitialized)
            return;

        if (activeThemeUsePalette && (activeShimmerColors == null || activeShimmerColors.Length == 0))
            return;

        if (IsStageSelectOpen && activeThemeUsePalette && activeShimmerColors.Length > 1)
            shimmerPhase += Time.deltaTime * shimmerCycleSpeed;

        Color target = SamplePalette(shimmerPhase);
        target.a = 1f;

        float targetFill = currentLevelData != null ? currentLevelData.themeFillBrightness : themeFillBrightness;
        float targetOutline = currentLevelData != null ? currentLevelData.themeOutlineBrightness : themeOutlineBrightness;

        if (transitionBlend > 0f)
        {
            float dur = 2.5f / Mathf.Max(0.1f, themeColorLerpSpeed);
            transitionBlend = Mathf.MoveTowards(transitionBlend, 0f, Time.deltaTime / dur);
            float e = transitionBlend * transitionBlend * (3f - 2f * transitionBlend);
            currentThemeColor = Color.Lerp(target, transitionFrom, e);
            activeFillBrightness = Mathf.Lerp(targetFill, transitionFromFill, e);
            activeOutlineBrightness = Mathf.Lerp(targetOutline, transitionFromOutline, e);
        }
        else
        {
            currentThemeColor = target;
            activeFillBrightness = targetFill;
            activeOutlineBrightness = targetOutline;
        }
        currentThemeColor.a = 1f;

        ApplyThemeColorsImmediate(currentThemeColor, force: false);
    }

    Color Dither(Color c)
    {
        if (!themeDither) return c;
        const float lsb = 1f / 255f;
        c.r += (Random.value - 0.5f) * lsb;
        c.g += (Random.value - 0.5f) * lsb;
        c.b += (Random.value - 0.5f) * lsb;
        return c;
    }

    void ApplyThemeColorsImmediate(Color accent, bool force)
    {
        if (!force && !ThemeAnimating &&
            ((Vector4)(accent - lastAppliedThemeColor)).sqrMagnitude <= 0.00000001f)
            return;

        lastAppliedThemeColor = accent;
        bool dither = themeDither && !force;

        if (themeAccentGraphics != null)
        {
            Color fill = new Color(
                Mathf.Clamp01(accent.r * activeFillBrightness),
                Mathf.Clamp01(accent.g * activeFillBrightness),
                Mathf.Clamp01(accent.b * activeFillBrightness),
                1f
            );

            for (int i = 0; i < themeAccentGraphics.Length; i++)
            {
                Graphic g = themeAccentGraphics[i];
                if (g == null || g == levelNameText) continue;
                Color c = dither ? Dither(fill) : fill;
                g.color = new Color(c.r, c.g, c.b, g.color.a);
            }
        }

        if (levelNameText != null && currentLevelData != null &&
            currentLevelData.titleColorMode == LevelData.TitleColorMode.SmoothPalette)
        {
            Color c = dither ? Dither(accent) : accent;
            levelNameText.color = new Color(c.r, c.g, c.b, levelNameText.color.a);
        }

        if (themeOutlinePolygons != null)
        {
            Color outline = new Color(
                Mathf.Clamp01(accent.r * activeOutlineBrightness),
                Mathf.Clamp01(accent.g * activeOutlineBrightness),
                Mathf.Clamp01(accent.b * activeOutlineBrightness),
                1f
            );

            for (int i = 0; i < themeOutlinePolygons.Length; i++)
            {
                PolygonGraphic p = themeOutlinePolygons[i];
                if (p == null) continue;
                Color c = dither ? Dither(outline) : outline;
                p.outlineColor = new Color(c.r, c.g, c.b, p.outlineColor.a);
                p.SetVerticesDirty();
            }
        }

        if (IsStageSelectOpen && stageSelectHex != null)
            stageSelectHex.SetTargetColor(accent, instant: true, dither: dither);
    }

    void ResetStageInfoTransform()
    {
        if (stageInfoRoot != null)
            stageInfoRoot.anchoredPosition = stageInfoBasePos;
        if (stageInfoGroup != null)
            stageInfoGroup.alpha = 1f;
    }

    void ClearSelectedUI()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}