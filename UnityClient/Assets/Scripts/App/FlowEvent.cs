namespace ProjectDawn.App
{
    // Client skeleton phase 3 (Docs/architecture/flow-transition-table-20261204.md): the screens of the app.
    // Loading is NOT a state (it is an attribute of a transition row); Result is a UI window, not a state.
    public enum FlowStateId
    {
        None = 0,
        Boot,
        Login,
        Register,
        CharacterSelect,
        CharacterCreate,
        Town,
        Matching,
        RaidLoading,
        Raid,
        Disconnected,
    }

    // What states (packets, buttons, timers) tell the FlowManager. Only FlowTable decides what each one does.
    public enum FlowEvent
    {
        AppReady,            // Boot finished
        OpenRegister,        // button: sign-up form
        RegisterDone,        // the sign-up attempt ended (success or not: the old flow always went back to "Login" afterwards)
        Cancel,              // button / Esc: back one screen (sign-up -> login, character creation -> character list)
        LoginOk,             // S_Login LoginOK=1
        LoginFailed,         // connect error or S_Login LoginOK!=1
        ResumeFailed,        // S_RaidResume status != Loading
        OpenCreate,          // button / friend mode auto creation
        CreateOk,            // S_CreatePlayer with a player
        CreateFailed,        // S_CreatePlayer without a player (friend mode returns to the list)
        EnterCharacter,      // button: enter the town with a character
        SceneMoveRaid,       // S_SceneMove to a raid room
        SceneMoveTown,       // S_SceneMove to the town
        MatchRequest,        // button: C_CreateRoom
        MatchFail,           // S_CreateRoom failure
        RaidStart,           // S_RaidStart
        MenuCharacterSelect, // Esc menu: character select
        Logout,              // Esc menu: login screen
        AfterTownAction,     // reserved Esc action runs after a raid leave reached the town (FlowManager resolves it to one of the two above)
        AfterTownTimeout,    // row 16c: the raid leave did not reach the town in time; FlowManager drops the reservation (a reserved quit still quits)
        ConnectionLost,      // transport failure, from any state
    }

    public enum GuiResult
    {
        Pass,        // not drawn here, the caller continues with the raid / legacy drawing
        Done,        // drawn, the caller adds the fade fill
        DoneNoFade,  // drawn, the caller returns without the fade fill
        Complete,    // the state drew everything itself (raid layers incl. chat and skill commands): the caller returns at once
    }
}
