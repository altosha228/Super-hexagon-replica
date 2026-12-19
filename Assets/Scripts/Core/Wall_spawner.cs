using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class Wall_spawner : MonoBehaviour
{
    public bool IsGameOver;
    public bool atLevelMenu;

    [Header("ссылки")]
    public Map map;
    public Player player;
    public GameEffects gameEffects;
    public LevelManager levelManager;

    [Header("трекинг")]
    private float waveMaxROut;
    private float distanceUntilNextWave;

    [Header("Spawner preferences")]
    public float base_spawnrange = 120f;
    public float firstWaveSpawnRange = 30f;
    public float waveGap = 5f;

    [Header("Паттерны (расстояния)")]
    public float gatesSpace = 5f;
    public float patternSpaceMult = 1f;

    [Header("Wall preferences")]
    public Material material;
    public float base_thickness = 1f;
    public float base_speed = 8f;

    [Header("Динамическая скорость от музыки")]
    private bool scaleSpeedWithSection = false;
    [Tooltip("На сколько процентов (0.5 = +50%, 1.0 = +100%) ускоряются стены при sectionLevel = 1.")]
    public float sectionSpeedMultiplier = 0.5f;
    public float speedSmooth = 8f;
    public float CurrentWallSpeed { get; private set; }

    [Header("Game Over")]
    public float deathFreezeDuration = 0.8f;
    private float gameOverTimer;
    public float menuInputDelay = 0.4f;

    private readonly List<Wall> activeWalls = new List<Wall>(128);
    private readonly Stack<Wall> wallPool = new Stack<Wall>(128);

    void Start()
    {
        IsGameOver = true; atLevelMenu = true; gameOverTimer = deathFreezeDuration + menuInputDelay;
    }

    void Update()
    {
        if (IsGameOver)
        {
            gameOverTimer += Time.deltaTime;
            if (gameOverTimer >= deathFreezeDuration)
            {
                atLevelMenu = true;
            }

            if (atLevelMenu && (levelManager == null || !levelManager.BlockMenuStart) && gameOverTimer >= deathFreezeDuration + menuInputDelay && IsControlKeyPressed())
            {
                RestartGame();
            }
            return;
        }

        UpdateWallSpeed();

        distanceUntilNextWave -= CurrentWallSpeed * Time.deltaTime;
        if (distanceUntilNextWave <= 0f)
        {
            spawnNextPattern(base_spawnrange);
            distanceUntilNextWave += (waveMaxROut - base_spawnrange) + waveGap;
        }
    }

    void UpdateWallSpeed()
    {
        if (!scaleSpeedWithSection || gameEffects == null)
        {
            CurrentWallSpeed = base_speed;
            return;
        }

        float targetSpeed = base_speed * (1f + gameEffects.sectionLevel * sectionSpeedMultiplier);
        CurrentWallSpeed = Mathf.Lerp(CurrentWallSpeed, targetSpeed, Time.deltaTime * speedSmooth);
    }

    bool IsControlKeyPressed()
    {
        bool keyPressed = Keyboard.current != null && (
            Keyboard.current.leftArrowKey.wasPressedThisFrame ||
            Keyboard.current.rightArrowKey.wasPressedThisFrame ||
            Keyboard.current.aKey.wasPressedThisFrame ||
            Keyboard.current.dKey.wasPressedThisFrame ||
            Keyboard.current.spaceKey.wasPressedThisFrame ||
            Keyboard.current.enterKey.wasPressedThisFrame
        );

        bool touchPressed = false;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touchId);
            if (!overUI)
                touchPressed = true;
        }

        return keyPressed || touchPressed;
    }

    public void RestartGame()
    {
        IsGameOver = false;
        atLevelMenu = false;
        gameOverTimer = 0f;

        for (int i = activeWalls.Count - 1; i >= 0; i--)
        {
            Wall w = activeWalls[i];
            if (w != null && !w.isPooled)
            {
                w.isPooled = true;
                w.gameObject.SetActive(false);
                wallPool.Push(w);
            }
        }
        activeWalls.Clear();

        if (player != null)
            player.Revive();

        if (gameEffects != null)
        {
            gameEffects.RestartEffects();
            gameEffects.PlayRestartSound();
        }

        UpdateWallSpeed();
        SpawnInitialWaves();
    }

    internal void ReturnToPool(Wall wall)
    {
        if (wall == null || wall.isPooled) return;

        wall.isPooled = true;
        wall.gameObject.SetActive(false);

        int idx = activeWalls.IndexOf(wall);
        if (idx >= 0)
        {
            int last = activeWalls.Count - 1;
            activeWalls[idx] = activeWalls[last];
            activeWalls.RemoveAt(last);
        }

        wallPool.Push(wall);
    }

    void SpawnInitialWaves()
    {
        float currentSpawn = firstWaveSpawnRange;
        do
        {
            spawnNextPattern(currentSpawn);
            currentSpawn = waveMaxROut + waveGap;
        }
        while (currentSpawn < base_spawnrange);

        distanceUntilNextWave = currentSpawn - base_spawnrange;
    }

    void spawnNextPattern(float spawnRange)
    {
        waveMaxROut = spawnRange;
        int patternIndex = Random.Range(0, 5);
        switch (patternIndex)
        {
            case 0: pattern_alternating(spawnRange); break;
            case 1: pattern_contradicting_gates(spawnRange); break;
            case 2: pattern_double_spiral(spawnRange); break;
            case 3: pattern_random_gates(spawnRange); break;
            case 4: pattern_tight_spiral(spawnRange); break;
        }
    }

    void pattern_random_gates(float spawnRange)
    {
        int repeats = Random.Range(2, 6);
        float gates_space = Mathf.Max(0.5f, gatesSpace);
        for (int r = 0; r < repeats; r++)
        {
            int freeSector = Random.Range(0, 6);
            for (int w = 0; w < 6; w++)
            {
                if (w == freeSector) continue;
                spawnSignleWall(w, spawnRange + r * gates_space, base_thickness, CurrentWallSpeed);
            }
        }
    }

    void pattern_contradicting_gates(float spawnRange)
    {
        int repeats = Random.Range(2, 6);
        int freeSector = Random.Range(0, 6);
        float gates_space = Mathf.Max(0.5f, gatesSpace);
        for (int r = 0; r < repeats; r++)
        {
            freeSector = (freeSector + 3) % 6;
            for (int w = 0; w < 6; w++)
            {
                if (w == freeSector) continue;
                spawnSignleWall(w, spawnRange + r * gates_space, base_thickness, CurrentWallSpeed);
            }
        }
    }

    void pattern_alternating(float spawnRange)
    {
        int sector = Random.Range(0, 6);
        int sector_2 = (sector + 1) % 6;
        int sector_3 = (sector + 3) % 6;
        int sector_4 = (sector + 4) % 6;
        float stick_thickness = base_thickness * 1.7f;
        float space = stick_thickness * 2.5f * Mathf.Max(0.1f, patternSpaceMult);
        int steps = 6;
        float sideLength = (steps - 1) * space + stick_thickness;
        for (int s = 0; s < 6; s++)
        {
            if (s == sector || s == sector_2 || s == sector_3 || s == sector_4) continue;
            spawnSignleWall(s, spawnRange, sideLength, CurrentWallSpeed);
        }
        for (int i = 0; i < steps; i++)
        {
            if (i % 2 == 1)
            {
                spawnSignleWall(sector, spawnRange + i * space, stick_thickness, CurrentWallSpeed);
                spawnSignleWall(sector_3, spawnRange + i * space, stick_thickness, CurrentWallSpeed);
            }
            else
            {
                spawnSignleWall(sector_2, spawnRange + i * space, stick_thickness, CurrentWallSpeed);
                spawnSignleWall(sector_4, spawnRange + i * space, stick_thickness, CurrentWallSpeed);
            }
        }
    }

    void pattern_double_spiral(float spawnRange)
    {
        int startSector = Random.Range(0, 6);
        int dir = Random.value < 0.5f ? 1 : -1;
        int steps = Random.Range(4, 7);
        float space = base_thickness * 3.5f * Mathf.Max(0.1f, patternSpaceMult);

        for (int i = 0; i < steps; i++)
        {
            int s1 = ((startSector + i * dir) % 6 + 6) % 6;
            int s2 = (s1 + 1) % 6;
            int s3 = (s1 + 3) % 6;
            int s4 = (s1 + 4) % 6;

            float r = spawnRange + i * space;

            spawnSignleWall(s1, r, base_thickness, CurrentWallSpeed);
            spawnSignleWall(s2, r, base_thickness, CurrentWallSpeed);
            spawnSignleWall(s3, r, base_thickness, CurrentWallSpeed);
            spawnSignleWall(s4, r, base_thickness, CurrentWallSpeed);
        }
    }

    void pattern_tight_spiral(float spawnRange)
    {
        int startSector = Random.Range(0, 6);
        int dir = Random.value < 0.5f ? 1 : -1;
        int steps = 11;
        float stick_thickness = base_thickness * 1.75f;
        float stepOffset = stick_thickness * 0.98f;

        for (int i = 0; i < steps; i++)
        {
            int s1 = ((startSector + i * dir) % 6 + 6) % 6;
            int s2 = (s1 + 3) % 6;

            float r = spawnRange + i * stepOffset;

            spawnSignleWall(s1, r, stick_thickness, CurrentWallSpeed);
            spawnSignleWall(s2, r, stick_thickness, CurrentWallSpeed);
        }
    }

    void spawnSignleWall(int sector_index, float spawn_radius, float thickness, float speed)
    {
        Wall wall = null;
        while (wallPool.Count > 0 && wall == null)
        {
            wall = wallPool.Pop();
        }

        if (wall == null)
        {
            GameObject wallObj = new GameObject("wall");
            wallObj.transform.SetParent(this.transform, false);
            wall = wallObj.AddComponent<Wall>();
        }
        else
        {
            wall.gameObject.SetActive(true);
        }

        wall.isPooled = false;
        activeWalls.Add(wall);

        float rOut = spawn_radius + thickness;
        if (rOut > waveMaxROut) waveMaxROut = rOut;

        wall.InitWall(sector_index, spawn_radius, rOut, speed, material, player, map, this, gameEffects);
    }

    public void TriggerGameOver()
    {
        if (IsGameOver) return;
        IsGameOver = true;
        atLevelMenu = false;
        gameOverTimer = 0f;
        StopAllCoroutines();

        if (player != null)
            player.PlayDeathAnimation();

        if (gameEffects != null)
        {
            gameEffects.PlayDeathSound();
            gameEffects.TriggerFlash();
        }
    }

    public void ApplyLevel(LevelData level)
    {
        if (level == null) return;

        base_speed = level.base_speed;
        gatesSpace = level.gatesSpace;
        patternSpaceMult = level.patternSpaceMult;
        sectionSpeedMultiplier = level.sectionSpeedMultiplier;
        scaleSpeedWithSection = level.scaleWithSpeedSection;
    }
}