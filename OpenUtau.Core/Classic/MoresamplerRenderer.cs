// ============================================================================
// Date         : 03/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : MoresamplerRenderer.cs
// Version      : 1.0
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Contributors ]
// File Location: OpenUtau.Core/Classic/MoresamplerRenderer.cs
// Description  : Dedicated Moresample renderer mode pairing Moresampler resampler with Moresampler wavtool via ClassicRenderer pipeline.
// ============================================================================

using OpenUtau.Core.Render;

namespace OpenUtau.Classic {
    public class MoresamplerRenderer : ClassicRenderer {
        public override string ToString() => Renderers.MORESAMPLER;
    }
}
