using Unity.VisualScripting.FullSerializer;
using UnityEngine;
using UnityEngine.InputSystem;



public class Player_scratch : MonoBehaviour
{
    [Header("ссылки")]
    public GameEffects_scratch gameEffects;



    public Material mat_Foreground;
    public float side = 1f;
    public float radius = 1f;
    public float angle = 0f;
    private Transform playerTransform;
    private Transform playerVisualTransform;
    private MeshFilter mf_visual;

    [Header("decorations")]
    public float maxTilt = 30f;
    private float currentTilt;
    public float CurrentTilt => currentTilt;
    public float tiltSpeed = 75f;

    [Header("Controls")]
    public float speed = 375f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        InitPlayer();
    }

    // Update is called once per frame
    void Update()
    {
        float direction = 0f;
        if(Keyboard.current.leftArrowKey.isPressed) direction += 1f;
        if(Keyboard.current.rightArrowKey.isPressed) direction += -1f;

        // поворот по орбите
        angle += direction * speed * Time.deltaTime;
        playerTransform.localRotation = Quaternion.Euler(0, 0, angle);

        // декоративный поворот самого треугольника
        float targetTilt = direction * maxTilt;
        currentTilt = Mathf.Lerp(currentTilt, targetTilt, Time.deltaTime * tiltSpeed);
        playerVisualTransform.localRotation = Quaternion.Euler(0, 0, currentTilt);

        float visualRadius = radius + gameEffects.currentPulse;   
        drawTriangle(visualRadius);
    }

    void InitPlayer()
    {
        GameObject player = new GameObject("player");
        player.transform.SetParent(transform);
        playerTransform = player.transform;
        mf_visual = CreateMeshChild("playerVisual", mat_Foreground);
        mf_visual.transform.SetParent(playerTransform, false);
        playerVisualTransform = mf_visual.transform;
        drawTriangle(1f);
        int[] triangles = new int[]
        {
            0, 1, 2  
        };
        mf_visual.mesh.triangles = triangles;
        mf_visual.mesh.RecalculateNormals();
    }

    void drawTriangle(float radius)
    {
        Vector3[] vertices = new Vector3[]
        {
            new Vector3(- side * 0.866f, side / 2, 0),        //0
            new Vector3(0, 0, 0),                         //1
            new Vector3(- side * 0.866f, 0 - side / 2, 0)     //2
        };
        mf_visual.mesh.vertices = vertices;
        mf_visual.transform.localPosition = new Vector3(radius, 0, 0);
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
