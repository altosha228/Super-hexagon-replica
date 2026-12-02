using UnityEngine;

public class ArenaGenerator : MonoBehaviour
{
    [Header("Параметры сетки")]
    public int sides = 6;

    [Header("Центральный шестиугольник")]
    public float centerInnerRadius = 0.65f;
    public float centerOuterRadius = 0.85f;
    public Material foregroundMaterial;

    [Header("Фоновые сектора")]
    public float backgroundRadius = 30f;
    public Material backgroundAltMaterial;

    private Transform centerTransform;

    void Start()
    {
        GenerateBackgroundSectors();
        GenerateCenterHexagon();
        CreateCenterFill(centerTransform);
    }

    void GenerateBackgroundSectors()
    {
        GameObject bgObj = new GameObject("BackgroundSectors");
        bgObj.transform.SetParent(transform, false);
        bgObj.transform.localPosition = new Vector3(0f, 0f, 0.1f);

        MeshFilter mf = bgObj.AddComponent<MeshFilter>();
        MeshRenderer mr = bgObj.AddComponent<MeshRenderer>();
        mr.material = backgroundAltMaterial;

        Mesh mesh = new Mesh();
        int sectorCount = sides / 2;
        Vector3[] vertices = new Vector3[sectorCount * 4];
        int[] triangles = new int[sectorCount * 6];

        float angleStep = 2f * Mathf.PI / sides;

        for (int i = 0; i < sectorCount; i++)
        {
            int sectorIndex = i * 2;
            float a1 = sectorIndex * angleStep;
            float a2 = (sectorIndex + 1) * angleStep;

            int v = i * 4;
            vertices[v] = new Vector3(Mathf.Cos(a1) * centerInnerRadius, Mathf.Sin(a1) * centerInnerRadius, 0f);
            vertices[v + 1] = new Vector3(Mathf.Cos(a1) * backgroundRadius, Mathf.Sin(a1) * backgroundRadius, 0f);
            vertices[v + 2] = new Vector3(Mathf.Cos(a2) * backgroundRadius, Mathf.Sin(a2) * backgroundRadius, 0f);
            vertices[v + 3] = new Vector3(Mathf.Cos(a2) * centerInnerRadius, Mathf.Sin(a2) * centerInnerRadius, 0f);

            int t = i * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 2;
            triangles[t + 2] = v + 1;

            triangles[t + 3] = v;
            triangles[t + 4] = v + 3;
            triangles[t + 5] = v + 2;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    void GenerateCenterHexagon()
    {
        GameObject centerObj = new GameObject("CenterHexagon");
        centerObj.transform.SetParent(transform, false);
        centerTransform = centerObj.transform;

        MeshFilter mf = centerObj.AddComponent<MeshFilter>();
        MeshRenderer mr = centerObj.AddComponent<MeshRenderer>();
        mr.material = foregroundMaterial;

        Mesh mesh = new Mesh();
        Vector3[] vertices = new Vector3[sides * 4];
        int[] triangles = new int[sides * 6];

        float angleStep = 2f * Mathf.PI / sides;

        for (int i = 0; i < sides; i++)
        {
            float a1 = i * angleStep;
            float a2 = (i + 1) * angleStep;

            int v = i * 4;
            vertices[v] = new Vector3(Mathf.Cos(a1) * centerInnerRadius, Mathf.Sin(a1) * centerInnerRadius, 0f);
            vertices[v + 1] = new Vector3(Mathf.Cos(a1) * centerOuterRadius, Mathf.Sin(a1) * centerOuterRadius, 0f);
            vertices[v + 2] = new Vector3(Mathf.Cos(a2) * centerOuterRadius, Mathf.Sin(a2) * centerOuterRadius, 0f);
            vertices[v + 3] = new Vector3(Mathf.Cos(a2) * centerInnerRadius, Mathf.Sin(a2) * centerInnerRadius, 0f);

            int t = i * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 2;
            triangles[t + 2] = v + 1;

            triangles[t + 3] = v;
            triangles[t + 4] = v + 3;
            triangles[t + 5] = v + 2;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }
    void CreateCenterFill(Transform centerParent)
    {
        GameObject fillObj = new GameObject("CenterFill");
        // Ставим чуть ближе к камере (Z = -0.005), чем фон, но чуть глубже самой рамки ядра
        fillObj.transform.SetParent(centerParent, false);
        fillObj.transform.localPosition = new Vector3(0f, 0f, -0.005f);

        MeshFilter mf = fillObj.AddComponent<MeshFilter>();
        MeshRenderer mr = fillObj.AddComponent<MeshRenderer>();

        Material fillMat = new Material(Shader.Find("Unlit/Color"));
        fillMat.color = Camera.main != null ? Camera.main.backgroundColor : Color.black;
        mr.material = fillMat;

        // Берём радиус чуть больше внутреннего (середину толщины рамки), чтобы не было щелей на стыке
        float r = (centerInnerRadius + centerOuterRadius) * 0.5f;
        float angleStep = 2f * Mathf.PI / sides;

        Vector3[] vertices = new Vector3[sides + 1];
        vertices[0] = Vector3.zero;
        for (int i = 0; i < sides; i++)
        {
            float a = i * angleStep;
            vertices[i + 1] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
        }

        int[] triangles = new int[sides * 3];
        for (int i = 0; i < sides; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % sides + 1;
            triangles[i * 3 + 2] = i + 1;
        }

        Mesh mesh = new Mesh { vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    // Пригодится позже для пульсации центра под музыку
    public void SetCenterScale(float scale)
    {
        if (centerTransform != null)
            centerTransform.localScale = new Vector3(scale, scale, 1f);
    }
}