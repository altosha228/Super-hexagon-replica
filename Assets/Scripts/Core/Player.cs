using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class Player : MonoBehaviour
{
    [Header("ссылки")]
    public GameEffects gameEffects;
    public Wall_spawner spawner;
    public Map map;

    public Material mat_Foreground;
    public float side = 0.24f;
    public float radius = 1.4f;
    public float angle = 0f;
    private Transform playerTransform;
    private Transform playerVisualTransform;
    private MeshFilter mf_visual;
    private Mesh playerMesh;
    private readonly Vector3[] triangleVertices = new Vector3[3];
    private float lastSide = -1f;

    [Header("decorations")]
    public float maxTilt = 30f;
    private float currentTilt;
    public float CurrentTilt => currentTilt;
    public float tiltSpeed = 20f;

    [Header("Controls")]
    public bool scaleSpeedWithWalls = true;
    public float speed = 435f;
    public float minSpeed = 435f;
    public float degreesPerWallUnit = 54.375f;

    [Header("Death Animation")]
    public float deathDuration = 1.5f;
    public int waveCount = 8;
    public float waveMaxScale = 3.7f;
    public float waveThickness = 0.09f;
    private bool isDead;

    const float COS30 = 0.8660254f;
    private float baseRadius;
    private float baseROut;

    private static readonly int[] waveTriangles = new int[]
    {
        0, 1, 4,  0, 4, 3,
        1, 2, 5,  1, 5, 4,
        2, 0, 3,  2, 3, 5
    };

    private static readonly Vector2[] waveCornerDirs = new Vector2[]
    {
        new Vector2(-0.5f,  0.866025f),
        new Vector2( 1.0f,  0.0f),
        new Vector2(-0.5f, -0.866025f)
    };

    void Start()
    {
        if (map == null)
            map = (Map)GetComponent(typeof(Map));

        baseRadius = radius;
        baseROut = (map != null) ? map.rOut : 1f;

        InitPlayer();
    }

    void Update()
    {
        if (isDead) return;

        float direction = 0f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.isPressed || Keyboard.current.aKey.isPressed) direction += 1f;
            if (Keyboard.current.rightArrowKey.isPressed || Keyboard.current.dKey.isPressed) direction += -1f;
        }

        if (Touchscreen.current != null)
        {
            float halfWidth = Screen.width * 0.5f;
            var touches = Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                if (!touch.press.isPressed) continue;

                float x = touch.position.ReadValue().x;
                if (x < halfWidth) direction += 1f;
                else direction += -1f;
            }
        }

        direction = Mathf.Clamp(direction, -1f, 1f);

        float currentSpeed = (scaleSpeedWithWalls && spawner != null)
            ? Mathf.Max(minSpeed, spawner.CurrentWallSpeed * degreesPerWallUnit)
            : speed;

        angle += direction * currentSpeed * Time.deltaTime;

        float targetTilt = direction * maxTilt;
        currentTilt = Mathf.Lerp(currentTilt, targetTilt, Time.deltaTime * tiltSpeed);
    }

    void LateUpdate()
    {
        float sectorOffset = Mathf.Repeat(angle, 60f) - 30f;
        float hexFactor = COS30 / Mathf.Cos(sectorOffset * Mathf.Deg2Rad);

        float visualRadius;
        if (map != null)
        {
            float coreScale = (map.coreTransform != null) ? map.coreTransform.localScale.x : 1f;
            radius = baseRadius + (map.rOut - baseROut) * hexFactor;
            visualRadius = baseRadius + (map.rOut * coreScale - baseROut) * hexFactor;
        }
        else
        {
            float pulse = (gameEffects != null) ? gameEffects.currentPulse : 0f;
            visualRadius = radius + pulse;
        }

        if (spawner != null && spawner.atLevelMenu)
        {
            drawTriangle(visualRadius);
            return;
        }

        if (isDead) return;

        playerTransform.localRotation = Quaternion.Euler(0, 0, angle);
        playerVisualTransform.localRotation = Quaternion.Euler(0, 0, currentTilt);

        drawTriangle(visualRadius);
    }

    public void Revive()
    {
        StopAllCoroutines();
        isDead = false;
        currentTilt = 0f;

        if (playerVisualTransform != null)
        {
            for (int i = playerVisualTransform.childCount - 1; i >= 0; i--)
            {
                Transform child = playerVisualTransform.GetChild(i);
                MeshFilter childMf = child.GetComponent<MeshFilter>();
                if (childMf != null && childMf.sharedMesh != null)
                    Destroy(childMf.sharedMesh);
                Destroy(child.gameObject);
            }
        }
    }

    public void PlayDeathAnimation()
    {
        if (isDead) return;
        isDead = true;
        StartCoroutine(DeathWavesRoutine());
    }

    IEnumerator DeathWavesRoutine()
    {
        float spawnInterval = deathDuration / waveCount;
        float singleWaveLife = deathDuration / waveCount;

        for (int i = 0; i < waveCount; i++)
        {
            StartCoroutine(AnimateSingleWave(singleWaveLife));
            if (i < waveCount - 1)
                yield return new WaitForSeconds(spawnInterval);
        }
    }

    IEnumerator AnimateSingleWave(float duration)
    {
        GameObject waveObj = new GameObject("DeathWave");
        waveObj.transform.SetParent(playerVisualTransform, false);

        float centroidOffset = -side * 0.57735f;
        waveObj.transform.localPosition = new Vector3(centroidOffset, 0f, -0.01f);

        MeshFilter mf = waveObj.AddComponent<MeshFilter>();
        MeshRenderer mr = waveObj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat_Foreground;

        Vector3[] vertices = new Vector3[6];
        Mesh mesh = new Mesh();
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.triangles = waveTriangles;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(10f, 10f, 1f));
        mf.mesh = mesh;

        float baseCircumradius = side * 0.57735f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - (1f - t) * (1f - t);

            float scale = Mathf.Lerp(1f, waveMaxScale, eased);
            float outerR = baseCircumradius * scale;
            float innerR = Mathf.Max(0f, outerR - waveThickness * 2f);

            for (int i = 0; i < 3; i++)
            {
                vertices[i] = new Vector3(waveCornerDirs[i].x * outerR, waveCornerDirs[i].y * outerR, 0.025f);
                vertices[i + 3] = new Vector3(waveCornerDirs[i].x * innerR, waveCornerDirs[i].y * innerR, 0.025f);
            }

            mesh.vertices = vertices;
            yield return null;
        }

        Destroy(mesh);
        Destroy(waveObj);
    }

    void InitPlayer()
    {
        GameObject player = new GameObject("player");
        player.transform.SetParent(transform, false);
        playerTransform = player.transform;
        mf_visual = CreateMeshChild("playerVisual", mat_Foreground);
        mf_visual.transform.SetParent(playerTransform, false);
        playerVisualTransform = mf_visual.transform;

        playerMesh = new Mesh();
        playerMesh.MarkDynamic();
        mf_visual.mesh = playerMesh;

        drawTriangle(radius);
        playerMesh.triangles = new int[] { 0, 1, 2 };
        playerMesh.RecalculateNormals();
    }

    void drawTriangle(float radius)
    {
        if (!Mathf.Approximately(side, lastSide))
        {
            triangleVertices[0] = new Vector3(-side * 0.866f, side * 0.5f, 0f);
            triangleVertices[1] = Vector3.zero;
            triangleVertices[2] = new Vector3(-side * 0.866f, -side * 0.5f, 0f);
            playerMesh.vertices = triangleVertices;
            lastSide = side;
        }

        playerVisualTransform.localPosition = new Vector3(radius, 0f, 0f);
    }

    MeshFilter CreateMeshChild(string objName, Material mat)
    {
        GameObject child = new GameObject(objName);
        child.transform.SetParent(transform, false);

        MeshFilter mf = child.AddComponent<MeshFilter>();
        MeshRenderer mr = child.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        return mf;
    }

    public void ApplyLevel(LevelData level)
    {
        if (level == null) return;

        scaleSpeedWithWalls = level.scaleWithSpeedSection;
        minSpeed = level.playerMinSpeed;
    }

    void OnDestroy()
    {
        if (playerMesh != null) Destroy(playerMesh);
    }
}