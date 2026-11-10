using UnityEngine;

namespace StoryInStock
{
    /// <summary>The depth layers of a 2.5D scene (Outside = beyond the store front). Each one has its own rendering layer so lights can target it.</summary>
    public enum StageLayer { Background, Characters, Foreground, Outside }

    [System.Flags]
    public enum StageLayerMask { None = 0, Background = 1, Characters = 2, Foreground = 4, Outside = 8, All = 15 }

    public static class StageLayers
    {
        // rendering layer 0 is Unity's "Default"; 1..4 are named Background / Characters / Foreground / Outside in Tags and Layers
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
            if ((m & StageLayerMask.Outside) != 0) bits |= Bit(StageLayer.Outside);
            return bits;
        }
    }
}
