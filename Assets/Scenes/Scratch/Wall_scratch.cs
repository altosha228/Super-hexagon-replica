using UnityEngine;

public class Wall_scratch : MonoBehaviour
{
    const float ANGLE_STEP = 60f;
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
        
    }

    // Update is called once per frame
    void Update()
    {
        if (rOut <= core_rOut)
        {
            Destroy(gameObject);
            return;
        }

        float offset = Time.deltaTime * speed;
        rIn -= offset;
        rOut -= offset;
        drawWall(Mathf.Max(rIn, core_rOut), rOut);
    }


    public void InitWall(int sector_index, float rIn, float rOut, float speed, Material material)
    {
        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        mesh = new Mesh();
        mesh.MarkDynamic();
        mf.mesh = mesh;
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        mr.material = material;
        this.speed = speed;
        this.rIn = rIn;
        this.rOut = rOut;

        float angleR = sector_index * ANGLE_STEP;
        float angleL = (sector_index + 1) * ANGLE_STEP;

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
}
