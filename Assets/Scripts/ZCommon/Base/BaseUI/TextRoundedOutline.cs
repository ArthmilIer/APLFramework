using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

namespace APLFramework.Common.UI
{
    /// <summary>
    /// 多方向网格描边。相比 UI/Outline 的四方向复制，使用更多方向填充斜角，
    /// 不额外占用 Text 的 material，适合保留字体材质/品质材质的文本。
    /// </summary>
    public sealed class TextRoundedOutline : BaseMeshEffect
    {
        #region Variable

        [SerializeField] private Color effectColor = Color.black;

        [Tooltip("描边半径。x/y 分别控制水平和垂直半径，相等时为均匀描边。")]
        [SerializeField] private Vector2 effectDistance = new(1.5f, 1.5f);

        [Tooltip("采样方向数。8 已可覆盖常见字号；只有描边半径很大时才需要 16 以上。")]
        [SerializeField, Range(4, 32)] private int directions = 8;

        [SerializeField] private bool useGraphicAlpha = true;

        #endregion

        #region Public Function

        public Color EffectColor
        {
            get => effectColor;
            set
            {
                effectColor = value;
                graphic?.SetVerticesDirty();
            }
        }

        public Vector2 EffectDistance
        {
            get => effectDistance;
            set
            {
                effectDistance = value;
                graphic?.SetVerticesDirty();
            }
        }

        public int Directions
        {
            get => directions;
            set
            {
                directions = Mathf.Clamp(value, 4, 32);
                graphic?.SetVerticesDirty();
            }
        }

        public bool UseGraphicAlpha
        {
            get => useGraphicAlpha;
            set
            {
                useGraphicAlpha = value;
                graphic?.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
            {
                return;
            }

            if (Mathf.Approximately(effectDistance.x, 0f)
                && Mathf.Approximately(effectDistance.y, 0f))
            {
                return;
            }

            using var sourceLease = ListPool<UIVertex>.Get(out var source);
            vh.GetUIVertexStream(source);
            if (source.Count == 0)
            {
                return;
            }

            int count = Mathf.Clamp(directions, 4, 32);
            using var resultLease = ListPool<UIVertex>.Get(out var result);
            int requiredVertices = source.Count * (count + 1);
            if (result.Capacity < requiredVertices)
            {
                result.Capacity = requiredVertices;
            }

            // 先写入描边副本，原网格最后写入，保证正文盖在描边之上。
            for (int directionIndex = 0; directionIndex < count; directionIndex++)
            {
                float angle = Mathf.PI * 2f * directionIndex / count;
                Vector3 offset = new(
                    Mathf.Cos(angle) * effectDistance.x,
                    Mathf.Sin(angle) * effectDistance.y,
                    0f);

                for (int vertexIndex = 0; vertexIndex < source.Count; vertexIndex++)
                {
                    UIVertex vertex = source[vertexIndex];
                    vertex.position += offset;
                    vertex.color = GetOutlineColor(vertex.color);
                    result.Add(vertex);
                }
            }

            result.AddRange(source);
            vh.Clear();
            vh.AddUIVertexTriangleStream(result);
        }

        #endregion

        #region Private Function

        private Color32 GetOutlineColor(Color32 source)
        {
            Color color = effectColor;
            if (useGraphicAlpha)
            {
                color.a *= source.a / 255f;
            }

            return color;
        }

        #endregion
    }
}
