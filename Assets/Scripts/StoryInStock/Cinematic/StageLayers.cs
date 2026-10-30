using UnityEngine;

namespace StoryInStock
{
    /// <summary>The three depth layers of a 2.5D cinematic. Each one has its own rendering layer so lights can target it.</summary>
    public enum StageLayer { Background, Characters, Foreground }

    [System.Flags]
    public enum StageLayerMask { None = 0, Background = 1, Characters = 2, Foreground = 4, All = 7 }

    public static class StageLayers
    {
        // rendering layer 0 is Unity's "Default"; 1..3 are named Background / Characters / Foreground in Tags and Layers
        public static uint Bit(StageLayer l) { return 1u << (1 + (int)l); }

        /// <summary>Renderers keep Default too, so a plain light that is not in a light group still lights everything.</summary>
        public static uint RendererMask(StageLayer l) { return 1u | Bit(l); }

        public static uint LightMask(StageLayerMask m)
        {
            if (m == StageLayerMask.All) return uint.MaxValue;
            uint bits = 0;
            if ((m & StageLayerMask.Background) != 0) bits |= Bit(StageLayer.Background);
            if ((m & StageLayerMask.Characters) != 0) bits |= Bit(StageLayer.Characters);
            if ((m & StageLayerMask.Foreground) != 0) bits |= Bit(StageLayer.Foreground);
            return bits;
        }
    }
}
