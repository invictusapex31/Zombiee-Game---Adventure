using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Wildbrush.Scenery
{
    /// <summary>Lays Reference/sketch/post.py over everything the camera draws.</summary>
    public sealed class PaintedFilter : ScriptableRenderPass
    {
        /// <summary>To compare pictures with and without the filter.</summary>
        public static bool Off;

        private readonly Material material;

        private sealed class Data
        {
            public Material Material;
            public TextureHandle Source, K1, Painted, Mixed, Quarter, QuarterB, Eighth, EighthB, Result;
            public Vector4 Step;
            public float Scale;
        }

        public PaintedFilter()
        {
            material = new Material(Resources.Load<Shader>("Painted"));
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        public static void Attach(Camera camera)
        {
            var filter = new PaintedFilter();
            RenderPipelineManager.beginCameraRendering += (context, rendering) =>
            {
                if (rendering == camera && !Off)
                    camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(filter);
            };
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            TextureHandle source = resources.activeColorTexture;
            TextureDesc desc = graph.GetTextureDesc(source);
            int w = desc.width, h = desc.height;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.clearBuffer = false;
            desc.depthBufferBits = 0;
            desc.filterMode = FilterMode.Bilinear;
            desc.wrapMode = TextureWrapMode.Clamp;

            TextureHandle Texture(string name, int divide)
            {
                TextureDesc d = desc;
                d.name = name;
                d.width = Mathf.Max(1, w / divide);
                d.height = Mathf.Max(1, h / divide);
                return graph.CreateTexture(d);
            }

            using (var builder = graph.AddUnsafePass<Data>("Painted filter", out Data data))
            {
                data.Material = material;
                data.Source = source;
                data.K1 = Texture("_PaintK1", 1);
                data.Painted = Texture("_PaintK2", 1);
                data.Mixed = Texture("_PaintMixed", 1);
                data.Quarter = Texture("_PaintQuarter", 4);
                data.QuarterB = Texture("_PaintQuarterB", 4);
                data.Eighth = Texture("_PaintEighth", 8);
                data.EighthB = Texture("_PaintEighthB", 8);
                data.Result = Texture("_PaintResult", 1);
                data.Scale = Mathf.Max(1f, h / 900f);
                data.Step = new Vector4(data.Scale / w, data.Scale / h);

                builder.UseTexture(data.Source);
                foreach (TextureHandle t in new[] { data.K1, data.Painted, data.Mixed, data.Quarter, data.QuarterB, data.Eighth, data.EighthB })
                    builder.UseTexture(t, AccessFlags.ReadWrite);
                builder.UseTexture(data.Result, AccessFlags.Write);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((Data d, UnsafeGraphContext context) => Run(d, CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), w, h));
                resources.cameraColor = data.Result;
            }
        }

        private static void Run(Data d, CommandBuffer cmd, int w, int h)
        {
            void Blit(TextureHandle from, TextureHandle to, int pass)
            {
                CoreUtils.SetRenderTarget(cmd, to);
                Blitter.BlitTexture(cmd, from, new Vector4(1, 1, 0, 0), d.Material, pass);
            }

            cmd.SetGlobalVector("_Texel", d.Step);
            Blit(d.Source, d.K1, 0);
            Blit(d.K1, d.Painted, 0);
            cmd.SetGlobalTexture("_Painted", d.Painted);
            Blit(d.Source, d.Mixed, 1);

            // The soft glaze: a quarter-size copy, blurred.
            cmd.SetGlobalVector("_Texel", new Vector4(1f / w, 1f / h));
            cmd.SetGlobalFloat("_Cut", 0);
            Blit(d.Mixed, d.Quarter, 2);
            Blur(d.Quarter, d.QuarterB, w / 4, h / 4);

            // Bloom: only what is brighter than the cut, an eighth of the size.
            cmd.SetGlobalVector("_Texel", new Vector4(2f / w, 2f / h));
            cmd.SetGlobalFloat("_Cut", .60f);
            Blit(d.Mixed, d.Eighth, 2);
            Blur(d.Eighth, d.EighthB, w / 8, h / 8);

            cmd.SetGlobalTexture("_Bloom", d.Eighth);
            cmd.SetGlobalTexture("_Glaze", d.Quarter);
            Blit(d.Mixed, d.Result, 4);

            void Blur(TextureHandle a, TextureHandle b, int width, int height)
            {
                cmd.SetGlobalVector("_Along", new Vector4(d.Scale / width, 0));
                Blit(a, b, 3);
                cmd.SetGlobalVector("_Along", new Vector4(0, d.Scale / height));
                Blit(b, a, 3);
            }
        }
    }
}
