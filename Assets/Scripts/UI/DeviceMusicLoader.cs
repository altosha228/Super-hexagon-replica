using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

public static class DeviceMusicLoader
{
    public static string CustomMusicFolder
    {
        get
        {
#if UNITY_EDITOR
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "CustomMusic"));
#else
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "CustomMusic"));
#endif
        }
    }

    public static void EnsureFolderExists()
    {
        if (!Directory.Exists(CustomMusicFolder))
            Directory.CreateDirectory(CustomMusicFolder);
    }

    public static bool IsSupportedAudioFile(string path)
    {
        return !string.IsNullOrEmpty(path) && GetAudioType(path) != AudioType.UNKNOWN;
    }

    public static List<string> GetFilesInCustomFolder()
    {
        EnsureFolderExists();
        var result = new List<string>();
        string[] exts = { "*.mp3", "*.wav", "*.ogg" };

        for (int i = 0; i < exts.Length; i++)
            result.AddRange(Directory.GetFiles(CustomMusicFolder, exts[i]));

        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    public static IEnumerator LoadAudioClip(string filePath, Action<AudioClip> onLoaded, Action<string> onError = null)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            onError?.Invoke($"Файл не найден: {filePath}");
            yield break;
        }

        AudioType type = GetAudioType(filePath);
        if (type == AudioType.UNKNOWN)
        {
            onError?.Invoke($"Неподдерживаемый формат: {Path.GetExtension(filePath)}");
            yield break;
        }

        string url = new Uri(filePath).AbsoluteUri;
        using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, type))
        {
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke($"Ошибка загрузки: {req.error}");
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
            if (clip == null)
            {
                onError?.Invoke("Не удалось декодировать аудиофайл.");
                yield break;
            }

            clip.name = Path.GetFileNameWithoutExtension(filePath);
            onLoaded?.Invoke(clip);
        }
    }

    static AudioType GetAudioType(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".mp3": return AudioType.MPEG;
            case ".wav": return AudioType.WAV;
            case ".ogg": return AudioType.OGGVORBIS;
            default: return AudioType.UNKNOWN;
        }
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public string lpstrFilter;
        public string lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public IntPtr lpstrFile;
        public int nMaxFile;
        public string lpstrFileTitle;
        public int nMaxFileTitle;
        public string lpstrInitialDir;
        public string lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public string lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public string lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("comdlg32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool GetOpenFileNameW(ref OpenFileName ofn);

    private const int OFN_PATHMUSTEXIST = 0x00000800;
    private const int OFN_FILEMUSTEXIST = 0x00001000;
    private const int OFN_NOCHANGEDIR = 0x00000008;

    public static string OpenWindowsAudioFileDialog()
    {
        EnsureFolderExists();
        const int maxChars = 1024;
        IntPtr fileBuffer = Marshal.AllocHGlobal(maxChars * 2);
        try
        {
            for (int i = 0; i < maxChars * 2; i++)
                Marshal.WriteByte(fileBuffer, i, 0);

            var ofn = new OpenFileName
            {
                lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                hwndOwner = IntPtr.Zero,
                lpstrFilter = "Audio Files (*.mp3;*.wav;*.ogg)\0*.mp3;*.wav;*.ogg\0All Files (*.*)\0*.*\0\0",
                nFilterIndex = 1,
                lpstrFile = fileBuffer,
                nMaxFile = maxChars,
                lpstrInitialDir = CustomMusicFolder,
                lpstrTitle = "Выберите аудиофайл (.mp3, .wav, .ogg)",
                Flags = OFN_PATHMUSTEXIST | OFN_FILEMUSTEXIST | OFN_NOCHANGEDIR
            };

            if (GetOpenFileNameW(ref ofn))
                return Marshal.PtrToStringUni(fileBuffer);
        }
        finally
        {
            Marshal.FreeHGlobal(fileBuffer);
        }

        return null;
    }
#else
    public static string OpenWindowsAudioFileDialog()
    {
        return null;
    }
#endif
}