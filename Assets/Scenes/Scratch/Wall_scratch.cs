using UnityEngine;

[DefaultExecutionOrder(5)]
public class Wall_scratch : MonoBehaviour
{
    [Header("ссылки")]
    public Map map;
    public Player_scratch player;
    public Wall_spawner_scratch spawner;
    public GameEffects_scratch gameEffects;

    private static int lastPushFrame = -1;
    private float prevRIn;

    const float ANGLE_STEP = 60f;
    private Mesh mesh;
    private Vector3[] vertices = new Vector3[4];
    private float aL;
    private float aR;
    private float rIn;
    private float rOut;
    public float speed = 5f;
    private float cosL, sinL;
    private float cosR, sinR;

    void Update()
    {
        if (spawner != null && spawner.IsGameOver) return;

        if (rOut <= map.rOut)
        {
            Destroy(gameObject);
            return;
        }

        prevRIn = rIn;
        float offset = Time.deltaTime * speed;
        rIn -= offset;
        rOut -= offset;

        CheckCollision();
    }

    void LateUpdate()
    {
        if (spawner != null && spawner.IsGameOver) return;

        float pulse = (gameEffects != null) ? gameEffects.currentPulse : 0f;
        float visualRin = rIn + pulse;
        float visualRout = rOut + pulse;

        drawWall(Mathf.Max(visualRin, map.rOut + pulse), visualRout);
    }

    const float COS30 = 0.8660254f;
    private static float lastPushDir;

    public void CheckCollision()
    {
        float mid = (aL + aR) * 0.5f;
        float midRad = mid * Mathf.Deg2Rad;
        float cm = Mathf.Cos(midRad), sm = Mathf.Sin(midRad);

        // плоская стена: расстояние считается проекцией на середину сектора
        float inD = Mathf.Max(rIn, map.rOut) * COS30;
        float outD = rOut * COS30;

        float pa = player.angle * Mathf.Deg2Rad;
        float cp = Mathf.Cos(pa), sp = Mathf.Sin(pa);
        float s = player.side;
        float R = player.radius;

        // 1. Лобовой удар: внутренний край стены пересёк кончик в этом кадре
        Vector2 tip = new Vector2(R * cp, R * sp);
        float tipD = tip.x * cm + tip.y * sm;                       // расстояние кончика до плоскости стены
        float prevInD = Mathf.Max(prevRIn, map.rOut) * COS30;       // где был внутренний край в прошлом кадре

        bool tipIn = Inside(tip, mid, cm, sm, inD, outD, out float tipDepth);
        if (tipIn && prevInD > tipD)
        {
            Debug.Log($"DEATH tip (frontal): tipD={tipD} prevInD={prevInD}");
            spawner.TriggerGameOver();
            return;
        }

        // 2. Боковые рёбра с учётом декоративного наклона (он вращает треугольник вокруг кончика)
        float tl = player.CurrentTilt * Mathf.Deg2Rad;
        float ct = Mathf.Cos(tl), st = Mathf.Sin(tl);

        float maxDepth = 0f;
        for (int e = -1; e <= 1; e += 2)
        {
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;

                // точка ребра относительно кончика
                float ox = -s * 0.866f * t;
                float oy = e * s * 0.5f * t;

                // поворот на наклон вокруг кончика
                float rx = ox * ct - oy * st;
                float ry = ox * st + oy * ct;

                // в локальные координаты орбиты, затем поворот на угол игрока
                float lx = R + rx;
                float ly = ry;
                Vector2 p = new Vector2(lx * cp - ly * sp, lx * sp + ly * cp);

                if (Inside(p, mid, cm, sm, inD, outD, out float depth))
                    maxDepth = Mathf.Max(maxDepth, depth);
            }
        }
        // кончик, зашедший в торец сбоку, тоже выталкиваем, а не убиваем
        if (tipIn) maxDepth = Mathf.Max(maxDepth, tipDepth);
        if (maxDepth <= 0f) return;

        // 3. Отталкиваем в ту сторону, где находится кончик
        float tipAng = Mathf.Atan2(tip.y, tip.x) * Mathf.Rad2Deg;
        float dir = Mathf.Sign(Mathf.DeltaAngle(mid, tipAng));

        // зажало: две стены толкают в разные стороны в одном кадре
        if (lastPushFrame == Time.frameCount && lastPushDir != dir)
        {
            Debug.Log("DEATH pinch: две стены толкают в разные стороны");
            spawner.TriggerGameOver();
            return;
        }

        player.angle = Mathf.Repeat(player.angle + dir * (maxDepth + 0.05f), 360f);
        lastPushFrame = Time.frameCount;
        lastPushDir = dir;
    }

    bool Inside(Vector2 p, float mid, float cm, float sm, float inD, float outD, out float depth)
    {
        float ang = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
        float delta = Mathf.Abs(Mathf.DeltaAngle(mid, ang));
        float d = p.x * cm + p.y * sm;              // расстояние до плоскости стены
        depth = 30f - delta;                        // насколько точка зашла за боковой торец
        return delta < 30f && d >= inD && d <= outD;
    }

    public void InitWall(int sector_index, float rIn, float rOut, float speed, Material material, Player_scratch player, Map map, Wall_spawner_scratch spawner, GameEffects_scratch gameEffects)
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
        this.gameEffects = gameEffects;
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
        float pulse = (gameEffects != null) ? gameEffects.currentPulse : 0f;
        drawWall(rIn + pulse, rOut + pulse);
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