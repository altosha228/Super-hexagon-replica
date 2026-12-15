using UnityEngine;

[DefaultExecutionOrder(-5)]
public class Map : MonoBehaviour
{
    [Header("ссылки")]
    public GameEffects gameEffects;
    public Wall_spawner wall_spawner;

    public Material mat_Foreground;
    public Material mat_Background;
    public Material mat_BackgroundAlt;

    [Header("Core")]
    private MeshFilter coreMeshFilter;
    private MeshFilter coreFillMeshFilter;
    public float rIn = 0.88f;
    public float rOut = 1f;
    public float baseCoreScale = 1f;
    public Transform coreTransform;

    [Header("Sectors")]
    public float rIn_sectors = 0f;
    public float rOut_sectors = 1000f;
    public float sectorSwapInterval = 0.8f;

    private MeshRenderer mr_sectors1;
    private MeshRenderer mr_sectors2;
    private float sectorSwapTimer;
    private bool sectorsSwapped;

    [Header("Idle params")]
    public float revertTime = 0.5f;
    public float rIn_idle = 5.88f;
    public float rOut_idle = 6f;

    private float rIn_base;
    private float rOut_base;
    private float scale_at_death;
    private float idleT;
    private bool wasInMenu;
    private Vector3[] vertices_core = new Vector3[24];
    private Vector3[] vertices_fill = new Vector3[6];

    void Start()
    {
        rIn_base = rIn;
        rOut_base = rOut;
        idleT = 0f;

        drawCore();
        drawCoreFill();
        drawSectors();
    }

    void Update()
    {
        if (wall_spawner != null && (wall_spawner.IsGameOver || wall_spawner.atLevelMenu))
        {
            sectorSwapTimer = 0f;
            return;
        }

        if (sectorSwapInterval <= 0f) return;

        sectorSwapTimer += Time.deltaTime;
        if (sectorSwapTimer >= sectorSwapInterval)
        {
            sectorSwapTimer -= sectorSwapInterval;
            sectorsSwapped = !sectorsSwapped;

            if (mr_sectors1 != null && mr_sectors2 != null)
            {
                mr_sectors1.sharedMaterial = sectorsSwapped ? mat_BackgroundAlt : mat_Background;
                mr_sectors2.sharedMaterial = sectorsSwapped ? mat_Background : mat_BackgroundAlt;
            }
        }
    }

    void LateUpdate()
    {
        if (wall_spawner != null && wall_spawner.atLevelMenu)
        {
            ExpandToIdle();
            return;
        }

        if (wall_spawner != null && wall_spawner.IsGameOver)
            return;

        wasInMenu = false;

        if (idleT > 0f)
        {
            ShrinkToBase();
        }

        float pulse = (gameEffects != null) ? gameEffects.currentPulse : 0f;
        SetCoreScale(baseCoreScale + baseCoreScale * pulse * (1f - idleT));
    }

    void ExpandToIdle()
    {
        if (!wasInMenu)
        {
            wasInMenu = true;
            scale_at_death = coreTransform.localScale.x;
        }

        idleT = Mathf.MoveTowards(idleT, 1f, Time.deltaTime / Mathf.Max(0.001f, revertTime));
        ApplyCoreRadiusByT();

        float scale = Mathf.Lerp(scale_at_death, baseCoreScale, idleT);
        SetCoreScale(scale);
    }

    void ShrinkToBase()
    {
        idleT = Mathf.MoveTowards(idleT, 0f, Time.deltaTime / Mathf.Max(0.001f, revertTime));
        ApplyCoreRadiusByT();
    }

    void ApplyCoreRadiusByT()
    {
        rIn = Mathf.Lerp(rIn_base, rIn_idle, idleT);
        rOut = Mathf.Lerp(rOut_base, rOut_idle, idleT);
        rIn = Mathf.Min(rIn, rOut - 0.001f);

        redrawCore(rIn, rOut);
    }

    public void SetCoreScale(float scale)
    {
        coreTransform.localScale = new Vector3(scale, scale, 1f);
    }

    void redrawCore(float rIn, float rOut)
    {
        float leftAngle = 60f;
        float rightAngle = 0f;
        for (int i = 0; i < 6; ++i)
        {
            float a1 = leftAngle * Mathf.Deg2Rad;
            float a2 = rightAngle * Mathf.Deg2Rad;

            int v = i * 4;
            vertices_core[v] = new Vector3(rIn * Mathf.Cos(a1), rIn * Mathf.Sin(a1), 0);
            vertices_core[v + 1] = new Vector3(rOut * Mathf.Cos(a1), rOut * Mathf.Sin(a1), 0);
            vertices_core[v + 2] = new Vector3(rOut * Mathf.Cos(a2), rOut * Mathf.Sin(a2), 0);
            vertices_core[v + 3] = new Vector3(rIn * Mathf.Cos(a2), rIn * Mathf.Sin(a2), 0);
            leftAngle += 60;
            rightAngle += 60;
        }

        float angle = 180f;
        for (int i = 0; i < 6; ++i)
        {
            float a = angle * Mathf.Deg2Rad;
            vertices_fill[i] = new Vector3(Mathf.Cos(a) * rIn, Mathf.Sin(a) * rIn, 0.005f);
            angle -= 60;
        }
        coreMeshFilter.mesh.vertices = vertices_core;
        coreFillMeshFilter.mesh.vertices = vertices_fill;
        coreMeshFilter.mesh.RecalculateBounds();
        coreFillMeshFilter.mesh.RecalculateBounds();
    }

    void drawCore()
    {
        coreMeshFilter = CreateMeshChild("CoreRing", mat_Foreground);
        coreTransform = coreMeshFilter.transform;

        Vector3[] vertices = new Vector3[24];
        int[] triangles = new int[36];

        float leftAngle = 60f;
        float rightAngle = 0f;
        for (int i = 0; i < 6; ++i)
        {
            float a1 = leftAngle * Mathf.Deg2Rad;
            float a2 = rightAngle * Mathf.Deg2Rad;

            int v = i * 4;
            vertices[v] = new Vector3(rIn * Mathf.Cos(a1), rIn * Mathf.Sin(a1), 0);
            vertices[v + 1] = new Vector3(rOut * Mathf.Cos(a1), rOut * Mathf.Sin(a1), 0);
            vertices[v + 2] = new Vector3(rOut * Mathf.Cos(a2), rOut * Mathf.Sin(a2), 0);
            vertices[v + 3] = new Vector3(rIn * Mathf.Cos(a2), rIn * Mathf.Sin(a2), 0);

            int ind = i * 6;
            triangles[ind] = v + 0;
            triangles[ind + 1] = v + 1;
            triangles[ind + 2] = v + 2;
            triangles[ind + 3] = v + 0;
            triangles[ind + 4] = v + 2;
            triangles[ind + 5] = v + 3;

            leftAngle += 60;
            rightAngle += 60;
        }
        Mesh mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        coreMeshFilter.mesh = mesh;
    }

    void drawCoreFill()
    {
        coreFillMeshFilter = CreateMeshChild("CoreFill", mat_Background);
        coreFillMeshFilter.transform.SetParent(coreTransform, false);

        Vector3[] vertices = new Vector3[6];
        float radius = rIn;
        float angle = 180f;
        for (int i = 0; i < 6; ++i)
        {
            float a = angle * Mathf.Deg2Rad;
            vertices[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0.005f);
            angle -= 60;
        }
        int[] triangles = new int[]
        {
            0, 1, 2,
            0, 2, 3,
            0, 3, 4,
            0, 4, 5
        };
        Mesh mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        coreFillMeshFilter.mesh = mesh;
    }

    void drawSectors()
    {
        MeshFilter mf1 = CreateMeshChild("Sectors_1", mat_Background, out mr_sectors1);
        MeshFilter mf2 = CreateMeshChild("Sectors_2", mat_BackgroundAlt, out mr_sectors2);
        Vector3[] vertices1 = new Vector3[12];
        Vector3[] vertices2 = new Vector3[12];
        float leftAngle = 120f;
        float rightAngle = 60f;
        for (int i = 0; i < 3; i++)
        {
            float la = leftAngle * Mathf.Deg2Rad;
            float ra = rightAngle * Mathf.Deg2Rad;
            vertices1[i * 4 + 0] = new Vector3(Mathf.Cos(la) * rIn_sectors, Mathf.Sin(la) * rIn_sectors, 0.05f);
            vertices1[i * 4 + 1] = new Vector3(Mathf.Cos(la) * rOut_sectors, Mathf.Sin(la) * rOut_sectors, 0.05f);
            vertices1[i * 4 + 2] = new Vector3(Mathf.Cos(ra) * rOut_sectors, Mathf.Sin(ra) * rOut_sectors, 0.05f);
            vertices1[i * 4 + 3] = new Vector3(Mathf.Cos(ra) * rIn_sectors, Mathf.Sin(ra) * rIn_sectors, 0.05f);
            leftAngle += 120f;
            rightAngle += 120f;
        }
        leftAngle = 60f;
        rightAngle = 0f;
        for (int i = 0; i < 3; i++)
        {
            float la = leftAngle * Mathf.Deg2Rad;
            float ra = rightAngle * Mathf.Deg2Rad;
            vertices2[i * 4 + 0] = new Vector3(Mathf.Cos(la) * rIn_sectors, Mathf.Sin(la) * rIn_sectors, 0.05f);
            vertices2[i * 4 + 1] = new Vector3(Mathf.Cos(la) * rOut_sectors, Mathf.Sin(la) * rOut_sectors, 0.05f);
            vertices2[i * 4 + 2] = new Vector3(Mathf.Cos(ra) * rOut_sectors, Mathf.Sin(ra) * rOut_sectors, 0.05f);
            vertices2[i * 4 + 3] = new Vector3(Mathf.Cos(ra) * rIn_sectors, Mathf.Sin(ra) * rIn_sectors, 0.05f);
            leftAngle += 120f;
            rightAngle += 120f;
        }
        int[] triangles = new int[]
        {
            0, 1, 2, 0, 2, 3,
            4, 5, 6, 4, 6, 7,
            8, 9, 10, 8, 10, 11
        };
        mf1.mesh.vertices = vertices1;
        mf1.mesh.triangles = triangles;
        mf1.mesh.RecalculateNormals();
        mf2.mesh.vertices = vertices2;
        mf2.mesh.triangles = triangles;
        mf2.mesh.RecalculateNormals();
    }

    MeshFilter CreateMeshChild(string objName, Material mat)
    {
        return CreateMeshChild(objName, mat, out _);
    }

    MeshFilter CreateMeshChild(string objName, Material mat, out MeshRenderer mr)
    {
        GameObject child = new GameObject(objName);
        child.transform.SetParent(transform, false);

        MeshFilter mf = child.AddComponent<MeshFilter>();
        mr = child.AddComponent<MeshRenderer>();
        mr.material = mat;
        return mf;
    }
}