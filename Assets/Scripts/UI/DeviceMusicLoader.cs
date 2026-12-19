using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

public static class DeviceMusicLoader
{
    /// <summary>Текст последней ошибки (можно показать пользователю в UI).</summary>
    public static string LastError { get; private set; }

    public static string CustomMusicFolder
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Path.Combine(Application.persistentDataPath, "CustomMusic");
#else
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "CustomMusic"));
#endif
        }
    }

    public static void EnsureFolderExists()
    {
        try
        {
            if (!Directory.Exists(CustomMusicFolder))
                Directory.CreateDirectory(CustomMusicFolder);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[DeviceMusicLoader] Не удалось создать папку {CustomMusicFolder}: {e.Message}");
        }
    }

    public static bool IsSupportedAudioFile(string path)
    {
        return !string.IsNullOrEmpty(path) && DetectAudioType(path) != AudioType.UNKNOWN;
    }

    public static List<string> GetFilesInCustomFolder()
    {
        EnsureFolderExists();
        var result = new List<string>();
        string[] exts = { "*.mp3", "*.wav", "*.ogg" };

        try
        {
            for (int i = 0; i < exts.Length; i++)
                result.AddRange(Directory.GetFiles(CustomMusicFolder, exts[i]));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[DeviceMusicLoader] Ошибка чтения папки {CustomMusicFolder}: {e.Message}");
        }

        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    // onPicked всегда вызывается ровно один раз: путь к файлу в CustomMusic или null (отмена / ошибка, причина в LastError)
    public static void PickAudioFile(Action<string> onPicked)
    {
        LastError = null;

#if UNITY_ANDROID && !UNITY_EDITOR
        EnsureFolderExists();

        if (NativeFilePicker.IsFilePickerBusy())
        {
            Fail("Выбор файла уже открыт.", null);
            onPicked?.Invoke(null);
            return;
        }

        Debug.Log($"[DeviceMusicLoader] CheckPermission(read)={NativeFilePicker.CheckPermission(true)}, CheckPermission(full)={NativeFilePicker.CheckPermission(false)}");

        // Явно запрашиваем разрешение: иначе при отказе PickFile молча не вызывает колбэк
        NativeFilePicker.RequestPermissionAsync((permission) =>
        {
            Debug.Log($"[DeviceMusicLoader] Результат запроса разрешения: {permission}");

            if (permission != NativeFilePicker.Permission.Granted)
            {
                Fail($"Нет разрешения на доступ к файлам ({permission}). " +
                     "Проверьте Player Settings → Write Permission = External (SDCard) и разрешения приложения в настройках телефона.", null);
                onPicked?.Invoke(null);
                return;
            }

            // Без фильтра по MIME: часть устройств не знает нужных типов, и файлы в пикере становятся серыми.
            // Формат проверяем после выбора по содержимому файла.
            NativeFilePicker.PickFile((path) => HandlePickedPath(path, onPicked));
        }, true);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        string path = OpenWindowsAudioFileDialog();
        onPicked?.Invoke(path);
#else
        onPicked?.Invoke(null);
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static void HandlePickedPath(string path, Action<string> onPicked)
    {
        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("[DeviceMusicLoader] Выбор отменён (или файл не удалось получить).");
            onPicked?.Invoke(null);
            return;
        }

        Debug.Log($"[DeviceMusicLoader] Пикер вернул: {path}");

        if (!File.Exists(path))
        {
            Fail($"Пикер вернул путь, но файла нет: {path}", null);
            onPicked?.Invoke(null);
            return;
        }

        AudioType type = DetectAudioType(path);
        if (type == AudioType.UNKNOWN)
        {
            Fail("Неподдерживаемый формат (нужен .mp3, .wav или .ogg).", null);
            onPicked?.Invoke(null);
            return;
        }

        try
        {
            string destPath = Path.Combine(CustomMusicFolder, MakeSafeFileName(path, type));
            if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
                File.Copy(path, destPath, true);

            Debug.Log($"[DeviceMusicLoader] Файл скопирован: {destPath}");
            onPicked?.Invoke(destPath);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[DeviceMusicLoader] Ошибка копирования файла: {e.Message}");
            onPicked?.Invoke(path); // запасной вариант: работаем с файлом из кэша пикера
        }
    }
#endif

    public static IEnumerator LoadAudioClip(string filePath, Action<AudioClip> onLoaded, Action<string> onError = null)
    {
        LastError = null;

        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            Fail($"Файл не найден: {filePath}", onError);
            yield break;
        }

        AudioType type = DetectAudioType(filePath);
        if (type == AudioType.UNKNOWN)
        {
            Fail($"Неподдерживаемый формат: {Path.GetExtension(filePath)}", onError);
            yield break;
        }

        // Копируем во временный файл с простым именем (без юникода и пробелов):
        // UnityWebRequest с file:// и экзотическими путями на Android капризничает.
        string tmp = Path.Combine(Application.temporaryCachePath, "dml_" + Guid.NewGuid().ToString("N") + ExtensionFor(type));
        try
        {
            File.Copy(filePath, tmp, true);
        }
        catch (Exception e)
        {
            Fail($"Не удалось подготовить файл к загрузке: {e.Message}", onError);
            yield break;
        }

        AudioClip clip = null;
        string error = null;

        string url = new Uri(tmp).AbsoluteUri;
        using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, type))
        {
            req.timeout = 120;
            var dh = req.downloadHandler as DownloadHandlerAudioClip;
            if (dh != null)
            {
                dh.streamAudio = false;   // анализатору нужны полные данные (clip.GetData)
                dh.compressed = false;
            }

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                error = $"Ошибка загрузки: {req.error}";
            }
            else
            {
                clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null)
                    error = "Не удалось декодировать аудиофайл.";
                else if (clip.length <= 0.1f)
                    error = "Аудиофайл пустой или повреждён.";
            }
        }

        try { File.Delete(tmp); } catch { /* не страшно */ }

        if (error != null)
        {
            Fail(error, onError);
            yield break;
        }

        clip.name = Path.GetFileNameWithoutExtension(filePath);
        Debug.Log($"[DeviceMusicLoader] Загружено: {clip.name}, {clip.length:F1} c, {clip.channels} кан., {clip.frequency} Гц");
        onLoaded?.Invoke(clip);
    }

    static void Fail(string message, Action<string> onError)
    {
        LastError = message;
        Debug.LogWarning("[DeviceMusicLoader] " + message);
        onError?.Invoke(message);
    }

    // Тип по содержимому файла (расширение у файлов из пикера может быть пустым или неверным), запасной вариант по расширению
    static AudioType DetectAudioType(string path)
    {
        if (string.IsNullOrEmpty(path)) return AudioType.UNKNOWN;

        try
        {
            if (File.Exists(path))
            {
                var h = new byte[12];
                int n;
                using (var fs = File.OpenRead(path))
                    n = fs.Read(h, 0, h.Length);

                if (n >= 4 && h[0] == 'O' && h[1] == 'g' && h[2] == 'g' && h[3] == 'S')
                    return AudioType.OGGVORBIS;
                if (n >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' &&
                    h[8] == 'W' && h[9] == 'A' && h[10] == 'V' && h[11] == 'E')
                    return AudioType.WAV;
                if (n >= 3 && h[0] == 'I' && h[1] == 'D' && h[2] == '3')
                    return AudioType.MPEG;
                if (n >= 2 && h[0] == 0xFF && (h[1] & 0xE0) == 0xE0)
                    return AudioType.MPEG;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[DeviceMusicLoader] Не удалось прочитать заголовок файла: {e.Message}");
        }

        return GetAudioTypeByExtension(path);
    }

    static AudioType GetAudioTypeByExtension(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".mp3":
            case ".mpga":
            case ".mpeg":
                return AudioType.MPEG;
            case ".wav":
            case ".wave":
                return AudioType.WAV;
            case ".ogg":
            case ".oga":
                return AudioType.OGGVORBIS;
            default:
                return AudioType.UNKNOWN;
        }
    }

    static string ExtensionFor(AudioType type)
    {
        switch (type)
        {
            case AudioType.MPEG: return ".mp3";
            case AudioType.WAV: return ".wav";
            case AudioType.OGGVORBIS: return ".ogg";
            default: return ".bin";
        }
    }

    // Имя файла для CustomMusic: исходное название (с японскими символами и т.п.), но без запрещённых символов и с верным расширением
    static string MakeSafeFileName(string sourcePath, AudioType type)
    {
        string name = Path.GetFileNameWithoutExtension(sourcePath);
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        name = name.Trim();
        if (string.IsNullOrEmpty(name))
            name = "track_" + DateTime.Now.Ticks;

        return name + ExtensionFor(type);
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