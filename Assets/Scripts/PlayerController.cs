using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Параметры движения")]
    public float orbitRadius = 1.15f;      // Расстояние от центра
    public float moveSpeedDeg = 360f;      // Скорость вращения (градусов в секунду)
    public float triangleSize = 0.14f;     // Размер треугольника

    [Header("Внешний вид")]
    public Material playerMaterial;

    // Текущий угол игрока в радианах (0..2*PI), понадобится для проверки столкновений
    public float CurrentAngleRad { get; private set; }

    void Start()
    {
        CreateTriangleMesh();
        CurrentAngleRad = Mathf.PI / 2f; // Старт сверху (90 градусов)
        UpdatePlayerTransform();
    }

    void Update()
    {
        float input = 0f;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
                input -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
                input += 1f;
        }

        if (Mathf.Abs(input) > 0.001f)
        {
            float speedRad = moveSpeedDeg * Mathf.Deg2Rad;
            CurrentAngleRad = NormalizeAngle(CurrentAngleRad - input * speedRad * Time.deltaTime);
        }
    }

    void LateUpdate()
    {
        UpdatePlayerTransform();
    }

    public void UpdatePlayerTransform()
    {
        float visualR = orbitRadius + GameEffects.CurrentPulseOffset;
        float x = Mathf.Cos(CurrentAngleRad) * visualR;
        float y = Mathf.Sin(CurrentAngleRad) * visualR;
        transform.localPosition = new Vector3(x, y, -0.05f);
        transform.localRotation = Quaternion.Euler(0f, 0f, CurrentAngleRad * Mathf.Rad2Deg);
    }

    void CreateTriangleMesh()
    {
        MeshFilter mf = gameObject.AddComponent<MeshFilter>();
        MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
        mr.material = playerMaterial;

        Mesh mesh = new Mesh();
        // Вершины по часовой стрелке (нормаль в сторону -Z, к камере)
        float halfBase = triangleSize * 0.8660254f; // sin(120°) = √3 / 2

        Vector3[] vertices = new Vector3[]
        {
            new Vector3(triangleSize, 0f, 0f),                  // Нос (0°, смотрит наружу)
            new Vector3(-triangleSize * 0.5f, -halfBase, 0f),   // Нижний задний угол (-120°)
            new Vector3(-triangleSize * 0.5f,  halfBase, 0f)    // Верхний задний угол (+120°)
        };

        int[] triangles = new int[] { 0, 1, 2 };

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mf.mesh = mesh;
    }

    // Приводит любой угол к диапазону [0, 2*PI)
    public static float NormalizeAngle(float angle)
    {
        float twoPi = 2f * Mathf.PI;
        angle %= twoPi;
        if (angle < 0f) angle += twoPi;
        return angle;
    }

    public void SetAngle(float newAngleRad)
    {
        CurrentAngleRad = NormalizeAngle(newAngleRad);
        UpdatePlayerTransform();
    }
}