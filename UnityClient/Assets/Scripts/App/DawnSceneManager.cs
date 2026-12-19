using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectDawn.App
{
    // Client skeleton phase 2: owns the scene-loading mechanics (the loading scene, the target scene with held activation, progress).
    // FlowManager.Run decides what to load, when, and what to send (C_SceneReady, cameras, fades);
    // phase 3 moves those decisions into the flow states. The calls return the same AsyncOperation objects the code yielded on before,
    // so the frame sequence is unchanged. Named DawnSceneManager: UnityEngine.SceneManagement.SceneManager is already taken.
    [DefaultExecutionOrder(0)]
    public sealed class DawnSceneManager : ManagerBase
    {
        public const string LoadingScene = "DawnLoading";
        // Unity reports 0.9 while a load with allowSceneActivation=false waits for activation.
        const float HeldProgress = .9f;

        public override void Init(AppContext ctx)
        {
        }

        public string ActiveSceneName
        {
            get
            {
                return SceneManager.GetActiveScene().name;
            }
        }

        // The loading screen scene (yield on the result).
        public AsyncOperation LoadLoadingScene()
        {
            return SceneManager.LoadSceneAsync(LoadingScene);
        }

        // Start loading the target scene and hold its activation.
        public AsyncOperation BeginLoad(string scene)
        {
            var op = SceneManager.LoadSceneAsync(scene);
            op.allowSceneActivation = false;
            return op;
        }

        // 0..1 progress of a held load (reaches 1 when ready to activate).
        public float Progress(AsyncOperation op)
        {
            return Mathf.Clamp01(op.progress / HeldProgress);
        }

        public bool IsReadyToActivate(AsyncOperation op)
        {
            return op.progress >= HeldProgress;
        }

        public void Activate(AsyncOperation op)
        {
            op.allowSceneActivation = true;
        }
    }
}
