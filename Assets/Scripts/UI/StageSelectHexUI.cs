using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class StageSelectHexUI : MaskableGraphic
{
    [Header("Геометрия шестиугольника")]
    public float outerRadius = 190f;
    public float thickness = 14f;
    [Range(0f, 1f)] public float innerFillMult = 0.18f;
    [Tooltip("Больше не используется: заливка ядра = акцент * innerFillMult")]
    public Color innerFillColor = new Color(0.05f, 0.14f, 0.04f, 1f);

    [Header("Фоновые сектора от ядра")]
    public bool drawSectors = true;
    public float sectorRadius = 2000f;
    [Range(0f, 1f)] public float sectorDarkMult = 0.20f;
    [Range(0f, 1f)] public float sectorLightMult = 0.29f;

    [Header("Наклон и поворот на грань")]
    [Tooltip("Наклон плоскости ядра и секторов по оси X (градусы)")]
    public float tiltX = 41.4f;
    public float faceAngle = 60f;
    [Tooltip("Постоянная скорость поворота (градусов в секунду)")]
    public float rotateSpeedDegPerSec = 360f;
    public bool clockwiseOnNext = true;

    [Header("Упругий отскок / skew после остановки")]
    [Tooltip("Амплитуда перелёта по углу Z в сторону поворота (градусы)")]
    public float overshootAngle = 8f;
    [Tooltip("Лёгкий инерционный skew (наклон по Y в градусах, 0 = выключено)")]
    public float overshootSkewY = 6f;
    [Tooltip("Частота упругих колебаний (Гц)")]
    public float overshootFreq = 14f;
    [Tooltip("Скорость затухания колебаний (больше = быстрее успокаивается)")]
    public float overshootDamping = 10f;

    [Header("Плавный цвет")]
    public float colorLerpSpeed = 10f;
    [Tooltip("Шейдер UI/ThemeTintDither (цвет во float + дизеринг против ступенек). Пусто = искать по имени")]
    public Shader ditherShader;
    [Range(0f, 2f)] public float ditherStrength = 1f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int DitherId = Shader.PropertyToID("_Dither");

    private float currentAngle;
    private float targetAngle;
    private float appliedAngle = float.NaN;
    private float appliedYaw = float.NaN;

    private bool isRotating;
    private Action onRotateComplete;
    private float lastStepSign = -1f;

    // Параметры затухающей пружины после остановки
    private float bounceTimer = -1f;
    private float bounceSign = 1f;

    private Color curAccent = Color.white;
    private Color targetAccent = Color.white;
    private Material _mat;

    protected override void Awake()
    {
        base.Awake();
        curAccent = targetAccent = color;
        CreateMaterial();
        ApplyRotation(force: true);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_mat != null)
        {
            if (Application.isPlaying) Destroy(_mat);
            else DestroyImmediate(_mat);
        }
    }

    void CreateMaterial()
    {
        Shader sh = ditherShader != null ? ditherShader : Shader.Find("UI/ThemeTintDither");
        if (sh == null || !sh.isSupported)
        {
            Debug.LogWarning("StageSelectHexUI: шейдер UI/ThemeTintDither не найден, цвета красятся по-старому (возможны ступеньки).");
            return;
        }

        _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        material = _mat;
        PushMaterial();
        SetVerticesDirty();
    }

    void PushMaterial()
    {
        if (_mat == null) return;
        _mat.SetColor(ColorId, new Color(curAccent.r, curAccent.g, curAccent.b, 1f));
        _mat.SetFloat(DitherId, ditherStrength);
    }

    static bool Near(Color a, Color b)
    {
        return ((Vector4)(a - b)).sqrMagnitude <= 1e-9f;
    }

    void Update()
    {
        // 1. Линейный поворот с постоянной скоростью
        if (isRotating)
        {
            currentAngle = Mathf.MoveTowards(currentAngle, targetAngle, rotateSpeedDegPerSec * Time.deltaTime);

            if (Mathf.Approximately(currentAngle, targetAngle))
            {
                currentAngle = targetAngle;
                isRotating = false;

                // Запускаем упругий отскок/skew в сторону поворота
                bounceTimer = 0f;
                bounceSign = lastStepSign;

                // Резкое переключение текста и цветов в LevelManager
                var cb = onRotateComplete;
                onRotateComplete = null;
                cb?.Invoke();
            }
        }

        // 2. Расчёт затухающего упругого колебания после остановки
        float extraZ = 0f;
        float extraY = 0f;
        if (bounceTimer >= 0f)
        {
            bounceTimer += Time.deltaTime;
            float decay = Mathf.Exp(-overshootDamping * bounceTimer);
            float wave = Mathf.Sin(bounceTimer * overshootFreq * Mathf.PI * 2f) * decay;

            extraZ = bounceSign * overshootAngle * wave;
            extraY = -bounceSign * overshootSkewY * wave;

            if (decay < 0.005f)
            {
                bounceTimer = -1f;
                extraZ = 0f;
                extraY = 0f;
            }
        }

        ApplyRotation(force: false, extraZ: extraZ, extraY: extraY);

        if (!Near(curAccent, targetAccent))
        {
            float k = 1f - Mathf.Exp(-colorLerpSpeed * Time.deltaTime);
            curAccent = Color.Lerp(curAccent, targetAccent, k);

            if (_mat != null) PushMaterial();
            else SetVerticesDirty();
        }
    }

    void ApplyRotation(bool force, float extraZ = 0f, float extraY = 0f)
    {
        float finalZ = currentAngle + extraZ;
        if (!force && Mathf.Approximately(appliedAngle, finalZ) && Mathf.Approximately(appliedYaw, extraY))
            return;

        appliedAngle = finalZ;
        appliedYaw = extraY;
        rectTransform.localRotation = Quaternion.Euler(tiltX, extraY, finalZ);
    }

    public void StepRotate(int direction, Action onComplete = null)
    {
        if (direction == 0) return;

        int step = direction > 0 ? 1 : -1;
        float sign = clockwiseOnNext ? -1f : 1f;
        lastStepSign = sign * step;

        targetAngle += lastStepSign * faceAngle;
        onRotateComplete = onComplete;
        isRotating = true;

        // Сбрасываем старый отскок, если нажали следующую стрелку раньше окончания
        bounceTimer = -1f;
    }

    public void SetSectorMultipliers(float darkMult, float lightMult, float innerMult)
    {
        float d = Mathf.Clamp01(darkMult);
        float l = Mathf.Clamp01(lightMult);
        float inner = Mathf.Clamp01(innerMult);

        if (Mathf.Approximately(sectorDarkMult, d) &&
            Mathf.Approximately(sectorLightMult, l) &&
            Mathf.Approximately(innerFillMult, inner))
            return;

        sectorDarkMult = d;
        sectorLightMult = l;
        innerFillMult = inner;
        SetVerticesDirty();
    }

    public void SetTargetColor(Color fgColor, bool instant = false, bool dither = false)
    {
        targetAccent = fgColor;

        if (instant)
        {
            bool changed = !Near(curAccent, targetAccent);
            curAccent = targetAccent;

            if (_mat != null) PushMaterial();
            else if (changed) SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float rOut = Mathf.Max(1f, outerRadius);
        float rIn = Mathf.Clamp(rOut - thickness, 0f, rOut - 1f);

        bool tint = _mat != null;
        Color acc = Application.isPlaying ? curAccent : color;

        Color Shade(float m, float a = 1f) =>
            tint ? new Color(m, m, m, a) : new Color(acc.r * m, acc.g * m, acc.b * m, a);

        UIVertex v = UIVertex.simpleVert;
        v.uv0 = tint ? new Vector4(1f, 0f, 0f, 0f) : Vector4.zero;

        // 1. Фоновые сектора от граней ядра за пределы экрана
        if (drawSectors)
        {
            float rSec = Mathf.Max(rOut + 10f, sectorRadius);
            for (int i = 0; i < 6; i++)
            {
                float a1 = (i * 60f) * Mathf.Deg2Rad;
                float a2 = ((i + 1) * 60f) * Mathf.Deg2Rad;

                v.color = (i % 2 == 0) ? Shade(sectorDarkMult) : Shade(sectorLightMult);
                int idx = vh.currentVertCount;
                v.position = new Vector2(Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut); vh.AddVert(v);
                v.position = new Vector2(Mathf.Cos(a1) * rSec, Mathf.Sin(a1) * rSec); vh.AddVert(v);
                v.position = new Vector2(Mathf.Cos(a2) * rSec, Mathf.Sin(a2) * rSec); vh.AddVert(v);
                v.position = new Vector2(Mathf.Cos(a2) * rOut, Mathf.Sin(a2) * rOut); vh.AddVert(v);

                vh.AddTriangle(idx, idx + 1, idx + 2);
                vh.AddTriangle(idx, idx + 2, idx + 3);
            }
        }

        // 2. Внутренняя заливка ядра
        v.color = Shade(innerFillMult);
        int centerIdx = vh.currentVertCount;
        v.position = Vector2.zero;
        vh.AddVert(v);

        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f) * Mathf.Deg2Rad;
            v.position = new Vector2(Mathf.Cos(a) * rIn, Mathf.Sin(a) * rIn);
            vh.AddVert(v);
        }

        for (int i = 0; i < 6; i++)
            vh.AddTriangle(centerIdx, centerIdx + 1 + i, centerIdx + 1 + ((i + 1) % 6));

        // 3. Внешняя рамка ядра (6 граней)
        v.color = Shade(1f, color.a);
        for (int i = 0; i < 6; i++)
        {
            float a1 = (i * 60f) * Mathf.Deg2Rad;
            float a2 = ((i + 1) * 60f) * Mathf.Deg2Rad;

            int idx = vh.currentVertCount;
            v.position = new Vector2(Mathf.Cos(a1) * rIn, Mathf.Sin(a1) * rIn); vh.AddVert(v);
            v.position = new Vector2(Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut); vh.AddVert(v);
            v.position = new Vector2(Mathf.Cos(a2) * rOut, Mathf.Sin(a2) * rOut); vh.AddVert(v);
            v.position = new Vector2(Mathf.Cos(a2) * rIn, Mathf.Sin(a2) * rIn); vh.AddVert(v);

            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }
}