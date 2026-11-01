using UnityEngine;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    // Procedural, soft UI light pools aligned with the street painting.
    // Local Canvas coordinates keep the lights attached when the stage is moved.
    [RequireComponent(typeof(CanvasRenderer))]
    public class TitleStreetLights : MaskableGraphic
    {
        public IntroStage stage;
        [Range(0, 2)] public float intensity = 1;
        [Min(.1f)] public float flickerInterval = 4.8f;
        public Vector2 leftBulb = new Vector2(-538, 118);
        public Vector2 rightBulb = new Vector2(298, -55);
        float elapsed;

        protected override void OnEnable()
        {
            base.OnEnable(); raycastTarget = false;
            canvasRenderer.SetAlpha(0);
        }
        void Update()
        {
            bool visible = stage != null && stage.CurrentPhase == IntroStage.Phase.Title;
            canvasRenderer.SetAlpha(visible ? 1 : 0);
            if (!visible) { elapsed = 0; return; }
            elapsed += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }
        public float BrightnessAt(float time, float offset)
        {
            float cycle = Mathf.Repeat(time + offset, Mathf.Max(.1f, flickerInterval));
            // A brief, uneven double interruption followed by a stable warm glow.
            float dip = cycle > 2.05f && cycle < 2.13f ? .06f :
                        cycle > 2.22f && cycle < 2.38f ? .14f :
                        cycle > 2.43f && cycle < 2.49f ? .35f : 1;
            return intensity * dip * (.92f + .08f * Mathf.PerlinNoise((time + offset) * 7, 3));
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Lamp(vh, leftBulb, 1, BrightnessAt(elapsed, 0));
            Lamp(vh, rightBulb, .58f, BrightnessAt(elapsed, 1.7f));
        }
        void Lamp(VertexHelper vh, Vector2 bulb, float scale, float brightness)
        {
            var warm = new Color(1, .73f, .26f, 1);
            Glow(vh, bulb + new Vector2(15,-190)*scale, new Vector2(115,205)*scale, warm, .09f*brightness);
            Glow(vh, bulb + new Vector2(15,-425)*scale, new Vector2(155,32)*scale, warm, .20f*brightness);
            Glow(vh, bulb, new Vector2(85,62)*scale, warm, .30f*brightness);
            Glow(vh, bulb, new Vector2(29,8)*scale, new Color(1,.94f,.66f), .95f*brightness);
        }
        static void Glow(VertexHelper vh, Vector2 center, Vector2 radius, Color tint, float alpha)
        {
            const int segments = 48, rings = 8;
            int start = vh.currentVertCount;
            for (int ring = 0; ring <= rings; ring++)
            {
                float r = (float)ring/rings;
                var c = tint; c.a = Mathf.Clamp01(alpha * (1-r)*(1-r));
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i*Mathf.PI*2/segments;
                    vh.AddVert(center + new Vector2(Mathf.Cos(angle)*radius.x*r, Mathf.Sin(angle)*radius.y*r), c, Vector2.zero);
                }
            }
            for (int ring = 0; ring < rings; ring++)
                for (int i = 0; i < segments; i++)
                {
                    int a=start+ring*(segments+1)+i, b=a+segments+1;
                    vh.AddTriangle(a,b,a+1); vh.AddTriangle(a+1,b,b+1);
                }
        }
    }
}
