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
    private Mesh coreMesh;
    private Mesh coreFillMesh;
    public float rIn = 0.88f;
    public float rOut = 1f;
    public float baseCoreScale = 1f;
    public Transform coreTransform;

    [Header("Sectors")]
    public float rIn_sectors = 0f;
    public float rOut_sectors = 10000f;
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
    private float lastDrawnIdleT = -1f;
    private bool wasInMenu;
    private readonly Vector3[] vertices_core = new Vector3[24];
    private readonly Vector3[] vertices_fill = new Vector3[6];

    private static readonly float[] cosCore1 = new float[6];
    private static readonly float[] sinCore1 = new float[6];
    private static readonly float[] cosCore2 = new float[6];
    private static readonly float[] sinCore2 = new float[6];
    private static readonly float[] cosFill = new float[6];
    private static readonly float[] sinFill = new float[6];
    private static bool trigReady;

    static void EnsureTrigCache()
    {
        if (trigReady) return;

        float leftAngle = 60f;
        float rightAngle = 0f;
        for (int i = 0; i < 6; ++i)
        {
            float a1 = leftAngle * Mathf.Deg2Rad;
            float a2 = rightAngle * Mathf.Deg2Rad;
            cosCore1[i] = Mathf.Cos(a1);
            sinCore1[i] = Mathf.Sin(a1);
            cosCore2[i] = Mathf.Cos(a2);
            sinCore2[i] = Mathf.Sin(a2);
            leftAngle += 60f;
            rightAngle += 60f;
        }

        float angle = 180f;
        for (int i = 0; i < 6; ++i)
        {
            float a = angle * Mathf.Deg2Rad;
            cosFill[i] = Mathf.Cos(a);
            sinFill[i] = Mathf.Sin(a);
            angle -= 60f;
        }

        trigReady = true;
    }

    void Start()
    {
        EnsureTrigCache();

        rIn_base = rIn;
        rOut_base = rOut;
        idleT = 0f;
        lastDrawnIdleT = 0f;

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
        if (!Mathf.Approximately(idleT, lastDrawnIdleT))
        {
            ApplyCoreRadiusByT();
            float scale = Mathf.Lerp(scale_at_death, baseCoreScale, idleT);
            SetCoreScale(scale);
        }
    }

    void ShrinkToBase()
    {
        idleT = Mathf.MoveTowards(idleT, 0f, Time.deltaTime / Mathf.Max(0.001f, revertTime));
        if (!Mathf.Approximately(idleT, lastDrawnIdleT))
        {
            ApplyCoreRadiusByT();
        }
    }

    void ApplyCoreRadiusByT()
    {
        lastDrawnIdleT = idleT;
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
        for (int i = 0; i < 6; ++i)
        {
            int v = i * 4;
            vertices_core[v] = new Vector3(rIn * cosCore1[i], rIn * sinCore1[i], 0f);
            vertices_core[v + 1] = new Vector3(rOut * cosCore1[i], rOut * sinCore1[i], 0f);
            vertices_core[v + 2] = new Vector3(rOut * cosCore2[i], rOut * sinCore2[i], 0f);
            vertices_core[v + 3] = new Vector3(rIn * cosCore2[i], rIn * sinCore2[i], 0f);

            vertices_fill[i] = new Vector3(cosFill[i] * rIn, sinFill[i] * rIn, 0.005f);
        }

        coreMesh.vertices = vertices_core;
        coreFillMesh.vertices = vertices_fill;
    }

    void drawCore()
    {
        coreMeshFilter = CreateMeshChild("CoreRing", mat_Foreground);
        coreTransform = coreMeshFilter.transform;

        int[] triangles = new int[36];
        for (int i = 0; i < 6; ++i)
        {
            int v = i * 4;
            vertices_core[v] = new Vector3(rIn * cosCore1[i], rIn * sinCore1[i], 0f);
            vertices_core[v + 1] = new Vector3(rOut * cosCore1[i], rOut * sinCore1[i], 0f);
            vertices_core[v + 2] = new Vector3(rOut * cosCore2[i], rOut * sinCore2[i], 0f);
            vertices_core[v + 3] = new Vector3(rIn * cosCore2[i], rIn * sinCore2[i], 0f);

            int ind = i * 6;
            triangles[ind] = v + 0;
            triangles[ind + 1] = v + 1;
            triangles[ind + 2] = v + 2;
            triangles[ind + 3] = v + 0;
            triangles[ind + 4] = v + 2;
            triangles[ind + 5] = v + 3;
        }

        coreMesh = new Mesh();
        coreMesh.MarkDynamic();
        coreMesh.vertices = vertices_core;
        coreMesh.triangles = triangles;
        coreMesh.RecalculateNormals();
        coreMesh.bounds = new Bounds(Vector3.zero, new Vector3(30f, 30f, 2f));
        coreMeshFilter.mesh = coreMesh;
    }

    void drawCoreFill()
    {
        coreFillMeshFilter = CreateMeshChild("CoreFill", mat_Background);
        coreFillMeshFilter.transform.SetParent(coreTransform, false);

        for (int i = 0; i < 6; ++i)
        {
            vertices_fill[i] = new Vector3(cosFill[i] * rIn, sinFill[i] * rIn, 0.005f);
        }

        int[] triangles = new int[]
        {
            0, 1, 2,
            0, 2, 3,
            0, 3, 4,
            0, 4, 5
        };

        coreFillMesh = new Mesh();
        coreFillMesh.MarkDynamic();
        coreFillMesh.vertices = vertices_fill;
        coreFillMesh.triangles = triangles;
        coreFillMesh.RecalculateNormals();
        coreFillMesh.bounds = new Bounds(Vector3.zero, new Vector3(30f, 30f, 2f));
        coreFillMeshFilter.mesh = coreFillMesh;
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
        mr.sharedMaterial = mat;
        return mf;
    }

    void OnDestroy()
    {
        if (coreMesh != null) Destroy(coreMesh);
        if (coreFillMesh != null) Destroy(coreFillMesh);
    }
}