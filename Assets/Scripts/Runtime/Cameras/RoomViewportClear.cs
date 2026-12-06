using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace OverMyDeadBody
{
    public sealed class RoomViewportClear : ScriptableRendererFeature
    {
        private ClearPass clearPass;

        public override void Create()
        {
            clearPass = new ClearPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            ref CameraData data = ref renderingData.cameraData;
            if (data.cameraType != CameraType.Game || data.renderType != CameraRenderType.Base || data.isDefaultViewport)
                return;
            if (data.camera.TryGetComponent(out RoomCameraController controller) && controller.FitsRoomViewport)
                renderer.EnqueuePass(clearPass);
        }

        private sealed class ClearPass : ScriptableRenderPass
        {
            private sealed class PassData { }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                // URP preserves pixels outside a partial viewport. Clear them before the final room blit.
                var resources = frameData.Get<UniversalResourceData>();
                using var pass = renderGraph.AddRasterRenderPass<PassData>("Clear Room Viewport Margins", out _);
                pass.SetRenderAttachment(resources.backBufferColor, 0, AccessFlags.WriteAll);
                pass.SetRenderFunc(static (PassData _, RasterGraphContext context) =>
                    context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.black, 1f, 0));
            }
        }
    }
}
