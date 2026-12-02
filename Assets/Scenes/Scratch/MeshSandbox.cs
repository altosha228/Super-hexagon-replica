using UnityEngine;

public class MeshSandbox : MonoBehaviour
{
    public Material mat;

    void Start()
    {
        // 1. Добавляем компоненты отрисовки
        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        mr.material = mat;

        Vector3[] vertices = new Vector3[24];
        int[] triangles = new int[36];
        float rIn = 0.7f;
        float rOut = 1f;

        float leftAngle = 60f;
        float rightAngle = 0f;
        for (int i = 0; i < 6; ++i)
        {
            float a1 = leftAngle * Mathf.Deg2Rad;
            float a2 = rightAngle * Mathf.Deg2Rad;

            int v = i * 4;
            vertices[v] = new Vector3(rIn * Mathf.Cos(a1), rIn * Mathf.Sin(a1), 0);           //0
            vertices[v + 1] = new Vector3(rOut * Mathf.Cos(a1), rOut * Mathf.Sin(a1), 0);     //1
            vertices[v + 2] = new Vector3(rOut * Mathf.Cos(a2), rOut * Mathf.Sin(a2), 0);     //2
            vertices[v + 3] = new Vector3(rIn * Mathf.Cos(a2), rIn * Mathf.Sin(a2), 0);       //3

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
        mf.mesh = mesh;
    }
}