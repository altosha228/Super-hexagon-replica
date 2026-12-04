using UnityEngine;



public class Player_scratch : MonoBehaviour
{
    public Material mat_Foreground;
    public float radius = 1f;
    public float angle = 0f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void drawTriangle()
    {
        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        mr.material = mat_Foreground;
        Vector3[] vertices = new Vector3[3];
        
    }
}
