using UnityEngine;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    public class ResponsiveBlinkFrame : MonoBehaviour
    {
        public Image top, bottom, blackout;
        public Camera targetCamera;
        public bool coverCameraViewport = true;
        // Closure sampled from the 24 fps reference: blink, blink, then fall asleep.
        public AnimationCurve closure = new AnimationCurve(
            new Keyframe(0,0), new Keyframe(6,0), new Keyframe(6.125f,.056f),
            new Keyframe(6.25f,.444f), new Keyframe(6.375f,.819f), new Keyframe(6.5f,1),
            new Keyframe(6.625f,1), new Keyframe(6.75f,.885f), new Keyframe(6.875f,.296f),
            new Keyframe(7,.033f), new Keyframe(7.125f,.319f), new Keyframe(7.25f,.63f),
            new Keyframe(7.375f,.885f), new Keyframe(7.5f,1), new Keyframe(7.625f,1),
            new Keyframe(7.75f,.963f), new Keyframe(7.875f,.752f), new Keyframe(8,.63f),
            new Keyframe(8.125f,.678f), new Keyframe(8.25f,.752f), new Keyframe(8.375f,.83f),
            new Keyframe(8.5f,.907f), new Keyframe(8.625f,.978f), new Keyframe(8.75f,1));
        public float Amount { get; private set; }
        public void SetTime(float seconds) { SetClosure(closure.Evaluate(seconds)); }
        public void SetClosure(float amount) { Amount = Mathf.Clamp01(amount); RefreshLayout(); }
        void LateUpdate() { RefreshLayout(); }
        public void RefreshLayout()
        {
            if (top == null || bottom == null) return;
            var parent = top.rectTransform.parent as RectTransform;
            if (parent == null) return;
            Rect bounds = parent.rect;
            var canvas = top.canvas;
            var camera = targetCamera != null ? targetCamera : canvas != null && canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            if (coverCameraViewport && camera != null && (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay))
            {
                var plane = new Plane(parent.forward,parent.position);
                Vector2 min = Vector2.one*float.PositiveInfinity, max = Vector2.one*float.NegativeInfinity;
                bool valid = true;
                for (int i=0;i<4;i++)
                {
                    var ray = camera.ViewportPointToRay(new Vector3(i%2,i/2,0));
                    if (!plane.Raycast(ray,out float distance)) { valid=false; break; }
                    Vector2 p = parent.InverseTransformPoint(ray.GetPoint(distance));
                    min=Vector2.Min(min,p); max=Vector2.Max(max,p);
                }
                if (valid) bounds=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            }
            ApplyBounds(bounds);
        }
        public void ApplyBounds(Rect bounds)
        {
            // Both edges are anchored to the current viewport, never to 1920x1080.
            float height = bounds.height*.5f*Amount;
            if (Amount >= .9999f) height += bounds.height*.001f; // overlap avoids a subpixel centre seam
            Place(top,new Vector2(bounds.center.x,bounds.yMax),new Vector2(.5f,1),new Vector2(bounds.width,height));
            Place(bottom,new Vector2(bounds.center.x,bounds.yMin),new Vector2(.5f,0),new Vector2(bounds.width,height));
            if (blackout != null) Place(blackout,bounds.center,new Vector2(.5f,.5f),bounds.size);
        }
        static void Place(Image image,Vector2 position,Vector2 pivot,Vector2 size)
        {
            var rect=image.rectTransform;
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=pivot;
            // localPosition respects the parent's pivot as well as centered canvases.
            rect.localPosition=new Vector3(position.x,position.y,rect.localPosition.z);
            rect.sizeDelta=size;
        }
    }
}
