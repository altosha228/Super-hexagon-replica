using UnityEngine;
using UnityEngine.UI;

public class AndroidSliderScaler : MonoBehaviour
{
    [Tooltip("Во сколько раз увеличить ширину и высоту ползунка на Android")]
    public float handleScale = 1.6f;

    [Tooltip("Во сколько раз увеличить толщину полосы (опционально, 1 = не менять)")]
    public float trackHeightMult = 1.3f;

    void Awake()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Apply();
#endif
    }

    public void Apply()
    {
        Slider[] sliders = GetComponentsInChildren<Slider>(true);
        foreach (Slider slider in sliders)
        {
            if (slider.handleRect != null)
            {
                Vector2 size = slider.handleRect.sizeDelta;
                slider.handleRect.sizeDelta = new Vector2(size.x * handleScale, size.y * handleScale);
            }

            if (trackHeightMult > 1f)
            {
                RectTransform rt = slider.GetComponent<RectTransform>();
                if (rt != null)
                {
                    Vector2 size = rt.sizeDelta;
                    rt.sizeDelta = new Vector2(size.x, size.y * trackHeightMult);
                }
            }
        }
    }
}