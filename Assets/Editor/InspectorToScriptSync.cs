using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class InspectorToScriptSync
{
    [MenuItem("CONTEXT/MonoBehaviour/Записать значения в .cs скрипт")]
    private static void WriteValuesToScript(MenuCommand command)
    {
        MonoBehaviour target = command.context as MonoBehaviour;
        if (target == null) return;

        MonoScript monoScript = MonoScript.FromMonoBehaviour(target);
        if (monoScript == null)
        {
            Debug.LogWarning("Не удалось найти .cs файл для этого компонента.");
            return;
        }

        string assetPath = AssetDatabase.GetAssetPath(monoScript);
        if (string.IsNullOrEmpty(assetPath) || !assetPath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogWarning($"Скрипт находится вне Assets или не является .cs файлом: {assetPath}");
            return;
        }

        string fullPath = Path.GetFullPath(assetPath);
        string code = File.ReadAllText(fullPath);
        int updatedCount = 0;

        Type type = target.GetType();
        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        foreach (FieldInfo field in type.GetFields(flags))
        {
            if (field.IsStatic || field.IsInitOnly) continue;
            if (field.GetCustomAttribute<HideInInspector>() != null) continue;
            if (field.IsPrivate && field.GetCustomAttribute<SerializeField>() == null) continue;

            object rawValue = field.GetValue(target);
            if (!TryFormatCSharpLiteral(field.FieldType, rawValue, out string literal, out string typePattern))
                continue;

            string pattern =
                $@"(?m)^([ \t]*(?:\[[^\]]+\][ \t]*\r?\n[ \t]*)*(?:public|private|protected|internal)\s+(?:{typePattern})\s+{Regex.Escape(field.Name)}\b)\s*(?:=[^;]*)?;";

            string newCode = Regex.Replace(code, pattern, m => $"{m.Groups[1].Value} = {literal};", RegexOptions.None);
            if (newCode != code)
            {
                code = newCode;
                updatedCount++;
            }
        }

        if (updatedCount > 0)
        {
            File.WriteAllText(fullPath, code);
            AssetDatabase.ImportAsset(assetPath);
            Debug.Log($"[{type.Name}] Обновлено полей в {assetPath}: {updatedCount}");
        }
        else
        {
            Debug.Log($"[{type.Name}] Изменений для записи в {assetPath} не найдено.");
        }
    }

    private static bool TryFormatCSharpLiteral(Type fieldType, object value, out string literal, out string typePattern)
    {
        CultureInfo inv = CultureInfo.InvariantCulture;

        if (fieldType == typeof(float))
        {
            float v = (float)value;
            literal = v.ToString("0.######", inv) + "f";
            typePattern = @"float|Single";
            return true;
        }

        if (fieldType == typeof(int))
        {
            literal = ((int)value).ToString(inv);
            typePattern = @"int|Int32";
            return true;
        }

        if (fieldType == typeof(bool))
        {
            literal = (bool)value ? "true" : "false";
            typePattern = @"bool|Boolean";
            return true;
        }

        if (fieldType == typeof(string))
        {
            string s = (value as string) ?? string.Empty;
            s = s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
            literal = $"\"{s}\"";
            typePattern = @"string|String";
            return true;
        }

        if (fieldType.IsEnum)
        {
            literal = $"{fieldType.Name}.{value}";
            typePattern = Regex.Escape(fieldType.Name);
            return true;
        }

        if (fieldType == typeof(Color))
        {
            Color c = (Color)value;
            literal = string.Format(inv, "new Color({0:0.###}f, {1:0.###}f, {2:0.###}f, {3:0.###}f)", c.r, c.g, c.b, c.a);
            typePattern = @"Color";
            return true;
        }

        if (fieldType == typeof(Vector2))
        {
            Vector2 v = (Vector2)value;
            literal = string.Format(inv, "new Vector2({0:0.###}f, {1:0.###}f)", v.x, v.y);
            typePattern = @"Vector2";
            return true;
        }

        if (fieldType == typeof(Vector3))
        {
            Vector3 v = (Vector3)value;
            literal = string.Format(inv, "new Vector3({0:0.###}f, {1:0.###}f, {2:0.###}f)", v.x, v.y, v.z);
            typePattern = @"Vector3";
            return true;
        }

        literal = null;
        typePattern = null;
        return false;
    }
}