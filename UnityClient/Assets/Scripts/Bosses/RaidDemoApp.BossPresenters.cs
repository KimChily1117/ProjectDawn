using ProjectDawn.Bosses;

namespace DnfRaidDemo
{
    // Client skeleton phase 5: the boss presenters of this client (Scripts/Bosses). Created on first use and kept for the life of the app,
    //  like the partial-class fields they take over. The legacy draw code calls BossViews.<Slot>() where the boss code used to be called.
    public sealed partial class RaidDemoApp
    {
        BossPresenterSet bossViews;

        internal BossPresenterSet BossViews
        {
            get
            {
                return bossViews ?? (bossViews = CreateBossViews());
            }
        }

        // 2026-12-11 Ergon p1done: the sound path reaches the Ergon presenter's event sounds / notices (ErgonPresenter.Sound.cs)
        internal ErgonPresenter ErgonView { get; private set; }
        // 2026-12-12 sound audit round 2: the sound path reaches Eldir's body sounds (EldirPresenter.Sound.cs)
        internal EldirPresenter EldirView { get; private set; }

        BossPresenterSet CreateBossViews()
        {
            var set = new BossPresenterSet();
            set.Add(TrainingView);               // 2026-12-08 수련의 방: first, its sandbag takes the boss slot before Bakal
            set.Add(ErgonView = new ErgonPresenter(this)); // 2026-12-11 깨어난 숲 (극): before Bakal, its body takes the boss slot (Bosses/Ergon/ErgonPresenter.cs)
            set.Add(EldirView = new EldirPresenter(this));   // phase 5 order: Eldir -> Bakal -> Nabel / Anima -> the prototype
            set.Add(BakalView);
            set.Add(ProtoView);
            set.Add(AnimaView);
            set.Add(NabelView);
            return set;
        }

        // Bakal's presenter, also reached directly by the legacy code it still serves outside the draw slots (phase 5f, until phase 6 gives
        //  those their own homes): the dragon sound cues of rounds 19-23 (RaidDemoApp.BakalDragonFx.cs, Sound.cs), the dragon incoming camera
        //  and Hismar's second arena map (BakalSkasa.cs camera, FloorView.cs), the road side doors (BakalPrelude.cs floor), the board's Hismar
        //  HUD parts and variety QA captures (BakalSkasa.cs), the pattern art load (OriginalCombatArt.cs, BakalPatternReview.cs) and the
        //  empty flight-hint hook (DrawGame). The same instance is in BossViews.
        BakalPresenter bakalView;

        internal BakalPresenter BakalView
        {
            get
            {
                return bakalView ?? (bakalView = new BakalPresenter(this));
            }
        }
        AnimaPresenter animaView;

        internal AnimaPresenter AnimaView
        {
            get
            {
                return animaView ?? (animaView = new AnimaPresenter(this));
            }
        }
        NabelPresenter nabelView;

        internal NabelPresenter NabelView
        {
            get
            {
                return nabelView ?? (nabelView = new NabelPresenter(this));
            }
        }
        ProtoPresenter protoView;

        internal ProtoPresenter ProtoView
        {
            get
            {
                return protoView ?? (protoView = new ProtoPresenter(this));
            }
        }

        // The legacy QA switches behind IBossQaHooks until phase 6 moves them to the QA assembly.
        IBossQaHooks bossQa;

        internal IBossQaHooks BossQa
        {
            get
            {
                return bossQa ?? (bossQa = new LegacyBossQa(this));
            }
        }

        sealed class LegacyBossQa : IBossQaHooks
        {
            readonly RaidDemoApp app;

            public LegacyBossQa(RaidDemoApp app)
            {
                this.app = app;
            }

            public bool StateCaptures
            {
                get
                {
                    return abCapture;
                }
            }

            public void Capture(string fileName)
            {
                app.Capture(fileName);
            }
        }
    }
}
