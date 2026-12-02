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

        // Поддержка и новой Input System (по умолчанию в Unity 6), и классических клавиш
        if (Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.isPressed || Keyboard.current.aKey.isPressed)
                input += 1f; // Против часовой стрелки
            if (Keyboard.current.rightArrowKey.isPressed || Keyboard.current.dKey.isPressed)
                input -= 1f; // По часовой стрелке
        }

        if (input != 0f)
        {
            float deltaRad = input * moveSpeedDeg * Mathf.Deg2Rad * Time.deltaTime;
            CurrentAngleRad = NormalizeAngle(CurrentAngleRad + deltaRad);
            UpdatePlayerTransform();
        }
    }

    void UpdatePlayerTransform()
    {
        float x = Mathf.Cos(CurrentAngleRad) * orbitRadius;
        float y = Mathf.Sin(CurrentAngleRad) * orbitRadius;
        transform.localPosition = new Vector3(x, y, -0.05f); // Чуть ближе к камере, чем стены

        // Поворачиваем остриём наружу от центра
        float angleDeg = CurrentAngleRad * Mathf.Rad2Deg;
        transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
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
}