using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class WallSpawner : MonoBehaviour
{
    [Header("Ссылки")]
    public ArenaGenerator arena;
    public PlayerController player;
    public Material wallMaterial;

    [Header("Параметры движения")]
    public float spawnRadius = 15f;
    public float wallThickness = 0.45f;
    public float wallSpeed = 6.0f;
    public float pauseBetweenPatterns = 0.55f; // Пауза после завершения всей серии

    public bool IsGameOver { get; private set; }
    public float ElapsedTime { get; private set; }
    public event System.Action OnGameOver;

    void Start()
    {
        StartCoroutine(PatternLoop());
    }

    void Update()
    {
        if (IsGameOver && Keyboard.current != null &&
            (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.rKey.wasPressedThisFrame))
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        if (!IsGameOver)
        {
            ElapsedTime += Time.deltaTime;
        }
    }

    IEnumerator PatternLoop()
    {
        yield return new WaitForSeconds(0.5f);

        while (!IsGameOver)
        {
            int patternType = Random.Range(0, 4);
            int startSector = Random.Range(0, arena.sides);
            int direction = Random.value > 0.5f ? 1 : -1;

            switch (patternType)
            {
                case 0:
                    yield return StartCoroutine(PatternAlternating(startSector));
                    break;
                case 1:
                    yield return StartCoroutine(PatternSpiral(startSector, direction));
                    break;
                case 2:
                    yield return StartCoroutine(PatternTunnel(startSector, direction));
                    break;
                case 3:
                    yield return StartCoroutine(PatternDoubleGates(startSector, direction));
                    break;
            }

            // Ждём, пока последняя волна паттерна отойдёт на безопасную дистанцию
            yield return new WaitForSeconds(pauseBetweenPatterns);
        }
    }

    // 1. Чередование секторов через один (классический "барабан")
    IEnumerator PatternAlternating(int offset)
    {
        int repeats = Random.Range(3, 5);
        float stepDelay = 2.4f / wallSpeed; // Расстояние между рядами ~2.4 юнита

        for (int r = 0; r < repeats; r++)
        {
            int shift = (offset + r) % 2;
            for (int i = 0; i < arena.sides; i++)
            {
                if (i % 2 == shift)
                    SpawnSingleWall(i, wallThickness);
            }
            yield return new WaitForSeconds(stepDelay);
        }
    }

    // 2. Спираль (одиночные блоки лесенкой)
    IEnumerator PatternSpiral(int startSector, int dir)
    {
        int steps = Random.Range(5, 8);
        float stepDelay = 1.25f / wallSpeed;

        for (int s = 0; s < steps; s++)
        {
            int sector = Mod(startSector + s * dir, arena.sides);
            SpawnSingleWall(sector, wallThickness * 1.2f);
            yield return new WaitForSeconds(stepDelay);
        }
    }

    // 3. Серия колец с одним проходом, смещающимся на 1 сектор за шаг
    IEnumerator PatternTunnel(int startGap, int dir)
    {
        int rings = Random.Range(3, 5);
        float stepDelay = 2.6f / wallSpeed;

        for (int r = 0; r < rings; r++)
        {
            int gap = Mod(startGap + r * dir, arena.sides);
            for (int i = 0; i < arena.sides; i++)
            {
                if (i != gap)
                    SpawnSingleWall(i, wallThickness);
            }
            yield return new WaitForSeconds(stepDelay);
        }
    }

    // 4. Двойные ворота (два прохода напротив друг друга)
    IEnumerator PatternDoubleGates(int startGap, int dir)
    {
        int rings = Random.Range(3, 5);
        int half = arena.sides / 2;
        float stepDelay = 2.2f / wallSpeed;

        for (int r = 0; r < rings; r++)
        {
            int gap1 = Mod(startGap + r * dir, arena.sides);
            int gap2 = Mod(gap1 + half, arena.sides);

            for (int i = 0; i < arena.sides; i++)
            {
                if (i != gap1 && i != gap2)
                    SpawnSingleWall(i, wallThickness);
            }
            yield return new WaitForSeconds(stepDelay);
        }
    }

    void SpawnSingleWall(int sectorIndex, float thickness)
    {
        if (IsGameOver) return;

        GameObject wallObj = new GameObject($"Wall_{sectorIndex}");
        wallObj.transform.SetParent(transform, false);

        Wall wall = wallObj.AddComponent<Wall>();
        wall.Init(
            sectorIndex,
            arena.sides,
            spawnRadius,
            thickness,
            wallSpeed,
            arena.centerOuterRadius,
            wallMaterial,
            player,
            this
        );
    }

    // Корректный остаток от деления для отрицательных чисел
    int Mod(int x, int m) => (x % m + m) % m;

    public void TriggerGameOver()
    {
        if (IsGameOver) return;
        IsGameOver = true;
        StopAllCoroutines();
        player.enabled = false;
        Debug.Log("GAME OVER! Нажмите Space или R для перезапуска.");
        OnGameOver?.Invoke();
    }
}