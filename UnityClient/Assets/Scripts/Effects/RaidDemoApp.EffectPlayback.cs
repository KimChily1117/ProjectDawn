using System;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-03 user request (Korean): "전체적인 애니메이션 재생 속도 25프로정도는 줄여야할거같아 너무 빨라"
    //  -> asked which, the user chose "이펙트 재생만": slow ONLY the playback of effect animations by 25 % (0.75x).
    //  Not touched: character / boss body motions, sim timing, hit timing, SimpleWarning gauges (timers), HUD / UI animations,
    //  cinematics / cut-ins, map and background loops.
    //
    //  Client-only presentation. The sim (Packages/) is not involved; an effect is only drawn from a slower clock, its start moment
    //  and its sim-bound lifetime stay as they were.
    //  PROJECT_DAWN_FX_RATE=1 restores the old speed (any float > 0 is taken as the rate).
    //
    //  Mechanism: `fxRate` is the playback multiplier DrawEffect (and DrawMuseOriginalStage / DrawAnimaSlashLayer) apply to the age
    //  they are given. It is 1 unless a draw path opts in with `using(FxSlow()){...}` (effect passes of the world), so body clips,
    //  HUD and cinematics that share the same helpers stay exactly as before. `using(FxFull()){...}` forces 1 inside a slowed pass.
    //  Free-standing one-shots end later automatically (their clip simply runs longer: AtlasFrame / sequence length are compared with
    //  the slowed age); callers that cut an effect by its own length use `EffectPlaybackRate` (see the call sites).
    public sealed partial class RaidDemoApp
    {
        public static readonly float EffectPlaybackRate = ReadEffectPlaybackRate();

        static float ReadEffectPlaybackRate()
        {
            float value;
            var text = Environment.GetEnvironmentVariable("PROJECT_DAWN_FX_RATE");

            if (!string.IsNullOrEmpty(text)
                && float.TryParse(
                    text,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out value)
                && value > 0.01f
                && value <= 4f)
            {
                return value;
            }

            return 1f; // 2026-12-03 later: the user meant player skill motions, now slowed in the sim (RaidActionTempo.PlayerTempo .75); this extra effect-only slowdown is off by default (monsters' tempo is right)
        }

        // current playback multiplier of effect draws (1 = original speed)
        float fxRate = 1f;

        readonly struct FxRateScope : IDisposable
        {
            readonly RaidDemoApp app;
            readonly float saved;

            public FxRateScope(RaidDemoApp app, float rate)
            {
                this.app = app;
                saved = app.fxRate;
                app.fxRate = rate;
            }

            public void Dispose()
            {
                app.fxRate = saved;
            }
        }

        // effect passes: effects drawn inside play at EffectPlaybackRate
        FxRateScope FxSlow() => new FxRateScope(this, EffectPlaybackRate);

        // a body / HUD / cinematic drawn inside a slowed pass: original speed
        FxRateScope FxFull() => new FxRateScope(this, 1f);

        // an effect's own age -> the age its frames are picked from (imported ALS stacks, which are not drawn through DrawEffect)
        static float FxAge(float seconds) => seconds * EffectPlaybackRate;

        // length an effect's visible window is stretched to (a cut made from the original length)
        static float FxSpan(float seconds) => seconds / EffectPlaybackRate;
    }
}
