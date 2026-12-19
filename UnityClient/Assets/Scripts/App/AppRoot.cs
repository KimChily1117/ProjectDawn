using System;
using DnfRaidDemo;
using UnityEngine;

namespace ProjectDawn.App
{
    // Client skeleton phase 1+2 (Docs/architecture/client-skeleton-20261204.md).
    // The single entry point: Boot.unity holds one "AppRoot" object with this component and one child object per manager
    // (wired by DemoBuild.EnsureScene). It inits the managers in a fixed order, then creates the legacy RaidDemoApp.
    [DefaultExecutionOrder(-1000)]
    public sealed class AppRoot : MonoBehaviour
    {
        static AppRoot instance;

        [SerializeField] AudioManager audioManager;
        [SerializeField] AssetManager assetManager;
        [SerializeField] NetManager netManager;
        [SerializeField] DawnSceneManager sceneManager;
        [SerializeField] FlowManager flowManager;

        public RaidDemoApp Legacy
        {
            get; private set;
        }

        public AppContext Context
        {
            get; private set;
        }
        ManagerBase[] managers;

        void Awake()
        {
            if (instance != null)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            string[] args = Environment.GetCommandLineArgs();

            // Network smoke tests run their own RaidNetworkSmoke object without the app.
            if (Array.IndexOf(args, "--net-test-host") >= 0 || Array.IndexOf(args, "--net-test-client") >= 0)
            {
                return;
            }

            // Phase 4.9: the UI layer manager is made here (child of AppRoot) instead of being a serialized Boot.unity object.
            var uiGo = new GameObject("UiManager");
            uiGo.transform.SetParent(transform, false);
            var uiManager = uiGo.AddComponent<ProjectDawn.UI.UiManager>();
            Context = new AppContext
            {
                Audio = audioManager,
                Asset = assetManager,
                Net = netManager,
                Scene = sceneManager,
                Flow = flowManager,
                Ui = uiManager
            };
            Context.Rewards = new RewardsWindow(Context);
            managers = new ManagerBase[] { audioManager, assetManager, uiManager, netManager, sceneManager, flowManager };

            foreach (var manager in managers)
            {
                manager.Init(Context);
            }

            // Own root object: RaidDemoApp calls DontDestroyOnLoad on itself, which needs a root GameObject.
            // Created inactive so the context is set before RaidDemoApp.Awake runs.
            var go = new GameObject("Raid demo");
            go.SetActive(false);
            var app = go.AddComponent<RaidDemoApp>();
            app.Context = Context;
            Context.Legacy = app; // before SetActive: RaidDemoApp.Awake fires the first flow event
            go.SetActive(true);
            Legacy = app;
        }

        void OnDestroy()
        {
            if (instance != this)
            {
                return;
            }

            instance = null;

            if (managers == null)
            {
                return;
            }

            for (int i = managers.Length - 1; i >= 0; i--)
            {
                managers[i].Shutdown();
            }
        }
    }
}
