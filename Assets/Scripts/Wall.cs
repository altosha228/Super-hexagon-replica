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

        float step = speed * Time.deltaTime;
        rIn -= step;
        rOut -= step;

        // Когда стена уходит внутрь центрального шестиугольника — удаляем её
        if (rOut <= destroyRadius)
        {
            Destroy(gameObject);
            return;
        }

        // Не даём внутреннему краю проваливаться глубже центрального шестиугольника
        float clampedIn = Mathf.Max(rIn, destroyRadius);
        UpdateVertices(clampedIn, rOut);
        mesh.vertices = vertices;
        mesh.RecalculateBounds();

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
        // 1. Проверка попадания в толщину кольца стены
        if (playerR >= rIn && playerR <= rOut)
        {
            // 2. Проверка попадания в угловой сектор стены
            float pAngle = player.CurrentAngleRad;
            if (pAngle >= a1 && pAngle <= a2)
            {
                spawner.TriggerGameOver();
            }
        }
    }
}