using UnityEngine;
using UnityEngine.InputSystem;

public class Wall_spawner : MonoBehaviour
{
    public bool IsGameOver;
    public bool atLevelMenu;

    [Header("ссылки")]
    public Map map;
    public Player player;
    public GameEffects gameEffects;

    [Header("трекинг")]
    private float waveMaxROut;
    private float distanceUntilNextWave;

    [Header("Spawner preferences")]
    public float base_spawnrange = 30f;
    public float waveGap = 5f;

    [Header("Wall preferences")]
    public Material material;
    public float base_thickness = 1f;
    public float base_speed = 8f;

    [Header("Game Over")]
    public float deathFreezeDuration = 0.8f;
    private float gameOverTimer;

    void Start()
    {
        spawnNextPattern();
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

            if (atLevelMenu && IsControlKeyPressed())
            {
                RestartGame();
            }
            return;
        }

        distanceUntilNextWave -= base_speed * Time.deltaTime;
        if (distanceUntilNextWave <= 0f) spawnNextPattern();
    }

    bool IsControlKeyPressed()
    {
        if (Keyboard.current == null) return false;

        return Keyboard.current.leftArrowKey.wasPressedThisFrame ||
               Keyboard.current.rightArrowKey.wasPressedThisFrame ||
               Keyboard.current.aKey.wasPressedThisFrame ||
               Keyboard.current.dKey.wasPressedThisFrame ||
               Keyboard.current.spaceKey.wasPressedThisFrame ||
               Keyboard.current.enterKey.wasPressedThisFrame;
    }

    public void RestartGame()
    {
        IsGameOver = false;
        atLevelMenu = false;
        gameOverTimer = 0f;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.GetComponent<Wall>() != null)
            {
                Destroy(child.gameObject);
            }
        }

        if (player != null)
            player.Revive();

        if (gameEffects != null)
            gameEffects.RestartEffects();

        distanceUntilNextWave = 0f;
        spawnNextPattern();
    }

    void spawnNextPattern()
    {
        waveMaxROut = base_spawnrange;
        int patternIndex = Random.Range(0, 5);
        switch (patternIndex)
        {
            case 0: pattern_alternating(); break;
            case 1: pattern_contradicting_gates(); break;
            case 2: pattern_double_spiral(); break;
            case 3: pattern_random_gates(); break;
            case 4: pattern_tight_spiral(); break;
        }

        float waveLength = waveMaxROut - base_spawnrange;
        distanceUntilNextWave += waveLength + waveGap;
    }

    void pattern_random_gates()
    {
        int repeats = Random.Range(2, 6);
        float gates_space = 5f;
        for (int r = 0; r < repeats; r++)
        {
            int freeSector = Random.Range(0, 6);
            for (int w = 0; w < 6; w++)
            {
                if (w == freeSector) continue;
                spawnSignleWall(w, base_spawnrange + r * gates_space, base_thickness, base_speed);
            }
        }
    }

    void pattern_contradicting_gates()
    {
        int repeats = Random.Range(2, 6);
        int freeSector = Random.Range(0, 6);
        float gates_space = 5f;
        for (int r = 0; r < repeats; r++)
        {
            freeSector = (freeSector + 3) % 6;
            for (int w = 0; w < 6; w++)
            {
                if (w == freeSector) continue;
                spawnSignleWall(w, base_spawnrange + r * gates_space, base_thickness, base_speed);
            }
        }
    }

    void pattern_alternating()
    {
        int sector = Random.Range(0, 6);
        int sector_2 = (sector + 1) % 6;
        int sector_3 = (sector + 3) % 6;
        int sector_4 = (sector + 4) % 6;
        float stick_thickness = base_thickness * 1.7f;
        float space = stick_thickness * 2.5f;
        int steps = 6;
        float sideLength = (steps - 1) * space + stick_thickness;
        for (int s = 0; s < 6; s++)
        {
            if (s == sector || s == sector_2 || s == sector_3 || s == sector_4) continue;
            spawnSignleWall(s, base_spawnrange, sideLength, base_speed);
        }
        for (int i = 0; i < steps; i++)
        {
            if (i % 2 == 1)
            {
                spawnSignleWall(sector, base_spawnrange + i * space, stick_thickness, base_speed);
                spawnSignleWall(sector_3, base_spawnrange + i * space, stick_thickness, base_speed);
            }
            else
            {
                spawnSignleWall(sector_2, base_spawnrange + i * space, stick_thickness, base_speed);
                spawnSignleWall(sector_4, base_spawnrange + i * space, stick_thickness, base_speed);
            }
        }
    }

    void pattern_double_spiral()
    {
        int startSector = Random.Range(0, 6);
        int dir = Random.value < 0.5f ? 1 : -1;
        int steps = Random.Range(4, 7);
        float space = base_thickness * 3.5f;

        for (int i = 0; i < steps; i++)
        {
            int s1 = ((startSector + i * dir) % 6 + 6) % 6;
            int s2 = (s1 + 1) % 6;
            int s3 = (s1 + 3) % 6;
            int s4 = (s1 + 4) % 6;

            float r = base_spawnrange + i * space;

            spawnSignleWall(s1, r, base_thickness, base_speed);
            spawnSignleWall(s2, r, base_thickness, base_speed);
            spawnSignleWall(s3, r, base_thickness, base_speed);
            spawnSignleWall(s4, r, base_thickness, base_speed);
        }
    }

    void pattern_tight_spiral()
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

            float r = base_spawnrange + i * stepOffset;

            spawnSignleWall(s1, r, stick_thickness, base_speed);
            spawnSignleWall(s2, r, stick_thickness, base_speed);
        }
    }

    void spawnSignleWall(int sector_index, float spawn_radius, float thickness, float speed)
    {
        GameObject wallObj = new GameObject("wall");
        wallObj.transform.SetParent(this.transform, false);
        Wall wall = wallObj.AddComponent<Wall>();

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
            gameEffects.TriggerFlash();
    }
}