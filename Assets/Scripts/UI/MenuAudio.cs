using UnityEngine;

// Один общий AudioSource для всех звуков меню.
// Использование: MenuAudio.Play(clip); или MenuAudio.Play(clip, 0.7f);
public static class MenuAudio
{
    static AudioSource _src;

    static AudioSource Src
    {
        get
        {
            if (_src == null) // (Unity-null: сработает и если объект был уничтожен)
            {
                var go = new GameObject("MenuAudio");
                Object.DontDestroyOnLoad(go);
                _src = go.AddComponent<AudioSource>();
                _src.playOnAwake = false;
                _src.loop = false;
                _src.spatialBlend = 0f; // 2D: громкость не зависит от позиции
            }
            return _src;
        }
    }

    public static void Play(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        Src.PlayOneShot(clip, volume);
    }
}