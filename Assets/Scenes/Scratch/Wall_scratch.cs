using UnityEngine;

public class Wall_scratch : MonoBehaviour
{
    [Header("ссылки")]
    public Map map;
    public Player_scratch player;
    public Wall_spawner_scratch spawner;


    private float prevRIn;

    const float ANGLE_STEP = 60f;
    private Mesh mesh;
    Vector3[] vertices = new Vector3[4];
    private float aL;
    private float aR;
    private float rIn;
    private float rOut;
    public float speed = 5f;
    private float cosL, sinL;
    private float cosR, sinR;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void LateUpdate()
    {
        if (spawner != null && spawner.IsGameOver) return;

        // 1. Сначала проверяем поглощение ядром
        if (rOut <= map.rOut)
        {
            Destroy(gameObject);
            return;
        }

        // 2. Запоминаем старый радиус и двигаем стену
        prevRIn = rIn;
        float offset = Time.deltaTime * speed;
        rIn -= offset;
        rOut -= offset;

        // 3. Проверяем коллизию уже по новой позиции и только потом перерисовываем меш
        CheckCollision();
        drawWall(Mathf.Max(rIn, map.rOut), rOut);
    }

    public void CheckCollision()
    {
        bool inRadius = (rIn <= player.radius && rOut >= player.radius);
        if (!inRadius) return;

        float midAngle = (aL + aR) * 0.5f;
        float halfWidth = Mathf.Abs(aL - aR) * 0.5f;
        float delta = Mathf.DeltaAngle(midAngle, player.angle);

        // Если игрок в пустом секторе (вне ширины этой стены) — столкновения нет
        if (Mathf.Abs(delta) >= halfWidth) return;

        if (prevRIn > player.radius)
            spawner.TriggerGameOver();
        else
        {
            // Прижимаем к левому (aL) или правому (aR) торцу стены
            player.angle = (delta >= 0f) ? aL : aR;
        }
    }

    public void InitWall(int sector_index, float rIn, float rOut, float speed, Material material, Player_scratch player, Map map, Wall_spawner_scratch spawner)
    {
        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        mesh = new Mesh();
        mesh.MarkDynamic();
        mf.mesh = mesh;
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        mr.material = material;
        this.player = player;
        this.map = map;
        this.spawner = spawner;
        this.speed = speed;
        this.rIn = rIn;
        this.prevRIn = rIn;
        this.rOut = rOut;

        aR = sector_index * ANGLE_STEP;
        aL = (sector_index + 1) * ANGLE_STEP;

        cosL = Mathf.Cos(aL * Mathf.Deg2Rad);
        sinL = Mathf.Sin(aL * Mathf.Deg2Rad);
        cosR = Mathf.Cos(aR * Mathf.Deg2Rad);
        sinR = Mathf.Sin(aR * Mathf.Deg2Rad);

        int[] triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        drawWall(rIn, rOut);
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
    }
    public void drawWall(float rIn, float rOut)
    {
        vertices[0] = new Vector3(cosL * rIn, sinL * rIn, 0.01f);
        vertices[1] = new Vector3(cosL * rOut, sinL * rOut, 0.01f);
        vertices[2] = new Vector3(cosR * rOut, sinR * rOut, 0.01f);
        vertices[3] = new Vector3(cosR * rIn, sinR * rIn, 0.01f);

        mesh.vertices = vertices;
        mesh.RecalculateBounds();
    }
}
