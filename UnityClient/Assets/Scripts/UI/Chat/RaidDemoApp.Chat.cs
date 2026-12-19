using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        S_ChatContext chatContext;
        readonly List<string> chatLines = new List<string>();
        bool chatOpen, chatFocus;
        int chatBlockFrame = -1;
        long chatLastSequence;
        string chatDraft = "", chatNotice = "";
        float chatNextSend;
        bool chatQaTown, chatQaRaid, chatQaTownShot, chatQaRaidShot;
        readonly ChatEnterInput chatEnter = new ChatEnterInput();
        readonly Queue<Event> chatQaKeys = new Queue<Event>();
        bool chatQaPaint;
        bool chatClearFocus;
        readonly List<Rect> chatPlaced = new List<Rect>();
        readonly List<int> chatBubbleOrder = new List<int>();

        sealed class ChatBubble
        {
            public string Text;
            public float Until;
            public bool Audited;
        }
        readonly Dictionary<int, ChatBubble> chatBubbles = new Dictionary<int, ChatBubble>();
        bool ChatBlocksInput => chatOpen || chatBlockFrame == Time.frameCount;

        bool ChatAvailable => flowMode
            && !flowBusy
            && !ClearCinematicActive
            && net?.Dawn != null
            && (AtTown || AtMatching || AtRaid)
            && !AnyWindow
            && !channelOpen
            && !pauseMenu
            && !showHelp
            && !RaidRewardsVisible;

        void ResetChat()
        {
            chatScrollLines = 0;
            chatContext = null;
            chatLines.Clear();
            chatHeights.Clear();
            chatBubbles.Clear();
            chatLastSequence = 0;
            CloseChat();
        }

        void CloseChat()
        {
            if (chatOpen)
            {
                chatShownAt = Time.unscaledTime;
            }

            chatEnter.Cancel();
            chatOpen = false;
            chatDraft = "";
            chatFocus = false;
            chatClearFocus = true;
            chatBlockFrame = Time.frameCount;
            dash = jump = false;
            reviveKey.Cancel();
            nabelMountKey.Cancel();
            pressedSkills = 0;
            runInput.Reset();
            Input.imeCompositionMode = IMECompositionMode.Auto;
        }

        bool ChatPacket(IMessage message)
        {
            if (message is S_ChatContext context)
            {
                if (chatContext == null || chatContext.Scope != context.Scope || chatContext.RoomId != context.RoomId)
                {
                    chatLines.Clear();
                    chatHeights.Clear();
                    chatBubbles.Clear();
                    chatLastSequence = 0;
                }

                chatContext = context.Clone();
                CloseChat();
                chatNotice = "";

                if (flowAuto)
                {
                    FlowRecord("ChatContext " + context.Scope + " room=" + context.RoomId);
                }

                return true;
            }

            if (!(message is S_Chat received))
            {
                return false;
            }

            if (chatContext == null || received.Scope != chatContext.Scope || received.RoomId != chatContext.RoomId)
            {
                return true;
            }

            if (received.Error != "")
            {
                chatNotice = received.Error == "InvalidText" ? "한 줄 120자 이내로 입력해 주세요." : "채널이 바뀌었습니다. 다시 입력해 주세요.";
                return true;
            }

            if (received.Sequence <= chatLastSequence)
            {
                return true;
            }

            chatLastSequence = received.Sequence;
            chatLines.Add(received.SenderName + " : " + received.Text);
            chatHeights.Add(-1);
            chatShownAt = Time.unscaledTime;
            chatBubbles[received.SenderId] = new ChatBubble { Text = received.Text, Until = Time.unscaledTime + 5 };

            if (chatLines.Count > 80)
            {
                chatLines.RemoveAt(0);
                chatHeights.RemoveAt(0);
            }

            chatScrollLines = 0;

            if (flowAuto)
            {
                FlowRecord("ChatReceived " + received.Scope + " sender=" + received.SenderId + " seq=" + received.Sequence);
            }

            if (flowAuto && Array.IndexOf(Environment.GetCommandLineArgs(), "--chat-auto") >= 0)
            {
                FlowRecord("ChatGuiTextMatch " + received.Scope + " " + (received.Text == (received.Scope == ChatScope.ChatTown
                    ? "마을 Enter 전송 확인"
                    : "던전 Enter 전송 확인")));
            }

            return true;
        }

        void SendChat()
        {
            if (chatContext == null || !ChatAvailable)
            {
                return;
            }

            var text = chatDraft.Trim();

            if (text.Length == 0)
            {
                CloseChat();
                return;
            }

            if (Time.unscaledTime < chatNextSend)
            {
                chatNotice = "잠시 후 전송해 주세요. (초당 1회)";
                return;
            }

            net.Dawn.SendFlow(new C_Chat { Text = text, Context = chatContext.Context });
            chatNextSend = Time.unscaledTime + 1;

            if (flowAuto)
            {
                FlowRecord("ChatSubmitted " + chatContext.Scope);
            }

            chatQaSubmitted = true;
            CloseChat();
            chatNotice = "";
        }

        void ChatEnterDown()
        {
            if (!ChatAvailable || chatContext == null)
            {
                return;
            }

            if (chatEnter.Press(chatOpen, Time.frameCount))
            {
                chatOpen = chatFocus = true;
                chatBlockFrame = Time.frameCount;
                dash = jump = false;
                reviveKey.Cancel();
                nabelMountKey.Cancel();
                pressedSkills = 0;
                runInput.Reset();
                Input.imeCompositionMode = IMECompositionMode.On;

                if (flowAuto)
                {
                    FlowRecord("ChatInputOpened");
                }
            }
        }

        void ChatGuiKey()
        {
            if (!ChatAvailable || chatContext == null)
            {
                return;
            }

            var e = Event.current;
            bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;

            if (enter && e.type == EventType.KeyUp)
            {
                chatEnter.Release();
                e.Use();
                return;
            }

            if (e.type != EventType.KeyDown)
            {
                return;
            }

            if (e.keyCode == KeyCode.Escape && chatOpen)
            {
                CloseChat();
                e.Use();
                return;
            }

            if (!enter)
            {
                return;
            }

            ChatEnterDown();

            if (flowAuto)
            {
                FlowRecord("ChatGuiEnter " + chatContext.Scope);
            }

            // Let TextField/IME commit the final syllable; never discard the submit intent.
            if (Input.compositionString.Length == 0)
            {
                e.Use();
            }
        }
        // 2026-12-06 follow-up 4: Enter first, the text and the second Enter 0.8 s later -- the input TextField exists and has focus only from
        //  the frame after the input opens (all at once, the characters went nowhere and the second Enter closed an empty input)
        string chatQaText;
        float chatQaAt;
        bool chatQaSubmitted, chatQaRaidDirect;

        void QueueChatQa(string text)
        {
            chatQaKeys.Enqueue(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
            chatQaKeys.Enqueue(new Event { type = EventType.KeyUp, keyCode = KeyCode.Return });
            chatQaText = text;
            chatQaAt = Time.realtimeSinceStartup + .8f;
        }

        void QueueChatQaText()
        {
            if (chatQaText == null || Time.realtimeSinceStartup < chatQaAt)
            {
                return;
            }

            foreach (char c in chatQaText)
            {
                chatQaKeys.Enqueue(new Event { type = EventType.KeyDown, character = c });
            }

            chatQaKeys.Enqueue(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return });
            chatQaKeys.Enqueue(new Event { type = EventType.KeyUp, keyCode = KeyCode.Return });
            chatQaText = null;
        }

        void UpdateChat()
        {
            QueueChatQaText();

            if (chatBubbles.Count > 0)
            {
                chatExpired.Clear();

                foreach (var pair in chatBubbles)
                {
                    if (pair.Value.Until <= Time.unscaledTime)
                    {
                        chatExpired.Add(pair.Key);
                    }
                }

                for (int i = 0; i < chatExpired.Count; i++)
                {
                    chatBubbles.Remove(chatExpired[i]);
                }
            }

            if (Input.GetKeyUp(KeyCode.Return) || Input.GetKeyUp(KeyCode.KeypadEnter))
            {
                chatEnter.Release();
            }

            if (!ChatAvailable)
            {
                if (chatOpen)
                {
                    CloseChat();
                }

                chatEnter.Release();
                return;
            }

            ScrollUiChat();
            bool composing = Input.compositionString.Length > 0;

            if (Input.GetKeyDown(KeyCode.Escape) && chatOpen)
            {
                CloseChat();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                ChatEnterDown();
            }

            if (chatEnter.TakeSubmit(composing, Time.frameCount) && chatOpen)
            {
                SendChat();
            }

            // QA injects GUI key/character events through the actual focused TextField.
            if (flowAuto && Array.IndexOf(Environment.GetCommandLineArgs(), "--chat-auto") >= 0 && chatContext != null)
            {
                float age = Time.realtimeSinceStartup - flowAt;
                bool town = AtTown && flowPublic && !flowReturned;

                if (town && age > 5.2f && !chatQaTown)
                {
                    chatQaTown = true;
                    QueueChatQa("마을 Enter 전송 확인");
                }

                if (town && age > 7.5f && !chatQaTownShot)
                {
                    chatQaTownShot = true;
                    Capture("chat-town.png");
                }

                if (AtRaid && age > 2.5f && !chatQaRaid)
                {
                    chatQaRaid = true;
                    chatQaSubmitted = false;
                    QueueChatQa("던전 Enter 전송 확인");
                }

                // the injected keys do not reach the raid input field (seen since 4.9 follow-up 3, cause not found): after 5 s without a submit the
                //  same text goes through SendChat (server round trip and balloon as usual, only the IME typing is skipped) -- recorded as ChatQaDirectSend
                if (AtRaid && age > 5f && chatQaRaid && !chatQaSubmitted && !chatQaRaidDirect && !chatOpen)
                {
                    chatQaRaidDirect = true;
                    FlowRecord("ChatQaDirectSend");
                    chatDraft = "던전 Enter 전송 확인";
                    SendChat();
                }

                if (AtRaid && age > 8f && !chatQaRaidShot)
                {
                    chatQaRaidShot = true;
                    Capture("chat-dungeon.png");
                }
            }
        }
        // 2026-11-20 (user: "채팅창이 항상 하이라이트 되어있어서 좀 시야에 불편한데 … 채팅칠때만 보인다던가" -> 평소엔 흐리게, 채팅 시 선명):
        //  fully drawn (background, frame, every line) while typing and ChatShowSeconds after a new message or after closing the input, then a
        //  ChatFadeSeconds fade to the resting state: no background / frame, the last lines in dim text, the hint line faint. No per-frame
        //  allocation: styles are cached, line heights are measured once per line, the title string only changes with the channel / input state.
        const float ChatShowSeconds = 5f, ChatFadeSeconds = 1f, ChatRestAlpha = .38f;
        float chatShownAt = -100f;
        readonly List<float> chatHeights = new List<float>();
        readonly List<int> chatExpired = new List<int>();

        float ChatVisibility() => chatOpen
            ? 1f
            : Mathf.Clamp01((chatShownAt + ChatShowSeconds + ChatFadeSeconds - Time.unscaledTime) / ChatFadeSeconds);
        // 2026-12-06 phase 4.9 follow-up 3: the window is the uGUI view in RaidDemoApp.UiChat.cs (original chatwindowreformver2.xui). Here only
        //  the stamp, the bubbles and the Korean IME input stay: the existing TextField is drawn transparent (no box, no "전송" button: the
        //  original has neither) over the original input bar, in screen pixels at the bar's text area.
        GUIStyle chatInputClear;
        int chatInputFont = -1;

        void DrawChat()
        {
            if (!ChatAvailable || chatContext == null)
            {
                return;
            }

            if (chatClearFocus)
            {
                GUI.FocusControl(null);
                chatClearFocus = false;
            }

            ChatGuiKey();
            DrawChatBubbles();

            if (Event.current.type == EventType.Repaint)
            {
                ucStamp = Time.frameCount;
            }

            if (!chatOpen)
            {
                return;
            }

            Rect edit;

            if (!UiChatEditRect(out edit))
            {
                float k = Screen.height / 600f;
                edit = new Rect(Screen.width * .5f - 189 * k, (486 + 3) * k, 449 * k, 18 * k);
            } // first frame: the view is built in LateUpdate
            int font = Mathf.Max(8, Mathf.RoundToInt(12 * Screen.height / 600f));

            if (chatInputClear == null || chatInputFont != font)
            {
                chatInputFont = font;
                chatInputClear = new GUIStyle(GUIStyle.none)
                {
                    font = UiLayers != null ? UiLayers.Font : null,
                    fontSize = font,
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip,
                    richText = false,
                    wordWrap = false
                };
                var beige = new Color32(230, 200, 155, 255); // xui Text 16 in the input bar: COLOR_BEIGE_SAND
                chatInputClear.normal.textColor = chatInputClear.focused.textColor = chatInputClear.hover.textColor = chatInputClear.active.textColor = beige;
            }

            var saved = GUI.matrix;
            var cursor = GUI.skin.settings.cursorColor;
            GUI.matrix = Matrix4x4.identity;
            GUI.skin.settings.cursorColor = new Color32(230, 200, 155, 255);
            GUI.SetNextControlName("DawnChatInput");
            chatDraft = GUI.TextField(edit, chatDraft, 120, chatInputClear);

            // ScrollView allocates different control IDs for Used events. Focus only once
            // the regular repaint has registered the final input control ID.
            if (chatFocus && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("DawnChatInput");
                chatFocus = GUI.GetNameOfFocusedControl() != "DawnChatInput";
            }

            Input.compositionCursorPos = new Vector2(edit.x, edit.yMax);
            GUI.matrix = saved;
            GUI.skin.settings.cursorColor = cursor;
        }

        // 2026-12-06 follow-up 4: only the anchor stays here (OnGUI Repaint, GUI space); the balloon is the uGUI view in RaidDemoApp.UiBalloon.cs
        //  (original Interface/MessageBalloon.img). The anchor goes out in screen pixels: raid through GUI.matrix (16:9 view frame), town
        //  through the same 1280x800 letterbox the point was computed in.
        void DrawChatBubbles()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            StampUiBalloon();

            if (chatBubbles.Count == 0)
            {
                return;
            }

            foreach (var pair in chatBubbles)
            {
                Vector2 anchor, screen;

                if (AtRaid)
                {
                    var start = net.Dawn.Client.Start;

                    if (start == null)
                    {
                        continue;
                    }

                    int slot = start.PlayerSlots.IndexOf(pair.Key);
                    PlayerState actor = null;

                    for (int a = 0; a < sim.Players.Count; a++)
                    {
                        var c = sim.Players[a];

                        if (c.Id == slot && !c.Departed && c.RoomId == ViewedRoom)
                        {
                            actor = c;
                            break;
                        }
                    }

                    if (actor == null)
                    {
                        continue;
                    }

                    Vector2 position;

                    if (!displayPositions.TryGetValue(slot, out position))
                    {
                        position = actor.Position;
                    }

                    float height;

                    if (!displayHeights.TryGetValue(slot, out height))
                    {
                        height = actor.JumpHeight;
                    }

                    anchor = ScreenPoint(position) - new Vector2(
                        0,
                        148 + Mathf.Max(
                            height,
                            RaidSimulation.SkillElevation(actor, PresentationExtrapolation() + actor.ActionPresentationLead)) * 65);
                    screen = GUI.matrix.MultiplyPoint3x4(anchor);
                }
                else
                {
                    if (flowCamera == null
                        || !flowPeople.TryGetValue(pair.Key, out var actor)
                        || actor.PosInfo == null
                        || (!flowPublic && actor.ObjectId != flowMe?.ObjectId))
                    {
                        continue;
                    }

                    float scale = Mathf.Min(
                        Screen.width / 1280f,
                        Screen.height / 800f),
                        ox = (Screen.width - 1280 * scale) * .5f,
                        oy = (Screen.height - 800 * scale) * .5f;
                    var world = flowCamera.WorldToScreenPoint(new Vector3(actor.PosInfo.PosX, actor.PosInfo.PosY, 0));

                    if (world.z < 0)
                    {
                        continue;
                    }

                    anchor = new Vector2((world.x - ox) / scale, (Screen.height - world.y - oy) / scale - 162 * FlowTownZoom);
                    screen = new Vector2(ox + anchor.x * scale, oy + anchor.y * scale);
                }

                if (anchor.x < -50 || anchor.x > 1330 || anchor.y < 0 || anchor.y > 780)
                {
                    continue;
                }

                UiBalloonAnchor(pair.Key, screen);
            }
        }
    }
}
