using UnityEngine;

public class Wall_scratch : MonoBehaviour
{
    public Material mat;
    private GameObject wall;
    private Mesh mesh;
    Vector3[] vertices = new Vector3[4];
    private float core_rOut = 1;
    private float rIn;
    private float rOut;
    public float speed = 5f;
    private float cosL, sinL;
    private float cosR, sinR;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        InitWall(mat, 120, 60, 9, 10);
    }

    // Update is called once per frame
    void Update()
    {
        if (rOut <= core_rOut)
        {
            Destroy(wall);
            return;
        }

        float offset = Time.deltaTime * speed;
        rIn -= offset;
        rOut -= offset;
        drawWall(Mathf.Max(rIn, core_rOut), rOut);
    }


    public void InitWall(Material mat, float angleL, float angleR, float rIn, float rOut)
    {
        MeshFilter mf = CreateMeshChild("wall", mat);
        wall = mf.gameObject;
        mesh = new Mesh();
        mesh.MarkDynamic();
        mf.mesh = mesh;
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        mr.material = mat;
        this.rIn = rIn;
        this.rOut = rOut;

        cosL = Mathf.Cos(angleL * Mathf.Deg2Rad);
        sinL = Mathf.Sin(angleL * Mathf.Deg2Rad);
        cosR = Mathf.Cos(angleR * Mathf.Deg2Rad);
        sinR = Mathf.Sin(angleR * Mathf.Deg2Rad);

        int[] triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        drawWall(rIn, rOut);
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
    }
    public void drawWall(float rIn, float rOut)
    {
        vertices[0] = new Vector3(cosL * rIn, sinL * rIn, 0);
        vertices[1] = new Vector3(cosL * rOut, sinL * rOut, 0);
        vertices[2] = new Vector3(cosR * rOut, sinR * rOut, 0);
        vertices[3] = new Vector3(cosR * rIn, sinR * rIn, 0);

        mesh.vertices = vertices;
        mesh.RecalculateBounds();
    }
    MeshFilter CreateMeshChild(string objName, Material mat)
    {
        GameObject child = new GameObject(objName);
        child.transform.SetParent(transform, false); // Привязываем к текущему объекту

        MeshFilter mf = child.AddComponent<MeshFilter>();
        MeshRenderer mr = child.AddComponent<MeshRenderer>();
        mr.material = mat;
        return mf;
    }
}
