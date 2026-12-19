namespace ProjectDawn.App
{
    // 에디터에서 Play를 눌렀을 때 어떤 경로로 시작할지 고르는 스위치.
    // 인자로는 로그인 흐름이 시작되지 않는다. 그래서 에디터 메뉴(ProjectDawn > 에디터 Play 시작)에서 고른 값을 쓴다.
    // 값은 EditorPrefs에 저장되므로 이 PC의 이 에디터에만 적용되고, 빌드에는 영향이 없다.
    public static class EditorPlayStart
    {
        public const string PrefKey = "ProjectDawn.EditorPlayStart.LoginFlow";

        // true: 로그인 → 캐릭터 선택 → 마을 흐름으로 시작 (빌드 exe를 인자 없이 켠 것과 같음)
        // false: 예전 동작 (인자 판정을 그대로 따라 데모 경로로 시작)
        public static bool UseLoginFlow
        {
            get
            {
#if UNITY_EDITOR
                // batchmode(QA, 자동 검사)는 메뉴 선택과 상관없이 예전 동작을 유지한다.
                if (UnityEngine.Application.isBatchMode)
                {
                    return false;
                }

                return UnityEditor.EditorPrefs.GetBool(PrefKey, true);
#else
                return false;
#endif
            }
        }
    }
}
