using System;
using System.Collections.Generic;
using System.IO;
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
    public Button addFromDeviceButton;    // опционально: кнопка выбора файла с устройства
    public Transform songListContent;     // объект SongList
    public Button songItemTemplate;       // шаблон SongItemTemplate (выключенный)
    public TMP_Text songTitleText;        // текст SongTitleText в LeftSongPanel

    [Header("Загрузка музыки")]
    [Tooltip("Путь относительно папки Assets/Resources")]
    public string resourcesMusicFolder = "music";
    [Tooltip("Дополнительные треки вручную (если какие-то лежат вне Resources/music)")]
    public AudioClip[] extraClips;
    [Tooltip("Подхватывать .mp3/.wav/.ogg из папки CustomMusic рядом с .exe")]
    public bool scanCustomMusicFolder = true;

    [Header("Подсветка выбранного трека")]
    public Color normalItemColor = new Color(0.15f, 0.15f, 0.15f, 1f);
    public Color selectedItemColor = new Color(0.2f, 0.6f, 0.25f, 1f);

    public bool IsOpen { get; private set; }
    public bool BlockMenuStart => IsOpen || Time.frameCount == lastClosedFrame || startBlockTimer > 0f;

    private class SongEntry
    {
        public string displayName;
        public string saveId;      // для встроенных: имя клипа; для внешних: "file:" + путь
        public AudioClip clip;     // для внешних треков кэшируется после первой загрузки
        public string filePath;    // null для встроенных треков
        public bool IsExternal => !string.IsNullOrEmpty(filePath);
    }

    private readonly List<SongEntry> entries = new List<SongEntry>();
    private readonly List<Button> spawnedButtons = new List<Button>();

    private int lastClosedFrame = -1;
    private float startBlockTimer;
    private LevelData currentLevel;
    private SongEntry currentSelectedEntry;
    private bool clipsLoaded;
    private Coroutine loadCoroutine;

    private const string PrefsPrefix = "SelectedSong_";
    private const string FilePrefix = "file:";

    void Awake()
    {
        if (songItemTemplate != null)
            songItemTemplate.gameObject.SetActive(false);

        if (selectSongButton != null)
            selectSongButton.onClick.AddListener(OpenPicker);

        if (closeButton != null)
            closeButton.onClick.AddListener(ClosePicker);

        if (addFromDeviceButton != null)
            addFromDeviceButton.onClick.AddListener(BrowseAndAddDeviceTrack);

        if (songPickerPanel != null)
            songPickerPanel.SetActive(false);
    }

    void Start()
    {
        LoadEntries();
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

    void LoadEntries(bool forceRescanFolder = false)
    {
        if (clipsLoaded && !forceRescanFolder) return;

        if (!clipsLoaded)
        {
            clipsLoaded = true;
            entries.Clear();

            if (!string.IsNullOrEmpty(resourcesMusicFolder))
            {
                AudioClip[] loaded = Resources.LoadAll<AudioClip>(resourcesMusicFolder);
                for (int i = 0; i < loaded.Length; i++)
                    AddBuiltInEntry(loaded[i]);
            }

            if (extraClips != null)
            {
                for (int i = 0; i < extraClips.Length; i++)
                    AddBuiltInEntry(extraClips[i]);
            }
        }

        if (scanCustomMusicFolder)
        {
            List<string> files = DeviceMusicLoader.GetFilesInCustomFolder();
            for (int i = 0; i < files.Count; i++)
                AddExternalEntry(files[i]);
        }

        entries.Sort((a, b) =>
        {
            if (a.IsExternal != b.IsExternal)
                return a.IsExternal ? 1 : -1;
            return string.Compare(a.displayName, b.displayName, StringComparison.OrdinalIgnoreCase);
        });
    }

    void AddBuiltInEntry(AudioClip clip)
    {
        if (clip == null) return;
        for (int i = 0; i < entries.Count; i++)
        {
            if (!entries[i].IsExternal && entries[i].clip == clip)
                return;
        }

        entries.Add(new SongEntry
        {
            displayName = FormatSongName(clip.name),
            saveId = clip.name,
            clip = clip,
            filePath = null
        });
    }

    SongEntry AddExternalEntry(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

        if (!DeviceMusicLoader.IsSupportedAudioFile(path))
        {
            Debug.LogWarning($"[SongPickerUI] Неподдерживаемый формат: {Path.GetExtension(path)}. Поддерживаются только .mp3, .wav, .ogg");
            return null;
        }

        string fullPath = Path.GetFullPath(path);

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].IsExternal &&
                string.Equals(entries[i].filePath, fullPath, StringComparison.OrdinalIgnoreCase))
                return entries[i];
        }

        var entry = new SongEntry
        {
            displayName = FormatSongName(Path.GetFileNameWithoutExtension(fullPath)) + " [PC]",
            saveId = FilePrefix + fullPath,
            clip = null,
            filePath = fullPath
        };
        entries.Add(entry);
        return entry;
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

        for (int i = 0; i < entries.Count; i++)
        {
            SongEntry entry = entries[i];
            Button btn = Instantiate(songItemTemplate, songListContent);
            btn.gameObject.SetActive(true);
            btn.name = "Song_" + entry.displayName;

            TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = entry.displayName;

            SongEntry captured = entry;
            btn.onClick.AddListener(() => SelectEntry(captured, closeAfter: true));
            spawnedButtons.Add(btn);
        }

        RefreshSelectionHighlight();
    }

    public void OpenPicker()
    {
        if (IsOpen || spawner == null || !spawner.atLevelMenu) return;
        if (songPickerPanel == null) return;

        LoadEntries(forceRescanFolder: scanCustomMusicFolder);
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

    public void BrowseAndAddDeviceTrack()
    {
        DeviceMusicLoader.PickAudioFile(path =>
        {
            if (string.IsNullOrEmpty(path))
            {
                UpdateTitleText("ERR: EMPTY PATH");
                return;
            }

            if (!DeviceMusicLoader.IsSupportedAudioFile(path))
            {
                UpdateTitleText("ERR EXT: " + Path.GetExtension(path));
                return;
            }

            if (!File.Exists(path))
            {
                UpdateTitleText("ERR: NO FILE");
                return;
            }

            LoadEntries();
            SongEntry entry = AddExternalEntry(path);
            if (entry == null)
            {
                UpdateTitleText("ERR: ADD FAIL");
                return;
            }

            BuildList();
            SelectEntry(entry, closeAfter: true);
        });
    }

    public void SelectSong(AudioClip clip)
    {
        if (clip == null) return;
        LoadEntries();

        SongEntry entry = FindEntryByClip(clip);
        if (entry == null)
        {
            AddBuiltInEntry(clip);
            entry = FindEntryByClip(clip);
            BuildList();
        }

        if (entry != null)
            SelectEntry(entry, closeAfter: true);
    }

    void SelectEntry(SongEntry entry, bool closeAfter)
    {
        if (entry == null) return;

        if (entry.clip != null)
        {
            currentSelectedEntry = entry;
            SaveSelectedEntry(entry);
            ApplyClipToGame(entry.clip);
            UpdateTitleText(entry.displayName);
            RefreshSelectionHighlight();
            if (closeAfter) ClosePicker();
            return;
        }

        // Внешний трек: грузим асинхронно, сохраняем и подсвечиваем только при успехе
        if (loadCoroutine != null)
            StopCoroutine(loadCoroutine);

        SongEntry previousEntry = currentSelectedEntry;
        if (songTitleText != null)
            songTitleText.text = "LOADING...";

        if (closeAfter) ClosePicker();

        loadCoroutine = StartCoroutine(DeviceMusicLoader.LoadAudioClip(
            entry.filePath,
            loadedClip =>
            {
                loadCoroutine = null;
                entry.clip = loadedClip;
                currentSelectedEntry = entry;
                SaveSelectedEntry(entry);
                ApplyClipToGame(loadedClip);
                UpdateTitleText(entry.displayName);
                RefreshSelectionHighlight();
            },
            err =>
            {
                loadCoroutine = null;
                Debug.LogWarning("[SongPickerUI] " + err);
                currentSelectedEntry = previousEntry;
                UpdateTitleText(previousEntry != null ? previousEntry.displayName : "NO TRACK");
                RefreshSelectionHighlight();
            }
        ));
    }

    void SaveSelectedEntry(SongEntry entry)
    {
        if (currentLevel == null || entry == null) return;
        PlayerPrefs.SetString(GetPrefsKey(currentLevel), entry.saveId);
        PlayerPrefs.Save();
    }

    public void ApplySavedSongForLevel(LevelData level)
    {
        currentLevel = level;
        if (level == null) return;

        LoadEntries();

        SongEntry chosen = null;
        string savedId = PlayerPrefs.GetString(GetPrefsKey(level), "");

        if (!string.IsNullOrEmpty(savedId))
        {
            if (savedId.StartsWith(FilePrefix, StringComparison.Ordinal))
            {
                string path = savedId.Substring(FilePrefix.Length);
                chosen = AddExternalEntry(path);
            }
            else
            {
                chosen = FindEntryBySaveId(savedId);
            }
        }

        if (chosen == null && level.music != null)
        {
            AddBuiltInEntry(level.music);
            chosen = FindEntryByClip(level.music);
        }

        if (chosen == null && entries.Count > 0)
            chosen = entries[0];

        if (chosen != null)
        {
            SelectEntry(chosen, closeAfter: false);
        }
        else if (songTitleText != null)
        {
            songTitleText.text = "NO TRACK";
            RefreshSelectionHighlight();
        }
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

    string FormatSongName(string rawName)
    {
        if (string.IsNullOrEmpty(rawName)) return "NO TRACK";
        return rawName.Replace('_', ' ').ToUpperInvariant();
    }

    void UpdateTitleText(string title)
    {
        if (songTitleText == null) return;
        songTitleText.text = string.IsNullOrEmpty(title) ? "NO TRACK" : title;
    }

    void RefreshSelectionHighlight()
    {
        for (int i = 0; i < spawnedButtons.Count && i < entries.Count; i++)
        {
            Button btn = spawnedButtons[i];
            if (btn == null) continue;

            Image img = btn.GetComponent<Image>();
            if (img != null)
                img.color = (entries[i] == currentSelectedEntry) ? selectedItemColor : normalItemColor;
        }
    }

    SongEntry FindEntryBySaveId(string saveId)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].saveId == saveId)
                return entries[i];
        }
        return null;
    }

    SongEntry FindEntryByClip(AudioClip clip)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (!entries[i].IsExternal && entries[i].clip == clip)
                return entries[i];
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