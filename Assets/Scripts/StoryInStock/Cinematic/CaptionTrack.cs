using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace StoryInStock
{
    /// <summary>
    /// Timeline track for the words shown under a cinematic. Each clip is one caption: drag it to move it,
    /// stretch it to keep it longer, and use the clip's Ease In / Ease Out for a soft fade.
    /// </summary>
    [TrackColor(0.95f, 0.54f, 0.42f)]
    [TrackClipType(typeof(CaptionClip))]
    [TrackBindingType(typeof(CinematicDirector))]
    public class CaptionTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<CaptionMixer>.Create(graph, inputCount);
        }
    }

    public class CaptionBehaviour : PlayableBehaviour
    {
        public string text;
    }

    public class CaptionMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var d = playerData as CinematicDirector;
            if (d == null) return;
            string best = ""; float bestW = 0f;
            for (int i = 0; i < playable.GetInputCount(); i++)
            {
                float w = playable.GetInputWeight(i);
                if (w <= bestW) continue;
                var input = (ScriptPlayable<CaptionBehaviour>)playable.GetInput(i);
                best = input.GetBehaviour().text; bestW = w;
            }
            d.caption = best;
            d.captionAlpha = bestW;
        }
    }
}
