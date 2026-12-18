using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class SongPickerUI : MonoBehaviour
{
    [Header("Ссылки")]
    public GameEffects gameEffects;
    public Wall_spawner spawner;
    public LevelManager levelManager;

    [Header("Панели и кнопки")]
    public GameObject songPickerPanel;
    public Button selectSongButton;       // кнопка SelectSongBtn в LeftSongPanel
    public Button closeButton;            // кнопка CloseBtn в SongPickerPanel
    public Transform songListContent;     // объект SongList
    public Button songItemTemplate;       // шаблон SongItemTemplate (выключенный)
    public TMP_Text songTitleText;        // текст SongTitleText в LeftSongPanel

    [Header("Загрузка музыки")]
    [Tooltip("Путь относительно папки Assets/Resources")]
    public string resourcesMusicFolder = "music";
    [Tooltip("Дополнительные треки вручную (если какие-то лежат вне Resources/music)")]
    public AudioClip[] extraClips;

    [Header("Подсветка выбранного трека")]
    public Color normalItemColor = new Color(0.15f, 0.15f, 0.15f, 1f);
    public Color selectedItemColor = new Color(0.2f, 0.6f, 0.25f, 1f);

    public bool IsOpen { get; private set; }
    public bool BlockMenuStart => IsOpen || Time.frameCount == lastClosedFrame || startBlockTimer > 0f;

    private readonly List<AudioClip> availableClips = new List<AudioClip>();
    private readonly List<Button> spawnedButtons = new List<Button>();

    private int lastClosedFrame = -1;
    private float startBlockTimer;
    private LevelData currentLevel;
    private AudioClip currentSelectedClip;
    private bool clipsLoaded;

    private const string PrefsPrefix = "SelectedSong_";

    void Awake()
    {
        if (songItemTemplate != null)
            songItemTemplate.gameObject.SetActive(false);

        if (selectSongButton != null)
            selectSongButton.onClick.AddListener(OpenPicker);

        if (closeButton != null)
            closeButton.onClick.AddListener(ClosePicker);

        if (songPickerPanel != null)
            songPickerPanel.SetActive(false);
    }

    void Start()
    {
        LoadClips();
        BuildList();

        if (currentLevel != null)
            ApplySavedSongForLevel(currentLevel);
    }

    void Update()
    {
        if (startBlockTimer > 0f)
            startBlockTimer -= Time.unscaledDeltaTime;

        if (!IsOpen) return;

        // Если игра стартовала извне — закрываем окно
        if (spawner != null && !spawner.atLevelMenu)
        {
            ClosePicker();
            return;
        }

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            ClosePicker();
    }

    void LoadClips()
    {
        if (clipsLoaded) return;
        clipsLoaded = true;

        availableClips.Clear();

        if (!string.IsNullOrEmpty(resourcesMusicFolder))
        {
            AudioClip[] loaded = Resources.LoadAll<AudioClip>(resourcesMusicFolder);
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && !availableClips.Contains(loaded[i]))
                    availableClips.Add(loaded[i]);
            }
        }

        if (extraClips != null)
        {
            for (int i = 0; i < extraClips.Length; i++)
            {
                if (extraClips[i] != null && !availableClips.Contains(extraClips[i]))
                    availableClips.Add(extraClips[i]);
            }
        }

        availableClips.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));
    }

    void BuildList()
    {
        if (songListContent == null || songItemTemplate == null) return;

        for (int i = 0; i < spawnedButtons.Count; i++)
        {
            if (spawnedButtons[i] != null)
                Destroy(spawnedButtons[i].gameObject);
        }
        spawnedButtons.Clear();

        for (int i = 0; i < availableClips.Count; i++)
        {
            AudioClip clip = availableClips[i];
            Button btn = Instantiate(songItemTemplate, songListContent);
            btn.gameObject.SetActive(true);
            btn.name = "Song_" + clip.name;

            TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = FormatSongName(clip);

            AudioClip captured = clip;
            btn.onClick.AddListener(() => SelectSong(captured));
            spawnedButtons.Add(btn);
        }

        RefreshSelectionHighlight();
    }

    public void OpenPicker()
    {
        if (IsOpen || spawner == null || !spawner.atLevelMenu) return;
        if (songPickerPanel == null) return;

        LoadClips();
        if (spawnedButtons.Count == 0 && availableClips.Count > 0)
            BuildList();

        IsOpen = true;
        songPickerPanel.SetActive(true);
        RefreshSelectionHighlight();
        ClearSelectedUI();
    }

    public void ClosePicker()
    {
        if (!IsOpen) return;

        IsOpen = false;
        lastClosedFrame = Time.frameCount;
        startBlockTimer = 0.15f;

        if (songPickerPanel != null)
            songPickerPanel.SetActive(false);

        ClearSelectedUI();
    }

    public void SelectSong(AudioClip clip)
    {
        if (clip == null) return;

        currentSelectedClip = clip;

        if (currentLevel != null)
        {
            string key = GetPrefsKey(currentLevel);
            PlayerPrefs.SetString(key, clip.name);
            PlayerPrefs.Save();
        }

        ApplyClipToGame(clip);
        UpdateTitleText(clip);
        RefreshSelectionHighlight();
        ClosePicker();
    }

    public void ApplySavedSongForLevel(LevelData level)
    {
        currentLevel = level;
        if (level == null) return;

        LoadClips();

        AudioClip chosen = null;
        string savedName = PlayerPrefs.GetString(GetPrefsKey(level), "");

        if (!string.IsNullOrEmpty(savedName))
            chosen = FindClipByName(savedName);

        if (chosen == null)
            chosen = level.music;

        if (chosen == null && availableClips.Count > 0)
            chosen = availableClips[0];

        currentSelectedClip = chosen;

        if (chosen != null)
        {
            ApplyClipToGame(chosen);
            UpdateTitleText(chosen);
        }
        else if (songTitleText != null)
        {
            songTitleText.text = "NO TRACK";
        }

        RefreshSelectionHighlight();
    }

    void ApplyClipToGame(AudioClip clip)
    {
        if (gameEffects == null || clip == null) return;

        if (gameEffects.audioSource != null && gameEffects.audioSource.clip != clip)
        {
            gameEffects.audioSource.Stop();
            gameEffects.audioSource.clip = clip;
        }

        // Обновляем карту бочки и секций под выбранный трек (кэш / фоновый расчёт)
        if (gameEffects.intensityAnalyzer != null)
            gameEffects.intensityAnalyzer.SetClip(clip, currentLevel);
    }

    string FormatSongName(AudioClip clip)
    {
        if (clip == null) return "NO TRACK";
        return clip.name.Replace('_', ' ').ToUpperInvariant();
    }

    void UpdateTitleText(AudioClip clip)
    {
        if (songTitleText == null) return;
        songTitleText.text = FormatSongName(clip);
    }

    void RefreshSelectionHighlight()
    {
        for (int i = 0; i < spawnedButtons.Count && i < availableClips.Count; i++)
        {
            Button btn = spawnedButtons[i];
            if (btn == null) continue;

            Image img = btn.GetComponent<Image>();
            if (img != null)
                img.color = (availableClips[i] == currentSelectedClip) ? selectedItemColor : normalItemColor;
        }
    }

    AudioClip FindClipByName(string clipName)
    {
        for (int i = 0; i < availableClips.Count; i++)
        {
            if (availableClips[i] != null && availableClips[i].name == clipName)
                return availableClips[i];
        }
        return null;
    }

    string GetPrefsKey(LevelData level)
    {
        string id = string.IsNullOrEmpty(level.levelName) ? level.name : level.levelName;
        return PrefsPrefix + id;
    }

    void ClearSelectedUI()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}