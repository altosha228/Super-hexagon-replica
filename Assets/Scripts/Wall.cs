using UnityEngine;

public class Wall : MonoBehaviour
{
    private Mesh mesh;
    private Vector3[] vertices = new Vector3[4];

    private float a1;
    private float a2;
    private float rIn;
    private float rOut;
    private float speed;
    private float destroyRadius;
    private float prevRIn;

    private PlayerController player;
    private WallSpawner spawner;

    public void Init(int sectorIndex, int totalSides, float startRadius, float thickness, float moveSpeed, float centerOuterRadius, Material mat, PlayerController playerRef, WallSpawner spawnerRef)
    {
        float angleStep = 2f * Mathf.PI / totalSides;
        a1 = sectorIndex * angleStep;
        a2 = (sectorIndex + 1) * angleStep;

        rIn = startRadius;
        rOut = startRadius + thickness;
        speed = moveSpeed;
        destroyRadius = centerOuterRadius;
        player = playerRef;
        spawner = spawnerRef;
        prevRIn = startRadius;

        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        mr.material = mat;

        mesh = new Mesh();
        UpdateVertices();
        mesh.vertices = vertices;
        // Порядок вершин против часовой стрелки с точки зрения камеры (-Z)
        mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    void Update()
    {
        if (spawner != null && spawner.IsGameOver) return;

        prevRIn = rIn;
        float step = speed * Time.deltaTime;
        rIn -= step;
        rOut -= step;

        if (rOut <= destroyRadius)
        {
            Destroy(gameObject);
            return;
        }

        float offset = GameEffects.CurrentPulseOffset;
        float clampedIn = Mathf.Max(rIn + offset, destroyRadius);
        float visualOut = Mathf.Max(rOut + offset, destroyRadius);
        UpdateVertices(clampedIn, visualOut);
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
    }
    void LateUpdate()
    {
        if (spawner != null && spawner.IsGameOver) return;
        CheckCollision();
    }

    void UpdateVertices() => UpdateVertices(rIn, rOut);

    void UpdateVertices(float inner, float outer)
    {
        vertices[0] = new Vector3(Mathf.Cos(a1) * inner, Mathf.Sin(a1) * inner, 0f);
        vertices[1] = new Vector3(Mathf.Cos(a1) * outer, Mathf.Sin(a1) * outer, 0f);
        vertices[2] = new Vector3(Mathf.Cos(a2) * outer, Mathf.Sin(a2) * outer, 0f);
        vertices[3] = new Vector3(Mathf.Cos(a2) * inner, Mathf.Sin(a2) * inner, 0f);
    }

    void CheckCollision()
    {
        if (player == null) return;

        float playerR = player.orbitRadius;
        float pAngle = player.CurrentAngleRad;

        // Проверяем только если игрок находится в угловом секторе этой стены
        if (pAngle >= a1 && pAngle <= a2)
        {
            // 1. Лобовое столкновение: передняя грань стены только что наехала на радиус игрока
            if (prevRIn > playerR && rIn <= playerR)
            {
                spawner.TriggerGameOver();
                return;
            }

            // 2. Боковое касание (торец): стена уже проходит мимо игрока — выталкиваем на ближайший край
            if (rIn <= playerR && rOut >= playerR)
            {
                float distToA1 = Mathf.Abs(pAngle - a1);
                float distToA2 = Mathf.Abs(pAngle - a2);
                const float edgeMargin = 0.002f;

                if (distToA1 < distToA2)
                    player.SetAngle(a1 - edgeMargin);
                else
                    player.SetAngle(a2 + edgeMargin);
            }
        }
    }
}