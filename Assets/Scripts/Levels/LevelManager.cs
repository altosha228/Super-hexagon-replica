using UnityEngine;
using UnityEngine.InputSystem;
using TMPro; // если используешь TextMeshPro для UI

public class LevelManager : MonoBehaviour
{
    [Header("Уровни")]
    public LevelData[] levels;
    public int currentIndex = 0;

    [Header("Ссылки")]
    public Wall_spawner spawner;
    public GameEffects gameEffects;
    public Player player;

    [Header("UI (опционально)")]
    public TMP_Text levelNameText;
    public TMP_Text difficultyText;

    void Start()
    {
        if (levels != null && levels.Length > 0)
            SelectLevel(currentIndex);
    }

    void Update()
    {
        if (spawner == null || !spawner.atLevelMenu || levels == null || levels.Length <= 1)
            return;

        if (Keyboard.current == null) return;

        if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
        {
            currentIndex = (currentIndex - 1 + levels.Length) % levels.Length;
            SelectLevel(currentIndex);
        }
        else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
        {
            currentIndex = (currentIndex + 1) % levels.Length;
            SelectLevel(currentIndex);
        }
    }

    public void SelectLevel(int index)
    {
        LevelData level = levels[index];
        if (level == null) return;

        if (gameEffects != null) gameEffects.ApplyLevel(level);
        if (spawner != null) spawner.ApplyLevel(level);
        player.ApplyLevel(level);

        if (levelNameText != null) levelNameText.text = level.levelName;
        if (difficultyText != null) difficultyText.text = level.difficulty;
    }
}