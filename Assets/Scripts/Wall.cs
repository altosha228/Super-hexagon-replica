using UnityEngine;

[DefaultExecutionOrder(5)]
public class Wall : MonoBehaviour
{
    [Header("ссылки")]
    public Map map;
    public Player player;
    public Wall_spawner spawner;
    public GameEffects gameEffects;

    private static int lastPushFrame = -1;
    private float prevRIn;

    const float ANGLE_STEP = 60f;
    private static readonly int[] sharedTriangles = new int[] { 0, 1, 2, 0, 2, 3 };

    private MeshFilter mf;
    private MeshRenderer mr;
    private Mesh mesh;
    private readonly Vector3[] vertices = new Vector3[4];

    private float aL;
    private float aR;
    private float mid;
    private float cm, sm;
    private float rIn;
    private float rOut;
    public float speed = 5f;
    private float cosL, sinL;
    private float cosR, sinR;

    internal bool isPooled;

    [Header("Collision")]
    public float outerEdgeForgiveness = 0.55f;

    [Header("revert params")]
    public float revert_speed = 35f;

    void Update()
    {
        if (spawner != null && spawner.atLevelMenu)
        {
            revertToIdle();
            return;
        }
        if (spawner != null && spawner.IsGameOver) return;

        if (rOut <= map.rOut)
        {
            Recycle();
            return;
        }

        prevRIn = rIn;
        float currentSpeed = (spawner != null) ? spawner.CurrentWallSpeed : speed;
        float offset = Time.deltaTime * currentSpeed;
        rIn -= offset;
        rOut -= offset;

        CheckCollision();
    }

    void LateUpdate()
    {
        if (spawner != null && spawner.IsGameOver && rIn > 40f)
        {
            Recycle();
            return;
        }

        float pulse = (gameEffects != null) ? gameEffects.currentPulse : 0f;
        float visualRin = Mathf.Max(rIn + pulse, map.rOut + pulse);
        float visualRout = rOut + pulse;

        if (visualRin >= visualRout)
        {
            Recycle();
            return;
        }

        drawWall(visualRin, visualRout);
    }

    void Recycle()
    {
        if (spawner != null)
            spawner.ReturnToPool(this);
        else
            Destroy(gameObject);
    }

    void revertToIdle()
    {
        float offset = revert_speed * Time.deltaTime;
        rIn += offset;
        rOut += offset;
    }

    const float COS30 = 0.8660254f;
    private static float lastPushDir;

    public void CheckCollision()
    {
        float inD = Mathf.Max(rIn, map.rOut) * COS30;
        float s = player.side;
        float R = player.radius;

        // Стена ещё гарантированно дальше кончика треугольника игрока
        if (inD > R + s) return;

        // Когда игрок вне центра, противоположные сектора недосягаемы
        if (R > s * 1.5f && Mathf.Abs(Mathf.DeltaAngle(mid, player.angle)) > 60f) return;

        float outD = rOut * COS30;

        float pa = player.angle * Mathf.Deg2Rad;
        float cp = Mathf.Cos(pa), sp = Mathf.Sin(pa);

        Vector2 tip = new Vector2(R * cp, R * sp);
        float tipD = tip.x * cm + tip.y * sm;
        float prevInD = Mathf.Max(prevRIn, map.rOut) * COS30;

        bool tipIn = Inside(tip, mid, cm, sm, inD, outD, out float tipDepth);
        if (tipIn && prevInD > tipD)
        {
            spawner.TriggerGameOver();
            return;
        }

        float pushOutD = (rOut - outerEdgeForgiveness) * COS30;
        if (pushOutD <= inD) return;

        float tl = player.CurrentTilt * Mathf.Deg2Rad;
        float ct = Mathf.Cos(tl), st = Mathf.Sin(tl);

        float maxDepth = 0f;
        for (int e = -1; e <= 1; e += 2)
        {
            for (int i = 1; i <= 16; i++)
            {
                float t = i * 0.0625f;

                float ox = -s * 0.866f * t;
                float oy = e * s * 0.5f * t;

                float rx = ox * ct - oy * st;
                float ry = ox * st + oy * ct;

                float lx = R + rx;
                float ly = ry;
                Vector2 p = new Vector2(lx * cp - ly * sp, lx * sp + ly * cp);

                if (Inside(p, mid, cm, sm, inD, pushOutD, out float depth))
                    maxDepth = Mathf.Max(maxDepth, depth);
            }
        }

        if (Inside(tip, mid, cm, sm, inD, pushOutD, out float tipPushDepth))
            maxDepth = Mathf.Max(maxDepth, tipPushDepth);

        if (maxDepth <= 0f) return;

        float tipAng = Mathf.Atan2(tip.y, tip.x) * Mathf.Rad2Deg;
        float dir = Mathf.Sign(Mathf.DeltaAngle(mid, tipAng));

        if (lastPushFrame == Time.frameCount && lastPushDir != dir)
        {
            spawner.TriggerGameOver();
            return;
        }

        player.angle = Mathf.Repeat(player.angle + dir * (maxDepth + 0.05f), 360f);
        lastPushFrame = Time.frameCount;
        lastPushDir = dir;
    }

    bool Inside(Vector2 p, float mid, float cm, float sm, float inD, float outD, out float depth)
    {
        float d = p.x * cm + p.y * sm;
        if (d < inD || d > outD)
        {
            depth = 0f;
            return false;
        }

        float ang = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
        float delta = Mathf.Abs(Mathf.DeltaAngle(mid, ang));
        depth = 30f - delta;
        return delta < 30f;
    }

    public void InitWall(int sector_index, float rIn, float rOut, float speed, Material material, Player player, Map map, Wall_spawner spawner, GameEffects gameEffects)
    {
        bool firstInit = (mesh == null);
        if (firstInit)
        {
            mf = gameObject.AddComponent<MeshFilter>();
            mesh = new Mesh();
            mesh.MarkDynamic();
            mf.mesh = mesh;

            mr = gameObject.AddComponent<MeshRenderer>();
        }

        mr.sharedMaterial = material;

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
        mid = (aL + aR) * 0.5f;

        float midRad = mid * Mathf.Deg2Rad;
        cm = Mathf.Cos(midRad);
        sm = Mathf.Sin(midRad);

        cosL = Mathf.Cos(aL * Mathf.Deg2Rad);
        sinL = Mathf.Sin(aL * Mathf.Deg2Rad);
        cosR = Mathf.Cos(aR * Mathf.Deg2Rad);
        sinR = Mathf.Sin(aR * Mathf.Deg2Rad);

        float pulse = (gameEffects != null) ? gameEffects.currentPulse : 0f;
        drawWall(rIn + pulse, rOut + pulse);

        if (firstInit)
        {
            mesh.triangles = sharedTriangles;
            mesh.RecalculateNormals();
        }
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

    void OnDestroy()
    {
        if (mesh != null)
            Destroy(mesh);
    }
}