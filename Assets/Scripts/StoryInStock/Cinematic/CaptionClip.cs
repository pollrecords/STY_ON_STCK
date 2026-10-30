using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace StoryInStock
{
    /// <summary>One caption on the Caption track (its own file so Unity can save it inside the Timeline).</summary>
    [System.Serializable]
    public class CaptionClip : PlayableAsset, ITimelineClipAsset
    {
        [TextArea(2, 6)] public string text = "Caption";

        public ClipCaps clipCaps { get { return ClipCaps.Blending; } }

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var p = ScriptPlayable<CaptionBehaviour>.Create(graph);
            p.GetBehaviour().text = text;
            return p;
        }
    }
}
