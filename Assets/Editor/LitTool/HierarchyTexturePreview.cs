using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace APLFramework.Common.ZEditor
{
    [InitializeOnLoad]
    public static class HierarchyTexturePreview
    {
        private const float PreviewSize = 16f;
        private const float PreviewRightPadding = 2f;
        private const double RepaintIntervalSeconds = 0.2d;

        private static double lastRepaintTime;

        static HierarchyTexturePreview()
        {
            EditorApplication.hierarchyWindowItemOnGUI -= DrawHierarchyPreview;
            EditorApplication.hierarchyWindowItemOnGUI += DrawHierarchyPreview;

            EditorApplication.update -= RepaintHierarchyPeriodically;
            EditorApplication.update += RepaintHierarchyPeriodically;

            EditorApplication.hierarchyChanged -= RepaintHierarchy;
            EditorApplication.hierarchyChanged += RepaintHierarchy;
        }

        private static void DrawHierarchyPreview(int instanceId, Rect selectionRect)
        {
            GameObject gameObject = EditorUtility.InstanceIDToObject(instanceId) as GameObject;
            if (gameObject == null)
            {
                return;
            }

            if (!TryGetPreviewSource(gameObject, out Texture texture, out Rect uv))
            {
                return;
            }

            Rect previewRect = new Rect(
                selectionRect.xMax - PreviewSize - PreviewRightPadding,
                selectionRect.y + (selectionRect.height - PreviewSize) * 0.5f,
                PreviewSize,
                PreviewSize);

            EditorGUI.DrawRect(previewRect, new Color(0f, 0f, 0f, 0.15f));
            GUI.DrawTextureWithTexCoords(previewRect, texture, uv, true);
        }

        private static bool TryGetPreviewSource(GameObject gameObject, out Texture texture, out Rect uv)
        {
            if (TryGetSpriteTexture(gameObject.GetComponent<Image>(), out texture, out uv))
            {
                return true;
            }

            if (TryGetRawImageTexture(gameObject.GetComponent<RawImage>(), out texture, out uv))
            {
                return true;
            }

            if (TryGetSpriteTexture(gameObject.GetComponent<SpriteRenderer>(), out texture, out uv))
            {
                return true;
            }

            texture = null;
            uv = default;
            return false;
        }

        private static bool TryGetSpriteTexture(Image image, out Texture texture, out Rect uv)
        {
            if (image != null)
            {
                return TryGetSpriteTexture(image.sprite, out texture, out uv);
            }

            texture = null;
            uv = default;
            return false;
        }

        private static bool TryGetSpriteTexture(SpriteRenderer spriteRenderer, out Texture texture, out Rect uv)
        {
            if (spriteRenderer != null)
            {
                return TryGetSpriteTexture(spriteRenderer.sprite, out texture, out uv);
            }

            texture = null;
            uv = default;
            return false;
        }

        private static bool TryGetSpriteTexture(Sprite sprite, out Texture texture, out Rect uv)
        {
            if (sprite == null || sprite.texture == null)
            {
                texture = null;
                uv = default;
                return false;
            }

            texture = sprite.texture;
            Rect spriteRect = sprite.textureRect;
            uv = new Rect(
                spriteRect.x / texture.width,
                spriteRect.y / texture.height,
                spriteRect.width / texture.width,
                spriteRect.height / texture.height);
            return true;
        }

        private static bool TryGetRawImageTexture(RawImage rawImage, out Texture texture, out Rect uv)
        {
            if (rawImage == null || rawImage.texture == null)
            {
                texture = null;
                uv = default;
                return false;
            }

            texture = rawImage.texture;
            uv = rawImage.uvRect;
            return true;
        }

        private static void RepaintHierarchyPeriodically()
        {
            double currentTime = EditorApplication.timeSinceStartup;
            if (currentTime - lastRepaintTime < RepaintIntervalSeconds)
            {
                return;
            }

            lastRepaintTime = currentTime;
            RepaintHierarchy();
        }

        private static void RepaintHierarchy()
        {
            EditorApplication.RepaintHierarchyWindow();
        }
    }
}