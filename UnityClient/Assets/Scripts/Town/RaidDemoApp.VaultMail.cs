using System;
using System.Collections.Generic;
using System.Linq;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using ProjectDawn.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DnfRaidDemo
{
    // 2026-12-06 Seria room vault (NPC 22 Storage.npc "은금고") + mailbox (NPC 32 PostBox.npc "우편함"). Docs/architecture/vault-mailbox-20261206.md.
    //  This file: the shared state, the server replies (S_Storage / S_Mail / S_MailNotice), the NPC click (no IMGUI: mouse down in LateUpdate,
    //  the SeriaRoom object's SpriteRenderer bounds, skipped while the pointer is over a uGUI window), the inventory right-click hook and an
    //  optional QA step driver (PROJECT_DAWN_QA_VAULT). The windows are RaidDemoApp.UiVault.cs / RaidDemoApp.UiMail.cs.
    //  Every move is decided by the server (Server/Server/Game/Storage); the client only sends requests and shows the replies.
    public sealed partial class RaidDemoApp
    {
        // ---- shared ----
        UiAtlas vmAtlas;
        UiFactory vmF;
        GameObject vmTickHost;
        UiLateTick vmTick;
        long vmGold = -1, vmGoldLimit;
        int vmRequestSeq;
        const string VmAtlasKey = "UiVault/uivault";
        const string VmW = "interface/windowcommon.img#";
        bool VmAllowed => flowMode && AtTown && !flowPublic && flowMe != null && net?.Dawn != null && !originalWindowsPreview;

        // Seria room objects (Assets/Editor/SeriaRoomBuilder.cs names)
        const string VmVaultObject = "Npc22_Storage_은금고", VmPostObject = "Npc32_PostBox_우편함";
        Transform vmVaultNpc, vmPostNpc;
        float vmNpcLookAt = -10;

        bool VmEnsureAtlas()
        {
            if (vmF != null)
            {
                return true;
            }

            var ui = UiLayers;

            if (ui == null)
            {
                return false;
            }

            if (vmAtlas == null)
            {
                vmAtlas = UiAtlas.Load(VmAtlasKey);
            }

            if (vmAtlas == null)
            {
                return false;
            }

            ui.EnsureEventSystem();
            vmF = new UiFactory(ui, vmAtlas);
            return true;
        }

        // its own late tick on a child object (UiLateTick on this object belongs to the menu windows, RaidDemoApp.UiInfo.cs)
        void EnsureVaultMailTick()
        {
            if (vmTick != null)
            {
                return;
            }

            vmTickHost = new GameObject("VaultMailTick");
            vmTickHost.transform.SetParent(transform, false);
            vmTick = vmTickHost.AddComponent<UiLateTick>();
            vmTick.Tick = UpdateVaultMail;
        }

        void UpdateVaultMail()
        {
            if (!VmAllowed)
            {
                if (vaultOpen || mailOpen || composeOpen || mailReadOpen)
                {
                    VmCloseAll();
                }

                HideUiVault();
                HideUiMail();
                vmTipKey = 0;
                VmRefreshTip();
                return;
            }

            if (vmGoldPrompt == 0 && vaultDragSource == null) VmNpcClick();
            VmQaStep();
            UpdateUiVault();
            UpdateUiMail();

            if (!vaultOpen && !mailOpen && !mailReadOpen && !composeOpen)
            {
                vmTipKey = 0;
            }

            VmRefreshTip();
        }

        // Esc (RaidDemoApp.Options.cs UpdateOptions, after the option window, before the inventory / Esc menu): one window per press, the
        //  top one first -- gold amount popup, compose, one mail, mailbox, vault. The windows open beside the inventory, which closes after them.
        bool VaultMailEscape()
        {
            if (!VmAllowed)
            {
                return false;
            }

            if (vaultDragSource != null)
            {
                VaultEndDrag();
                return true;
            }
            if (vmGoldPrompt != 0)
            {
                VmCancelPrompt();
                return true;
            }

            if (composeOpen)
            {
                composeOpen = false;
                return true;
            }

            if (mailReadOpen)
            {
                mailReadOpen = false;
                return true;
            }

            if (mailOpen)
            {
                mailOpen = false;
                return true;
            }

            if (vaultOpen)
            {
                vaultOpen = false;
                return true;
            }

            return false;
        }

        void VmCloseAll()
        {
            vaultOpen = false;
            mailOpen = false;
            mailReadOpen = false;
            composeOpen = false;
            VaultEndDrag();
            VmCancelPrompt();
        }

        // ---- NPC click ----
        void VmNpcClick()
        {
            if (!Input.GetMouseButtonDown(0) || flowCamera == null)
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            if ((vmVaultNpc == null || vmPostNpc == null) && Time.unscaledTime - vmNpcLookAt > 2f)
            {
                vmNpcLookAt = Time.unscaledTime;
                var room = GameObject.Find("SeriaRoom");

                if (room != null)
                {
                    vmVaultNpc = room.transform.Find(VmVaultObject);
                    vmPostNpc = room.transform.Find(VmPostObject);
                }
            }

            var p = flowCamera.ScreenToWorldPoint(Input.mousePosition);

            if (VmHit(vmVaultNpc, p))
            {
                OpenVault();
                FlowRecord("VaultNpcClicked");
            }
            else if (VmHit(vmPostNpc, p))
            {
                OpenMailbox();
                FlowRecord("PostBoxNpcClicked");
            }
        }

        static bool VmHit(Transform npc, Vector3 p)
        {
            if (npc == null || !npc.gameObject.activeInHierarchy)
            {
                return false;
            }

            foreach (var r in npc.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!r.enabled || r.sprite == null)
                {
                    continue;
                }

                var b = r.bounds;

                if (p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y)
                {
                    return true;
                }
            }

            return false;
        }

        // ---- packets ----
        bool VaultMailPacket(IMessage message)
        {
            EnsureVaultMailTick();

            if (message is S_Storage storage)
            {
                OnStorageReply(storage);
                return true;
            }

            if (message is S_Mail mail)
            {
                OnMailReply(mail);
                return true;
            }

            if (message is S_MailNotice notice)
            {
                mailUnread = notice.Unread;
                // etc.kor.str event_330_mail_msg2 (the original's "a gift arrived from another adventurer" line; the player-mail arrival line itself is in dstr.dat)
                ShowFlowNotice("다른 모험가로부터 선물이 도착했습니다.");

                if (mailOpen)
                {
                    VmSendMail(new C_Mail { Action = 0 });
                }

                FlowRecord("MailNotice unread=" + notice.Unread);
                vmQaNotice = true;
                return true;
            }

            return false;
        }

        void VmSendStorage(C_Storage q)
        {
            if (net?.Dawn == null)
            {
                return;
            }

            q.RequestId = ++vmRequestSeq;
            vaultPending = q.RequestId;
            vaultPendingAt = Time.unscaledTime;
            net.Dawn.SendFlow(q);
        }

        void VmSendMail(C_Mail q)
        {
            if (net?.Dawn == null)
            {
                return;
            }

            q.RequestId = ++vmRequestSeq;
            mailPending = q.RequestId;
            mailPendingAt = Time.unscaledTime;
            net.Dawn.SendFlow(q);
        }
        // a request that got no answer (server restart, lost link) does not lock the window
        bool VaultBusy => vaultPending != 0 && Time.unscaledTime - vaultPendingAt < 5f;
        bool MailBusy => mailPending != 0 && Time.unscaledTime - mailPendingAt < 5f;

        // Result codes of Server/Server/Game/Storage -> the line shown. The original wording of these refusals is in the encrypted dstr.dat
        //  Shown as the original centre notice (ShowFlowNotice = ui/noticetext/noticetextwindow.xui on the Top layer, RaidDemoApp.UiTown.cs:
        //  white outlined body), the same path the raid buff / flow lines without an original string use -- never as loose text.
        static string VmResultText(string r)
        {
            switch (r)
            {
                case "Ok":
                    return null;
                case "Locked":
                    return "[캐릭터] 60레벨이 되면 계정금고를 개설할 수 있습니다."; // etc.kor.str loading_Character_message_0001
                case "NotOpened":
                    return "열리지 않은 금고입니다.";
                case "TownOnly":
                    return "세리아방에서만 이용할 수 있습니다.";
                case "StorageFull":
                    return "금고에 빈 칸이 없습니다.";
                case "InventoryFull":
                    return "인벤토리에 빈 칸이 없습니다.";
                case "Funds":
                    return "골드가 부족합니다.";
                case "GoldLimit":
                    return "보관할 수 있는 골드 한도를 넘습니다.";
                case "Equipped":
                    return "장착 중인 아이템입니다.";
                case "AccountBound":
                    return "계정귀속 아이템은 같은 계정의 캐릭터에게만 보낼 수 있습니다.";
                case "NotStorable":
                    return "보관하거나 보낼 수 없는 아이템입니다.";
                case "ItemMissing":
                case "Missing":
                    return "아이템을 찾을 수 없습니다.";
                case "MaxGrade":
                    return "더 이상 확장할 수 없습니다.";
                case "NoRecipient":
                    return "받는 사람을 찾을 수 없습니다.";
                case "Self":
                    return "자신에게는 보낼 수 없습니다.";
                case "TooManyItems":
                    return "첨부는 10개까지 할 수 있습니다.";
                case "AlreadyClaimed":
                    return "이미 받은 우편입니다.";
                case "AlreadySent":
                    return "이미 보낸 우편입니다.";
                case "HasAttachments":
                    return "받지 않은 첨부가 있는 우편은 삭제할 수 없습니다.";
                case "Unavailable":
                    return "금고 / 우편 기능을 사용할 수 없습니다. (DB 준비 안 됨)";
                case "Busy":
                case "SaveFailed":
                    return "잠시 후 다시 시도해 주세요.";
                default:
                    return "요청을 처리할 수 없습니다. (" + r + ")";
            }
        }

        void VmShowResult(string r)
        {
            var line = VmResultText(r);

            if (line != null)
            {
                ShowFlowNotice(line);
            }
        }

        // ---- inventory right click (RaidDemoApp.UiInventory.cs bag cells): deposit into the vault tab / attach to the open compose ----
        bool VaultMailTakesItem(ItemInfo item)
        {
            if (item == null || !VmAllowed)
            {
                return false;
            }

            if (composeOpen && composeChecked)
            {
                ComposeAttach(item);
                return true;
            }

            if (vaultOpen)
            {
                VaultDeposit(item);
                return true;
            }

            return false;
        }

        // ---- QA step driver (off unless PROJECT_DAWN_QA_VAULT is set) ----
        //  steps separated by ';', each runs after the previous reply (or 6 s):
        //   unequip:<n-th worn item> | await_notice | vault | vault_tab:<k> | deposit:<n-th bag item> | withdraw:<vault slot> | gold_in:<n> | gold_out:<n> | move:<slot>:<to kind> |
        //   account_open | mailbox | compose:<name> | attach:<n-th bag item> | gold:<n> | send | claim_first | read_first | close | esc | wait:<s> | shot:<name>
        static readonly string QaVaultSteps = Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_VAULT");
        int qaVaultStep;
        float qaVaultAt = -1;
        bool qaVaultDone, vmQaNotice;

        // auto flow (RaidDemoApp.FlowBridge.cs FlowAutoTown): stay in the private town room while the steps run instead of walking to the warp portal
        internal bool VaultQaHold()
        {
            return !string.IsNullOrEmpty(QaVaultSteps);
        }

        void VmQaStep()
        {
            if (string.IsNullOrEmpty(QaVaultSteps))
            {
                return;
            }

            var steps = QaVaultSteps.Split(';');

            if (qaVaultStep >= steps.Length)
            {
                if (flowAuto && Time.unscaledTime > qaVaultAt + 2f && !qaVaultDone)
                {
                    qaVaultDone = true;
                    FlowRecord("QaVaultDone");
                    QuitWithEvidence(errors == 0 ? 0 : 1);
                }

                return;
            }

            if (qaVaultAt < 0)
            {
                if (!flowEquipped)
                {
                    return;
                }

                qaVaultAt = Time.unscaledTime + 4f;
                inventoryWindow = skillWindow = false;
                return;
            } // settle after entering the room
            if (Time.unscaledTime < qaVaultAt || VaultBusy || MailBusy)
            {
                return;
            }

            string step = steps[qaVaultStep++].Trim();
            var a = step.Split(':');
            float next = 1.5f;

            int Arg(int i, int fallback = 0)
            {
                int v;
                return a.Length > i && int.TryParse(a[i], out v) ? v : fallback;
            }

            ItemInfo Bag(int n)
            {
                PiRefreshBag();
                var list = piBag.Where(i => !i.Equipped).ToList();
                return n < list.Count ? list[n] : null;
            }

            switch (a[0])
            {
                case "await_notice":
                    if (!vmQaNotice)
                    {
                        qaVaultStep--;
                        next = .25f;
                    }
                    else
                    {
                        next = .3f;
                    }

                    break; // until S_MailNotice arrives, then the next step (a shot) catches the centre notice
                case "unequip":
                    {
                        var eq = flowItems.Where(i => i.Equipped).ToList();
                        int k = Arg(1);

                        if (k < eq.Count)
                        {
                            net.Dawn.SendFlow(new C_EquipItem { ItemDbId = eq[k].ItemDbId, Equipped = false });
                        }

                        next = 2f;
                        break;
                    } // a fresh QA character wears every item it has
                case "vault":
                    OpenVault();
                    break;
                case "vault_tab":
                    VaultSelectTab(Arg(1, 1));
                    break;
                case "deposit":
                    VaultDeposit(Bag(Arg(1)));
                    break;
                case "withdraw":
                    VaultWithdraw(Arg(1));
                    break;
                case "gold_in":
                    VmSendStorage(new C_Storage { Action = 3, Kind = vaultKind, Gold = Arg(1) });
                    break;
                case "gold_out":
                    VmSendStorage(new C_Storage { Action = 4, Kind = vaultKind, Gold = Arg(1) });
                    break;
                case "move":
                    VmSendStorage(new C_Storage { Action = 5, Kind = vaultKind, Slot = Arg(1), ToKind = Arg(2) });
                    break;
                case "account_open":
                    VmSendStorage(new C_Storage { Action = 6, Kind = 3 });
                    break;
                case "mailbox":
                    OpenMailbox();
                    break;
                case "compose":
                    OpenCompose(a.Length > 1 ? a[1] : "");
                    ComposeCheckName();
                    break;
                case "attach":
                    ComposeAttach(Bag(Arg(1)));
                    break;
                case "gold":
                    composeGoldText = Arg(1).ToString();
                    if (uiComposeGold != null)
                    {
                        uiComposeGold.text = composeGoldText;
                    }

                    break;
                case "send":
                    ComposeSend();
                    break;
                case "read_first":
                    if (mailList.Count > 0)
                    {
                        MailRead(mailList[0].MailId);
                    }

                    break;
                case "claim_first":
                    if (mailList.Count > 0)
                    {
                        VmSendMail(new C_Mail { Action = 2, MailIds = { mailList[0].MailId } });
                    }

                    break;
                case "close":
                    VmCloseAll();
                    break;
                case "esc":
                    VaultMailEscape();
                    break; // the Esc path without a key press
                case "wait":
                    next = Arg(1, 2);
                    break;
                case "shot":
                    VmQaShot(a.Length > 1 ? a[1] : "step" + qaVaultStep);
                    next = .5f;
                    break;
            }

            FlowRecord("QaVault step=" + step);
            qaVaultAt = Time.unscaledTime + next;
        }

        void VmQaShot(string name)
        {
            string dir = string.IsNullOrEmpty(smokeDirectory)
                ? System.IO.Path.Combine(Application.persistentDataPath, "qa-vault")
                : System.IO.Path.Combine(smokeDirectory, "vault");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, qaVaultStep.ToString("D2") + "-" + name + ".png"));
            FlowRecord("QaVaultShot " + name);
        }
    }
}
