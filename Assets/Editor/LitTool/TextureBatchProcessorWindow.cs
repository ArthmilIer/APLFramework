using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace APLFramework.Common.ZEditor
{
    public sealed class TextureBatchProcessorWindow : EditorWindow
    {
        private static readonly int[] SupportedMaxSizes = { 32, 64, 128, 256, 512, 1024, 2048 };

        private enum TextureTypeMode
        {
            KeepCurrent,
            Default,
            Sprite,
        }

        private enum MaxSizeMode
        {
            KeepCurrent,
            Fixed,
            FitSourcePowerOfTwo,
        }

        private enum TextureFormatOption
        {
            Automatic,
            RGB24,
            RGBA32,
            DXT1,
            DXT5,
            ETC2_RGB4,
            ETC2_RGBA8,
            ASTC_6x6,
            ASTC_4x4,
        }

        [Serializable]
        private sealed class PlatformRule
        {
            public bool Enabled;
            public string PlatformName;
            public string Label;
            public MaxSizeMode MaxSizeMode = MaxSizeMode.FitSourcePowerOfTwo;
            public int FixedMaxSize = 2048;
            public TextureImporterCompression Compression = TextureImporterCompression.Compressed;
            public bool UseCrunchCompression;
            public int CompressionQuality = 50;
            public TextureFormatOption Format = TextureFormatOption.Automatic;

            public PlatformRule(string platformName, string label, bool enabled)
            {
                PlatformName = platformName;
                Label = label;
                Enabled = enabled;
            }
        }

        private TextureTypeMode _textureTypeMode = TextureTypeMode.KeepCurrent;
        private bool _mipmapEnabled;
        private bool _isReadable;
        private bool _sRgbTexture = true;
        private bool _alphaIsTransparency = true;

        private PlatformRule _defaultRule = new PlatformRule("DefaultTexturePlatform", "Default", true);
        private PlatformRule _androidRule = new PlatformRule("Android", "Android Override", true)
        {
            Compression = TextureImporterCompression.Compressed,
            Format = TextureFormatOption.ASTC_6x6,
        };

        private PlatformRule _iphoneRule = new PlatformRule("iPhone", "iPhone Override", true)
        {
            Compression = TextureImporterCompression.Compressed,
            Format = TextureFormatOption.ASTC_6x6,
        };

        [MenuItem("Tools/Texture Batch Processor")]
        private static void OpenWindow()
        {
            TextureBatchProcessorWindow window = GetWindow<TextureBatchProcessorWindow>("Texture Batch Processor");
            window.minSize = new Vector2(420f, 520f);
        }

        [MenuItem("Assets/Texture Tools/Open Batch Processor", false, 2100)]
        private static void OpenWindowFromAssets()
        {
            OpenWindow();
        }

        [MenuItem("Assets/Texture Tools/Open Batch Processor", true)]
        private static bool ValidateOpenWindowFromAssets()
        {
            return GetSelectedTexturePaths().Count > 0;
        }

        private void OnGUI()
        {
            List<string> selectedTexturePaths = GetSelectedTexturePaths();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Batch Process Selected Textures", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("支持直接选择图片资源，或选择文件夹后递归处理其中所有 Texture2D。", MessageType.Info);
            EditorGUILayout.LabelField("Current Selection", selectedTexturePaths.Count.ToString());

            EditorGUILayout.Space();
            DrawGeneralSettings();

            EditorGUILayout.Space();
            DrawPlatformRule(_defaultRule, false);
            EditorGUILayout.Space();
            DrawPlatformRule(_androidRule, true);
            EditorGUILayout.Space();
            DrawPlatformRule(_iphoneRule, true);

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(selectedTexturePaths.Count == 0))
            {
                if (GUILayout.Button($"Apply To {selectedTexturePaths.Count} Selected Texture(s)", GUILayout.Height(32f)))
                {
                    ProcessSelection(selectedTexturePaths);
                }
            }
        }

        private void DrawGeneralSettings()
        {
            EditorGUILayout.LabelField("General Settings", EditorStyles.boldLabel);
            _textureTypeMode = (TextureTypeMode)EditorGUILayout.EnumPopup("Texture Type", _textureTypeMode);
            _mipmapEnabled = EditorGUILayout.Toggle("Mip Map", _mipmapEnabled);
            _isReadable = EditorGUILayout.Toggle("Read/Write", _isReadable);
            _sRgbTexture = EditorGUILayout.Toggle("sRGB", _sRgbTexture);
            _alphaIsTransparency = EditorGUILayout.Toggle("Alpha Is Transparency", _alphaIsTransparency);
        }

        private void DrawPlatformRule(PlatformRule rule, bool allowDisable)
        {
            EditorGUILayout.BeginVertical("box");
            if (allowDisable)
            {
                rule.Enabled = EditorGUILayout.ToggleLeft(rule.Label, rule.Enabled, EditorStyles.boldLabel);
            }
            else
            {
                EditorGUILayout.LabelField(rule.Label, EditorStyles.boldLabel);
            }

            using (new EditorGUI.DisabledScope(allowDisable && rule.Enabled == false))
            {
                rule.MaxSizeMode = (MaxSizeMode)EditorGUILayout.EnumPopup("Max Size", rule.MaxSizeMode);
                if (rule.MaxSizeMode == MaxSizeMode.Fixed)
                {
                    rule.FixedMaxSize = EditorGUILayout.IntPopup(
                        "Fixed Value",
                        rule.FixedMaxSize,
                        new[] { "256", "512", "1024", "2048" },
                        new[] { 256, 512, 1024, 2048 });
                }

                rule.Compression = (TextureImporterCompression)EditorGUILayout.EnumPopup("Compression", rule.Compression);
                rule.UseCrunchCompression = EditorGUILayout.Toggle("Crunch", rule.UseCrunchCompression);
                rule.CompressionQuality = EditorGUILayout.IntSlider("Quality", rule.CompressionQuality, 0, 100);
                rule.Format = (TextureFormatOption)EditorGUILayout.EnumPopup("Format", rule.Format);
            }
            EditorGUILayout.EndVertical();
        }

        private void ProcessSelection(List<string> texturePaths)
        {
            if (texturePaths.Count == 0)
            {
                EditorUtility.DisplayDialog("Texture Batch Processor", "当前没有可处理的图片资源。", "OK");
                return;
            }

            int updatedCount = 0;
            int skippedCount = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < texturePaths.Count; i++)
                {
                    string assetPath = texturePaths[i];
                    EditorUtility.DisplayProgressBar("Texture Batch Processor", assetPath, (i + 1f) / texturePaths.Count);

                    TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer == null)
                    {
                        skippedCount++;
                        continue;
                    }

                    bool changed = false;
                    changed |= ApplyGeneralSettings(importer);
                    changed |= ApplyPlatformRule(importer, _defaultRule, false);
                    changed |= ApplyPlatformRule(importer, _androidRule, true);
                    changed |= ApplyPlatformRule(importer, _iphoneRule, true);

                    if (changed)
                    {
                        AssetDatabase.WriteImportSettingsIfDirty(assetPath);
                        updatedCount++;
                    }
                    else
                    {
                        skippedCount++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }

            EditorUtility.DisplayDialog(
                "Texture Batch Processor",
                $"处理完成。\n已更新: {updatedCount}\n未变化或跳过: {skippedCount}",
                "OK");
        }

        private bool ApplyGeneralSettings(TextureImporter importer)
        {
            bool changed = false;

            switch (_textureTypeMode)
            {
                case TextureTypeMode.Default:
                    changed |= SetImporterValue(importer.textureType, TextureImporterType.Default, value => importer.textureType = value);
                    break;

                case TextureTypeMode.Sprite:
                    changed |= SetImporterValue(importer.textureType, TextureImporterType.Sprite, value => importer.textureType = value);
                    if (importer.spriteImportMode != SpriteImportMode.Single)
                    {
                        importer.spriteImportMode = SpriteImportMode.Single;
                        changed = true;
                    }
                    break;
            }

            changed |= SetImporterValue(importer.mipmapEnabled, _mipmapEnabled, value => importer.mipmapEnabled = value);
            changed |= SetImporterValue(importer.isReadable, _isReadable, value => importer.isReadable = value);
            changed |= SetImporterValue(importer.sRGBTexture, _sRgbTexture, value => importer.sRGBTexture = value);
            changed |= SetImporterValue(importer.alphaIsTransparency, _alphaIsTransparency, value => importer.alphaIsTransparency = value);

            return changed;
        }

        private bool ApplyPlatformRule(TextureImporter importer, PlatformRule rule, bool isOverride)
        {
            TextureImporterPlatformSettings settings = isOverride
                ? importer.GetPlatformTextureSettings(rule.PlatformName)
                : importer.GetDefaultPlatformTextureSettings();

            bool changed = false;
            if (isOverride)
            {
                if (settings.overridden != rule.Enabled)
                {
                    settings.overridden = rule.Enabled;
                    changed = true;
                }

                if (rule.Enabled == false)
                {
                    importer.SetPlatformTextureSettings(settings);
                    return changed;
                }
            }

            int resolvedMaxSize = ResolveMaxSize(importer, settings.maxTextureSize, rule);
            if (settings.maxTextureSize != resolvedMaxSize)
            {
                settings.maxTextureSize = resolvedMaxSize;
                changed = true;
            }

            if (settings.textureCompression != rule.Compression)
            {
                settings.textureCompression = rule.Compression;
                changed = true;
            }

            if (settings.crunchedCompression != rule.UseCrunchCompression)
            {
                settings.crunchedCompression = rule.UseCrunchCompression;
                changed = true;
            }

            if (settings.compressionQuality != rule.CompressionQuality)
            {
                settings.compressionQuality = rule.CompressionQuality;
                changed = true;
            }

            TextureImporterFormat format = MapFormat(rule.Format);
            if (settings.format != format)
            {
                settings.format = format;
                changed = true;
            }

            if (changed)
            {
                importer.SetPlatformTextureSettings(settings);
            }

            return changed;
        }

        private static int ResolveMaxSize(TextureImporter importer, int currentValue, PlatformRule rule)
        {
            switch (rule.MaxSizeMode)
            {
                case MaxSizeMode.Fixed:
                    return ClampToSupportedMaxSize(rule.FixedMaxSize);

                case MaxSizeMode.FitSourcePowerOfTwo:
                    importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                    int sourceSize = Mathf.Max(width, height);
                    return ResolveNearestSupportedMaxSize(sourceSize);

                default:
                    return currentValue;
            }
        }

        private static int ClampToSupportedMaxSize(int value)
        {
            if (value <= SupportedMaxSizes[0])
            {
                return SupportedMaxSizes[0];
            }

            if (value >= SupportedMaxSizes[SupportedMaxSizes.Length - 1])
            {
                return SupportedMaxSizes[SupportedMaxSizes.Length - 1];
            }

            for (int i = 0; i < SupportedMaxSizes.Length; i++)
            {
                if (SupportedMaxSizes[i] >= value)
                {
                    return SupportedMaxSizes[i];
                }
            }

            return SupportedMaxSizes[SupportedMaxSizes.Length - 1];
        }

        private static int ResolveNearestSupportedMaxSize(int sourceSize)
        {
            int clampedSource = Mathf.Clamp(sourceSize, SupportedMaxSizes[0], SupportedMaxSizes[SupportedMaxSizes.Length - 1]);
            int bestSize = SupportedMaxSizes[0];
            int bestDelta = Mathf.Abs(clampedSource - bestSize);

            for (int i = 1; i < SupportedMaxSizes.Length; i++)
            {
                int candidate = SupportedMaxSizes[i];
                int delta = Mathf.Abs(clampedSource - candidate);
                if (delta < bestDelta || (delta == bestDelta && candidate > bestSize))
                {
                    bestSize = candidate;
                    bestDelta = delta;
                }
            }

            return bestSize;
        }

        private static TextureImporterFormat MapFormat(TextureFormatOption option)
        {
            switch (option)
            {
                case TextureFormatOption.RGB24:
                    return TextureImporterFormat.RGB24;

                case TextureFormatOption.RGBA32:
                    return TextureImporterFormat.RGBA32;

                case TextureFormatOption.DXT1:
                    return TextureImporterFormat.DXT1;

                case TextureFormatOption.DXT5:
                    return TextureImporterFormat.DXT5;

                case TextureFormatOption.ETC2_RGB4:
                    return TextureImporterFormat.ETC2_RGB4;

                case TextureFormatOption.ETC2_RGBA8:
                    return TextureImporterFormat.ETC2_RGBA8;

                case TextureFormatOption.ASTC_6x6:
                    return TextureImporterFormat.ASTC_6x6;

                case TextureFormatOption.ASTC_4x4:
                    return TextureImporterFormat.ASTC_4x4;

                default:
                    return TextureImporterFormat.Automatic;
            }
        }

        private static List<string> GetSelectedTexturePaths()
        {
            HashSet<string> uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            UnityEngine.Object[] selectedAssets = Selection.GetFiltered(typeof(UnityEngine.Object), SelectionMode.Assets);

            for (int i = 0; i < selectedAssets.Length; i++)
            {
                string assetPath = AssetDatabase.GetAssetPath(selectedAssets[i]);
                if (string.IsNullOrEmpty(assetPath))
                {
                    continue;
                }

                if (AssetDatabase.IsValidFolder(assetPath))
                {
                    string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { assetPath });
                    for (int j = 0; j < guids.Length; j++)
                    {
                        string nestedPath = AssetDatabase.GUIDToAssetPath(guids[j]);
                        if (IsTextureAsset(nestedPath))
                        {
                            uniquePaths.Add(nestedPath);
                        }
                    }

                    continue;
                }

                if (IsTextureAsset(assetPath))
                {
                    uniquePaths.Add(assetPath);
                }
            }

            List<string> results = new List<string>(uniquePaths);
            results.Sort(StringComparer.OrdinalIgnoreCase);
            return results;
        }

        private static bool IsTextureAsset(string assetPath)
        {
            return AssetImporter.GetAtPath(assetPath) is TextureImporter;
        }

        private static bool SetImporterValue<T>(T currentValue, T nextValue, Action<T> setter)
        {
            if (EqualityComparer<T>.Default.Equals(currentValue, nextValue))
            {
                return false;
            }

            setter(nextValue);
            return true;
        }
    }
}