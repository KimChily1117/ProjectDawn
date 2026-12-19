using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly AudioClip[] museNotes = new AudioClip[4];
        float museNoteAt = -1;

        // Local presentation fallback; these tones are authored for Dawn, not extracted DNFM audio.
        void PlayMuseNote(int index)
        {
            if (Time.unscaledTime - museNoteAt < .065f)
            {
                return;
            }

            museNoteAt = Time.unscaledTime;

            if (museNotes[index] == null)
            {
                const int rate = 22050;
                float seconds = index == 1 || index == 2 ? .55f : .16f;
                var data = new float[(int)(rate * seconds)];
                float frequency = new[] { 523.25f, 659.25f, 783.99f, 1046.5f }[index];

                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate;
                    float envelope = Mathf.Min(1, t / .006f) * Mathf.Pow(1 - t / seconds, 2);
                    data[i] = (.5f * Mathf.Sin(2 * Mathf.PI * frequency * t) + .16f * Mathf.Sin(4 * Mathf.PI * frequency * t)) * envelope;
                }

                museNotes[index] = AudioClip.Create("Dawn Muse note " + index, data.Length, 1, rate, false);
                museNotes[index].SetData(data, 0);
            }

            audioSource.PlayOneShot(museNotes[index], .3f);
        }

        void DrawMuseProjectile(AttackZone zone, Vector2 point)
        {
            float time = zone.Age - zone.Telegraph;

            if (time < 0 || time > zone.ActiveTime)
            {
                return;
            }

            // v150 the original arrow (feastofsound.obj flying motion, PC manifest) at the source height 75 px x 1.15
            if (MusePcReady
                && DrawEffect(
                    "mp_musefx_arrow_s0",
                    time,
                    point - new Vector2(0, 86),
                    1.15f * EsK("mp_musefx_arrow_s0"),
                    zone.Facing,
                    Color.white,
                    true))
            {
                return;
            }

            Label(new Rect(point.x - 30, point.y - 75, 60, 60), "♪", 34, new Color(.9f, .65f, 1), true, TextAnchor.MiddleCenter);
        }
    }
}
