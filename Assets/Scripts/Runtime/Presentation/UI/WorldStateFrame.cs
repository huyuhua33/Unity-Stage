using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    public sealed class WorldStateFrame : UnityEngine.UI.MaskableGraphic
    {
        [SerializeField, Min(0f)] private float thickness = 6f;

        private WorldStateFrame() => useLegacyMeshGeneration = false;

        public override bool Raycast(Vector2 screenPoint, Camera eventCamera) => false;

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vertices)
        {
            vertices.Clear();
            Rect bounds = GetPixelAdjustedRect();
            float width = Mathf.Min(thickness, Mathf.Min(bounds.width, bounds.height) * 0.5f);
            if (width <= 0f) return;

            float innerBottom = bounds.yMin + width;
            float innerTop = bounds.yMax - width;
            AddStrip(vertices, bounds.xMin, bounds.yMin, bounds.xMax, innerBottom);
            AddStrip(vertices, bounds.xMin, innerTop, bounds.xMax, bounds.yMax);
            AddStrip(vertices, bounds.xMin, innerBottom, bounds.xMin + width, innerTop);
            AddStrip(vertices, bounds.xMax - width, innerBottom, bounds.xMax, innerTop);
        }

        private void AddStrip(UnityEngine.UI.VertexHelper vertices, float left, float bottom, float right, float top)
        {
            int first = vertices.currentVertCount;
            Color32 tint = color;
            vertices.AddVert(new Vector3(left, bottom), tint, Vector2.zero);
            vertices.AddVert(new Vector3(left, top), tint, Vector2.up);
            vertices.AddVert(new Vector3(right, top), tint, Vector2.one);
            vertices.AddVert(new Vector3(right, bottom), tint, Vector2.right);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first + 2, first + 3, first);
        }
    }
}
