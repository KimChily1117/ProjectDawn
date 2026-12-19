using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ProjectDawn.App;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly HashSet<string> flowCutSeen = new HashSet<string>();
        bool flowWardrobe;
        bool flowAppearancePending, flowStyleApplied;
        string flowRequestedStyle, flowLoadedLook;
        string flowFirstRaidLook, flowReturnedLook;
        bool flowMode, flowAuto, flowBusy, flowPublic, flowEquipped, flowReturned, flowAuditWritten, flowReturnSent;
        string flowInvite = "";
        bool flowFriendMode;
        string flowFriendError;
        string flowAccount = "", flowCharacter = "", flowStatus = "계정을 입력해 접속하세요.", flowTarget = "";
        float flowAt, flowProgress, flowFade, flowNextMove, flowRaidAt, flowReturnAfter = 65;
        ObjectInfo flowMe;
        readonly Dictionary<int, ObjectInfo> flowPeople = new Dictionary<int, ObjectInfo>();
        readonly List<ItemInfo> flowItems = new List<ItemInfo>();
        readonly List<LobbyPlayerInfo> flowCharacters = new List<LobbyPlayerInfo>();
        readonly List<string> flowAudit = new List<string>();
        GameObject flowParty;
        Camera flowCamera;
        AudioSource flowMusic;
        S_EquipmentStats flowEquipmentStats = new S_EquipmentStats { PhysicalAttack = 100, MoveSpeedScale = 1, AttackSpeedScale = 1 };

        [Serializable]
        class EquipmentDef
        {
            public int id;
            public string name, iconPath, appearanceWeapon, weaponFamily, familyName, statsSource, pcSource;
            public int damage, defence, allowedJobMask, pcSet, rarity, level;
            public bool collectionWeapon;
            public float moveSpeedPercent, attackSpeedPercent;
        }

        [Serializable]
        class EquipmentCatalog
        {
            public EquipmentDef[] weapons, armors;
        }

        EquipmentCatalog LoadEquipmentCatalog()
        {
            var catalog = JsonUtility.FromJson<EquipmentCatalog>(Resources.Load<TextAsset>("DawnEquipment/catalog").text);
            var path = ImportedJobPath("creation-equipment.json");

            if (File.Exists(path))
            {
                var starters = JsonUtility.FromJson<EquipmentCatalog>(File.ReadAllText(path));
                var ids = new HashSet<int>(catalog.weapons.Select(w => w.id));
                catalog.weapons = catalog.weapons.Concat(starters.weapons.Where(w => ids.Add(w.id))).ToArray();
                var token = catalog.armors.FirstOrDefault(a => a.pcSet == RaidPcLoadout.DefaultSet);

                if (token != null)
                {
                    foreach (var weapon in starters.weapons)
                    {
                        token.allowedJobMask |= weapon.allowedJobMask;
                    }
                }
            }

            return catalog;
        }
        EquipmentCatalog flowCatalog;
        int flowPartySize = 4, flowBattleSize = 4, flowAllianceParty;
        bool flowSquad; // 2026-12-01 Squad mode: the next FlowMatch is a solo entry the server fills with three bots (no rewards)
        bool flowReentryAuto;
        int flowRound;
        float flowReviveAt;
        bool flowTownWalkRoundTrip, flowTownWalkReturned;

        string Arg(string name, string fallback = "")
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }

        internal void FlowRecord(string name)
        {
            flowAudit.Add(Time.realtimeSinceStartup.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " " + name);
            Debug.Log("[DAWN_FLOW] " + name);
        }

        void BeginFlow()
        {
            flowMode = true;
            flowAuto = Array.IndexOf(Environment.GetCommandLineArgs(), "--flow-auto") >= 0;
            if (PhaseCaptureRequested) StartCoroutine(RecordRaidEntry());
            flowReentryAuto = flowAuto && Array.IndexOf(Environment.GetCommandLineArgs(), "--reentry-auto") >= 0;
            flowTownWalkRoundTrip = flowAuto && Array.IndexOf(Environment.GetCommandLineArgs(), "--town-walk-roundtrip") >= 0;
            int selectedSize;

            if (int.TryParse(Arg("--party-size", "4"), out selectedSize) && selectedSize >= 1 && selectedSize <= 12)
            {
                flowPartySize = selectedSize;
            }

            creationJob = JobFromArgument(Arg("--job"));
            flowAccount = Arg("--account", PlayerPrefs.GetString("DawnAccount", ""));
            flowCharacter = Arg("--character", flowAccount);
            int variant;

            if (int.TryParse(Arg("--style-index"), out variant))
            {
                var look = ParseLook(localLook);

                foreach (var part in bk.parts)
                {
                    if (new[] { "hair", "coat", "pants", "shoes", "cap", "neck" }.Contains(part.part))
                    {
                        look[part.part] = part.options[part.options.Length - 1 - (variant % 3)].code;
                    }
                }

                look["weapon"] = bk.weapons[bk.weapons.Length - 1 - (variant % 9)].code;
                flowRequestedStyle = JoinLook(look);
            }

            string inviteFile = Arg("--invite-file", "");

            if (!string.IsNullOrEmpty(inviteFile))
            {
                flowInvite = File.ReadAllText(inviteFile).Trim();
            }

            hostAddress = Arg("--server", "127.0.0.1");
            portText = Arg("--port", "28182");
            // Local validation must not inherit the public endpoint left beside a friend build.
            // 에디터 Play(로그인 흐름 선택 시)는 Play-Local과 같이 로컬 서버로 접속한다.
            bool localFlow = Array.IndexOf(Environment.GetCommandLineArgs(), "--local-flow") >= 0 || ProjectDawn.App.EditorPlayStart.UseLoginFlow;

            if (localFlow && hostAddress != "127.0.0.1" && hostAddress != "localhost")
            {
                throw new InvalidOperationException("Local flow requires loopback");
            }

            if (!localFlow)
            {
                FlowLoadFriendProfile();
                FlowLoadMemberEndpoint();
            }

            float.TryParse(Arg("--return-after", "65"), out flowReturnAfter);
            dawnAuto = flowAuto;
            dawnVerifySeconds = 0;
            ConfigureOfflineParty(localFlow);
            flowCatalog = LoadEquipmentCatalog();
            sim = new RaidSimulation(4);
            flowMusic = audioManager.CreateSource();
            flowMusic.loop = true;
            flowMusic.volume = .45f;
            flow.Fire(FlowEvent.AppReady);
        }

        void FlowLogin()
        {
            if ((AtDisconnected && friendTicketEndpoint) || flowBusy || string.IsNullOrWhiteSpace(flowAccount))
            {
                return;
            }

            if (flowFriendMode && (flowFriendError != null || !FlowFriendNickname()))
            {
                return;
            }

            var ticket = pendingLaunchTicket;
            pendingLaunchTicket = null;
            if (flowMemberMode && (flowMemberError != null || (ticket == null && !FlowMemberInputs(false))))
            {
                return;
            }

            try
            {
                ResetChat();
                ResetRaidRewardHistory();
                AccountPrefs.Unbind();
                netManager.Release();
                netManager.Create();
                net.StartDawn(
                    hostAddress.Trim(),
                    int.Parse(portText),
                    false,
                    flowAccount.Trim(),
                    flowInvite.Trim(),
                    flowMemberMode && ticket == null ? flowPassword : null, ticket);

                if (flowMemberMode)
                {
                    flowPassword = "";
                    PlayerPrefs.SetString("DawnMemberAccount", flowAccount);
                }

                net.Dawn.FlowMessage += FlowPacket;
                net.Dawn.PersonalFeedback += e =>
                {
                    fxFromPrediction++;

                    if (net.Dawn.TestLosing
                    && fxLostLogs++ < 80)
                    {
                        Debug.Log("[TEST_LOST_FX] predicted while presses are being lost: " + e.Kind + " key=" + e.FeedbackKey);
                    }

                    OnPredictedHit(e);

                    if (AcceptFeedback(e))
                    {
                        PlayOriginal(e);
                    }
                };
                net.Dawn.FeedbackRetracted += OnFeedbackRetracted;
                ResetFeedbackRecords(); // v167: the flow (matching -> raid) connection, as RaidDemoApp.Dawn.cs does for the direct one
                flowCharacters.Clear();
                flowItems.Clear();
                flowPeople.Clear();
                flowMe = null;
                flowEquipped = false;
                flowReturned = false;
                flowReturnSent = false;
                flowStatus = "계정 정보를 확인하고 있습니다.";
                flow.BeginBusy();
                net.Dawn.SendFlow(new C_Login { UniqueId = flowAccount.Trim() });
                if (!PhaseCaptureRequested && string.IsNullOrEmpty(QaGoldSteps)) PlayerPrefs.SetString("DawnAccount", flowAccount.Trim());
            }
            catch (Exception e)
            {
                flowStatus = "접속 실패: " + e.Message;
                FlowRecord("LoginError " + e.Message);
                flow.Fire(FlowEvent.LoginFailed);
                netManager.Release();
            }
            finally
            {
                if (flowMemberMode)
                {
                    flowPassword = "";
                }
            } // 4.9 follow-up 5: shown as the original 알림 box (RaidDemoApp.UiFlow.cs); the reason stays in the flow record
        }

        void FlowEnter(string name, FlowEvent ev = FlowEvent.EnterCharacter)
        {
            ResetRaidRewardHistory();
            flowCharacter = name;
            flowAppearancePending = false;
            flowStyleApplied = false;
            flowLoadedLook = null;

            if (flowFriendMode)
            {
                PlayerPrefs.SetString("DawnFriendName/" + flowAccount, name);
                PlayerPrefs.Save();
            }

            flow.Fire(ev, new FlowArgs { Ready = () => net.Dawn.SendFlow(new C_EnterGame { Name = name }) });
        }

        void FlowPacket(IMessage message)
        {
            if (AccountSettingsPacket(message) || ChatPacket(message) || VaultMailPacket(message) || GoldTradePacket(message))
            {
                return; // 2026-12-06 vault / mailbox (RaidDemoApp.VaultMail.cs), gold / shop / trade (RaidDemoApp.GoldTrade.cs)
            }

            if (message is S_RaidResume resume)
            {
                FlowRecord("Resume " + resume.Status);

                if (resume.Status != "Loading")
                {
                    flowStatus = "레이드 복귀 불가: " + resume.Status;
                    flow.Fire(FlowEvent.ResumeFailed);
                }
            }
            else if (message is S_RaidCinematic cinematic)
            {
                HandleClearCinematic(cinematic);
            }
            else if (message is S_LoadingProgress loading)
            {
                UfLoadProgressPacket(loading);
            } // 2026-12-06 party loading cards (RaidDemoApp.UiFlow.cs)
            else if (message is S_RaidInterfere interfere)
            {
                InterferePacket(interfere);
            } // 2026-12-06 Nabel 꿈의 간섭 (RaidDemoApp.Interfere.cs)
            else if (message is S_RaidRewards rewards)
            {
                ShowRaidRewards(rewards);
                FlowRecord("Rewards " + rewards.Status + " " + rewards.Encounter);
            }
            else if (message is S_ChannelList list)
            {
                ChannelListResult(list);
            }
            else if (message is S_ChannelMove channel)
            {
                ChannelResult(channel);
            }
            else if (message is S_Login login)
            {
                if (login.LoginOK != 1)
                {
                    flowStatus = "로그인에 실패했습니다. 서버 연결과 계정을 확인하세요.";
                    flow.Fire(FlowEvent.LoginFailed);
                    return;
                }

                flowCharacters.Clear();
                flowCharacters.AddRange(login.Players);
                flow.Fire(FlowEvent.LoginOk);
                flowStatus = "캐릭터를 선택하거나 새로 만드세요.";

                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--manual-characters") >= 0)
                {
                    flowAuto = false;
                    dawnAuto = false;
                }

                bool escReturn = smCharacterSelectPending;
                smCharacterSelectPending = false;
                FlowRecord("CharacterList " + flowCharacters.Count + (escReturn ? " esc" : ""));

                if (flowFriendMode && !escReturn)
                {
                    if (flowCharacters.Count > 0)
                    {
                        FlowEnter((flowCharacters.FirstOrDefault(c => c.Name == flowCharacter) ?? flowCharacters[0]).Name);
                    }
                    else
                    {
                        FlowFriendCreate();
                    }
                }
            }
            else if (message is S_CreatePlayer create)
            {
                if (create.Player == null)
                {
                    flowStatus = "사용 중인 이름이거나 캐릭터 생성 한도(4개)를 넘었습니다.";

                    if (flowFriendMode)
                    {
                        flow.Fire(FlowEvent.CreateFailed);
                    }

                    return;
                }

                flowCharacters.Add(create.Player);
                FlowRecord("CharacterCreated " + create.Player.PlayerDbId);
                FlowEnter(create.Player.Name, FlowEvent.CreateOk);
            }
            else if (message is S_EquipmentStats stats)
            {
                flowEquipmentStats = stats.Clone();
            }
            else if (message is S_ItemList items)
            {
                flowItems.Clear();
                flowItems.AddRange(items.Items.Select(i => i.Clone()));
                FlowRecord("InventoryLoaded " + flowItems.Count);
            }
            else if (message is S_AddItem additions)
            {
                foreach (var item in additions.Items)
                {
                    int index = flowItems.FindIndex(x => x.ItemDbId == item.ItemDbId);

                    if (index < 0)
                    {
                        flowItems.Add(item.Clone());
                    }
                    else
                    {
                        flowItems[index] = item.Clone();
                    }
                }

                FlowRecord("InventoryUpdated " + flowItems.Count);
            }
            else if (message is S_FarmShop shop)
            {
                farmShopResult = shop;
                if (!string.IsNullOrEmpty(QaGoldSteps)) FlowRecord($"SupplyReply result={shop.Result} tokens={shop.Tokens}");
                farmRequestPending = false;

                if (farmShopOpen)
                {
                    if (boxItem != null && boxItem.TemplateId != RaidGoldShop.StarterId)
                        SupplyBoxReply(shop.Result);
                    RefreshFarmRows();
                }
            }
            else if (message is S_ClaimWeapon claim)
            {
                WeaponClaimResult(claim);
            }
            else if (message is S_LiveCharacterLookup live)
            {
                OnLiveLookup(live);
            }
            else if (message is S_EquipItem equip)
            {
                var item = flowItems.FirstOrDefault(i => i.ItemDbId == equip.ItemDbId);

                if (item != null)
                {
                    item.Equipped = equip.Equipped;
                    piSlotJob = -1;
                    piBagSig = int.MinValue;
                    uiInvBagSig = int.MinValue;
                }

                FlowRecord("EquipmentConfirmed " + equip.ItemDbId + " " + equip.Equipped);
            }
            else if (message is S_EnterGame enter)
            {
                flowMe = enter.Player.Clone();
                SetLocalJob((CharacterJob)flowMe.Job);

                if (flowReturned)
                {
                    flowReturnedLook = flowMe.Appearance;
                }

                if (AtTown)
                {
                    if (flowLoadedLook == null)
                    {
                        flowLoadedLook = flowMe.Appearance;
                        FlowRecord("SqlAppearanceLoaded " + flowLoadedLook);
                    }

                    if (!string.IsNullOrEmpty(flowMe.Appearance))
                    {
                        FlowAcceptAppearance(flowMe.Appearance);
                    }
                    else
                    {
                        localLook = StoredJobLook((CharacterJob)flowMe.Job, "DawnLook/" + flowCharacter);
                        FlowSendAppearance(true);
                    }

                    if (flowAuto && !flowStyleApplied && !flowAppearancePending && !string.IsNullOrEmpty(flowRequestedStyle))
                    {
                        flowStyleApplied = true;
                        localLook = flowRequestedStyle;
                        FlowSendAppearance();
                    }
                }

                flowPeople[flowMe.ObjectId] = flowMe;

                if (AtTown)
                {
                    FlowRecord("TownAppearance " + flowMe.Appearance);
                }

                if (!AtRaid && !FlowIs(FlowStateId.RaidLoading))
                {
                    flowPublic = flowMe.PosInfo.PosX >= 18;
                    flowNabelDistrict = flowPublic && TownTravelRules.IsNabelDeparture(flowMe.PosInfo.PosX, flowMe.PosInfo.PosY);
                    flowHendon = flowPublic && HendonTown.IsHendon(flowMe.PosInfo.PosX); // 2026-12-08 Hendon Myre (plain town, no raid departure)
                    flowVillage = flowPublic && VillageOfLightTown.IsVillage(flowMe.PosInfo.PosX); // 2026-12-11 아름골 (RaidDemoApp.VillageOfLight.cs)
                } // 2026-12-06: the raid room's S_EnterGame ("Entered RaidLoading") carries a raid position; it turned the district to Bakal mid-raid, so a 꿈의 간섭 seat move planned / released / learned the Bakal list in a Nabel raid (nboard12b 12-06: "preload raid=raid1 critical=601" twice)
                FlowRecord("Entered " + FlowStageName + " object=" + flowMe.ObjectId);
                FlowTownCamera();

                if (AtTown)
                {
                    flowStatus = flowReturned ? "레이드를 마치고 마을로 돌아왔습니다." : "세리아방에 도착했습니다.";
                }
            }
            else if (message is S_Spawn spawn)
            {
                foreach (var p in spawn.Objects)
                {
                    flowPeople[p.ObjectId] = p.Clone();
                }
            }
            else if (message is S_Despawn despawn)
            {
                foreach (int id in despawn.PlayerIds)
                {
                    if (flowMe == null || id != flowMe.ObjectId)
                    {
                        flowPeople.Remove(id);
                    }
                }
            }
            else if (message is S_Appearance appearance)
            {
                if (flowPeople.TryGetValue(appearance.PlayerId, out var shown))
                {
                    shown.Appearance = appearance.Look;
                }

                if (flowMe != null && appearance.PlayerId == flowMe.ObjectId)
                {
                    flowAppearancePending = false;
                    flowMe.Appearance = appearance.Look;
                    FlowAcceptAppearance(appearance.Look);
                    flowStatus = string.IsNullOrEmpty(appearance.Error) ? "코디가 서버에 저장되었습니다." : "코디 저장 실패 · 기존 외형을 유지합니다. 다시 선택해 주세요.";
                }

                FlowRecord((string.IsNullOrEmpty(appearance.Error)
                    ? "AppearanceConfirmed "
                    : "AppearanceRejected " + appearance.Error + " ") + appearance.PlayerId + " " + appearance.Look);
            }
            else if (message is S_Move movement)
            {
                if (flowPeople.TryGetValue(movement.PlayerId, out var p))
                {
                    p.PosInfo = movement.PosInfo.Clone();
                }

                ConfirmTownDistrict(movement);
            }
            else if (message is S_CreateRoom room)
            {
                if (!AtMatching)
                {
                    return;
                }

                if (room.ResponseCode == 4)
                {
                    bool asSquad = squadRaid;
                    matchingServerAccepted = matchingCancelPending = matchingOpen = false;
                    matchingMembers = Array.Empty<LobbyPlayerInfo>();
                    squadRaid = false;
                    flowStatus = "";
                    flow.Fire(FlowEvent.MatchFail);
                    ForestContinueAsked(room, asSquad);
                    return;
                }

                if (room.ResponseCode == 3) return; // S_EnterParty / S_SceneMove already won the race.
                if (room.ResponseCode != 1)
                {
                    bool cancelled = room.ResponseCode == 2;
                    if (cancelled && (!matchingCancelPending || matchingCountdownAt >= 0)) return;
                    matchingServerAccepted = matchingCancelPending = matchingOpen = false;
                    matchingMembers = Array.Empty<LobbyPlayerInfo>();
                    squadRaid = false;
                    flowStatus = cancelled ? "" : "매칭 신청을 완료하지 못했습니다. 장비와 입장 인원을 확인하세요.";
                    matchingCountdownAt = -1;
                    flow.Fire(FlowEvent.MatchFail);

                    if (flowParty != null)
                    {
                        Destroy(flowParty);
                    }
                }
                else
                {
                    matchingServerAccepted = true;

                    if (room.PartySize >= 1 && room.PartySize <= 12)
                    {
                        flowPartySize = room.PartySize;
                    }
                }
            }
            else if (message is S_EnterParty party)
            {
                // A late waiting-room roster must not recreate the popup in town or combat.
                if (!AtMatching || party.ResponseCode <= 0)
                {
                    return;
                }

                flowBattleSize = party.PartyMembers.Count;
                flowAllianceParty = party.PartyIndex;
                matchingServerAccepted = true;
                flowStatus = party.AllianceSize > 4
                    ? "공격대 " + party.AllianceSize + "명 · " + (party.PartyIndex + 1) + "파티 " + flowBattleSize + "명"
                    : "레이드 참가자 " + party.PartyMembers.Count + " / " + flowPartySize;
                UpdateFlowParty(party.PartyMembers.ToArray());

                if (party.ResponseCode == 1
                    && (party.AllianceId > 0 && party.AllianceSize == flowPartySize || party.PartyMembers.Count >= flowPartySize))
                {
                    BeginMatchingCountdown();
                }
            }
            else if (message is S_SceneMove move)
            {
                if (move.TargetRoomType != RoomType.Town)
                {
                    UfLoadMoveArrived(move); // 2026-12-06 loading cards: this transfer's progress reports (RaidDemoApp.UiFlow.cs)
                }

                if (move.TargetRoomType != RoomType.Town && raidSceneMoveAt < 0)
                {
                    raidSceneMoveAt = Time.realtimeSinceStartup; // 2026-11-21 loading deadline (RaidLoadingDeadline)
                }

                if (move.TargetRoomType != RoomType.Town && AtMatching && MatchingCountdownActive)
                {
                    ((MatchingState)flow.State(FlowStateId.Matching)).Hold(move);
                    return;
                }

                if (flowBusy)
                {
                    StartCoroutine(FlowDeferredPacket(message));
                    return;
                }

                bool town = move.TargetRoomType == RoomType.Town;
                // The table decides (rows 9, 12, 14); Begin runs only when a row accepted the move, right before the transition as before.
                flow.Fire(town ? FlowEvent.SceneMoveTown : FlowEvent.SceneMoveRaid, new FlowArgs
                {
                    Begin = () =>
                    {
                        if (town)
                        {
                            ReviveQaSummaryOnLeave();
                            ResetClearCinematic();
                            HideRaidRewards();
                            flowReturned = true;
                            net.Dawn.WriteAudit(smokeDirectory);
                            FlowRecord("ReturnReason " + net.Dawn.EndReason);

                            if (flowReentryAuto)
                            {
                                string round = Path.Combine(smokeDirectory, "round-" + flowRound);
                                Directory.CreateDirectory(round);
                                net.Dawn.WriteAudit(round);
                                File.WriteAllLines(Path.Combine(round, "flow-audit.txt"), flowAudit);
                            }
                        }

                        flowPeople.Clear();
                        flowMe = null;
                        inventoryWindow = skillWindow = pauseMenu = false;
                    },
                    Ready = () =>
                    {
                        // Do blocking asset/decode work before the all-ready server barrier.
                        // Otherwise the shared countdown can pass its first digit while loading.
                        if (!town)
                        {
                            ((RaidLoadingState)flow.State(FlowStateId.RaidLoading)).PrepareReady();
                        }

                        FlowSendSceneReady(move);
                    },
                    Payload = move
                });
            }
            else if (message is S_RaidStart raidStart)
            {
                ((RaidLoadingState)flow.State(FlowStateId.RaidLoading)).OnRaidStart(raidStart);
            }
        }

        IEnumerator FlowDeferredPacket(IMessage message)
        {
            while (flowBusy)
            {
                yield return null;
            }

            FlowPacket(message);
        }

        // new_HendonMyre.twn areas 0..5: M_HENDONMYRE, M_HENDON_CITYHALL, M_HENDONMYRE, M_HENDONMYRE, M_TAVERN_01, M_HENDONMYRE (audio.xml FILE stems)
        static readonly string[] HendonMusic = { "hendonmyre", "hendon_cityhall", "hendonmyre", "hendonmyre", "tavern", "hendonmyre" };

        internal void FlowMusic(string state)
        {
            string name = state == "Login" || state == "Characters" ? "CharacterSelect" : state == "Town" ? "seria_gate" : null;
            flowMusic.Stop();

            if (name == null)
            {
                return;
            }

            flowMusic.clip = Resources.Load<AudioClip>("DawnOriginal/FlowSounds/" + name);

            if (flowMusic.clip)
            {
                flowMusic.Play();
            }
        }

        void FlowTownCamera()
        {
            if (flowCamera == null || sceneLoader.ActiveSceneName != "DawnTown")
            {
                return;
            }

            flowCamera.orthographic = true;
            flowCamera.backgroundColor = Color.black;

            SyncHendonBackdrop();
            SyncVillageBackdrop();

            if (flowPublic && flowVillage && flowMe?.PosInfo != null)
            {
                // 2026-12-11 아름골: Hendon Myre's camera rule inside the area's panorama (VillageOfLightTown.CameraCenter)
                flowCamera.orthographicSize = TownTravelRules.SeriaCameraOrthoSize;
                VillageOfLightTown.CameraCenter(
                    flowMe.PosInfo.PosX,
                    flowMe.PosInfo.PosY,
                    flowCamera.orthographicSize,
                    flowCamera.aspect,
                    out float vx,
                    out float vy);
                flowCamera.transform.position = new Vector3(vx, vy, -10);
                return;
            }

            if (flowPublic && flowHendon && flowMe?.PosInfo != null)
            {
                // 2026-12-08 Hendon Myre: the Seria room's measured original town scale, following the player inside the area's panorama
                flowCamera.orthographicSize = TownTravelRules.SeriaCameraOrthoSize;
                HendonTown.CameraCenter(
                    flowMe.PosInfo.PosX,
                    flowMe.PosInfo.PosY,
                    flowCamera.orthographicSize,
                    flowCamera.aspect,
                    out float hx,
                    out float hy);
                flowCamera.transform.position = new Vector3(hx, hy, -10);
                return;
            }

            if (flowPublic)
            {
                flowCamera.orthographicSize = 3.6f;
                flowCamera.transform.position = new Vector3(flowNabelDistrict ? TownTravelRules.NabelCenterX : 25.79f, 1.1f, -10);
                return;
            }

            // 2026-12-05 (user: "원본처럼 1.3배 확대"): the Seria room at the original scale measured in the user's screenshot
            //  (TownTravelRules.SeriaCameraZoom), following the local player and clamped to the room's map bounds. Called every town frame.
            flowCamera.orthographicSize = TownTravelRules.SeriaCameraOrthoSize;
            float cx = 0, cy = 1.1f;

            if (flowMe?.PosInfo != null)
            {
                TownTravelRules.SeriaCameraCenter(flowMe.PosInfo.PosX, flowMe.PosInfo.PosY, flowCamera.aspect, out cx, out cy);
            }

            flowCamera.transform.position = new Vector3(cx, cy, -10);
        }
        // Multiplier on the town people scale (1.3 in the public town) and on their label / chat-bubble offsets.
        float FlowTownZoom => flowPublic && !flowHendon && !flowVillage ? 1f : TownTravelRules.SeriaCameraZoom;

        void FlowGate(bool lobby)
        {
            if (!AtTown || flowBusy || flowAppearancePending || flowMe?.PosInfo == null)
            {
                return;
            }

            var p = flowMe.PosInfo;

            if (!TownTravelRules.CanTravel(
                flowPublic,
                lobby,
                p.PosX,
                p.PosY,
                p.State == Google.Protobuf.Protocol.PlayerState.Moving,
                p.MoveDir == MoveDir.Left ? -1 : p.MoveDir == MoveDir.Right ? 1 : 0))
            {
                return;
            }

            if (lobby)
            {
                townDestinationOpen = true;
                return;
            }

            StartCoroutine(FlowGateFade(lobby));
        }

        IEnumerator FlowGateFade(bool lobby, int destinationContent = 0)
        {
            flowBusy = true;
            inventoryWindow = skillWindow = false;
            var previousPlayer = flowMe.Clone();
            bool previousPublic = flowPublic;
            float t = 0;

            while (t < .25f)
            {
                t += Time.unscaledDeltaTime;
                flowFade = Mathf.Clamp01(t / .25f);
                yield return null;
            }

            FlowRecord(lobby ? "GateToLobby" : "GateToRoom");
            flowPeople.Clear();
            flowMe = null;
            net.Dawn.SendFlow(new C_TownGate { PublicArea = lobby, RaidContentId = destinationContent });
            float wait = Time.realtimeSinceStartup;

            while (flowMe == null && Time.realtimeSinceStartup - wait < 5)
            {
                yield return null;
            }

            if (flowMe == null)
            {
                flowMe = previousPlayer;
                flowPeople[flowMe.ObjectId] = flowMe;
                flowPublic = previousPublic;
                flowStatus = "마을 이동 응답이 지연되고 있습니다. 잠시 후 다시 걸어주세요.";
                FlowRecord("GateTimeout");
            }
            else
            {
                FlowTownCamera();
                flowStatus = flowPublic == lobby
                    ? (flowPublic ? (flowHendon ? "헨돈마이어" : flowVillage ? "아름골" : "던전 입구 · 1~12인 공격대 매칭") : "세리아방")
                    : "출구 가까이에서 화살표 방향으로 걸어주세요.";
                FlowRecord("GateConfirmed public=" + flowPublic);

                if (flowPublic == lobby && flowPublic && !flowHendon && (!flowVillage || !previousPublic))
                {
                    BeginTownArrival(flowNabelDistrict); // 2026-12-11 아름골: only when coming from the Seria room, not between its areas
                }
            }

            // 2026-12-08 Hendon Myre: each area's .map [sound] music tag (Tools/ImportHendonBgm.py); the same tune keeps playing across areas
            // 2026-12-11 아름골: SyncVillageBackdrop (FlowTownCamera above) already picked its area's music
            var townClip = flowPublic && flowVillage ? flowMusic.clip : Resources.Load<AudioClip>(flowPublic && flowHendon
                ? "Sound/bgm_" + HendonMusic[HendonTown.AreaOf(flowMe.PosInfo.PosX)]
                : flowPublic && flowNabelDistrict
                    ? "NabelAudio/Bgm/forgedgod_town"
                    : "DawnOriginal/FlowSounds/" + (flowPublic ? "bakal_ready" : "seria_gate"));

            if (flowMusic.clip != townClip || !flowMusic.isPlaying)
            {
                flowMusic.Stop();
                flowMusic.clip = townClip;

                if (flowMusic.clip)
                {
                    flowMusic.Play();
                }
            }

            t = 0;

            while (t < .25f)
            {
                t += Time.unscaledDeltaTime;
                flowFade = 1 - Mathf.Clamp01(t / .25f);
                yield return null;
            }

            if (flowMe != null && flowPublic == lobby && !lobby && flowReturned)
            {
                flowTownWalkReturned = true;
                FlowRecord("TownWalkReturnConfirmed");
            }

            flowBusy = false;
            Capture("town-gate.png");
            Capture(flowPublic ? "town-gate-public.png" : "town-gate-private.png");
        }

        // 2026-11-21 (user: the Nabel matching window did not appear at once): FlowMatch used to run LoadNabelArt + PreloadAnimaMusic +
        //  PreloadRewardMusic in this frame (player.log 11-21: a 1,325 ms frame; with a cold pool LoadAnimaMechanicArt decodes ~650 atlases at
        //  once outside a raid). The window now opens first; the art is read ahead from town (RaidDemoApp.AtlasPrewarm.cs), the music is
        //  decoded on the raid loading screen (PreloadRewardMusic already ran there via PrepareClearCinematic), LoadNabelArt runs in the raid.
        void FlowMatch()
        {
            if (TownArrivalActive || flowBusy || channelOpen || flowAppearancePending || flowMe == null || !flowPublic || !AtTown || flowHendon
                || flowVillage && !FlowVillageDeparture) // 2026-12-11 아름골: only from the 극 waiting area (server MatchManager)
            {
                return;
            }

            matchingCancelPending = matchingServerAccepted = false;
            flowMatchAt = Time.realtimeSinceStartup;
            flowBattleSize = Math.Min(4, flowPartySize);
            PreloadCountdownArt();
            matchingCountdownAt = -1;
            raidEntryStage = -1;
            flow.Fire(FlowEvent.MatchRequest);
            flowStatus = flowPartySize + "인 매칭 대기 · 같은 인원을 선택한 참가자가 모이면 입장합니다.";
            UpdateFlowParty(new[] { new LobbyPlayerInfo { Name = flowMe.Name, Appearance = flowMe.Appearance, Job = flowMe.Job } });
            bool squad = flowSquad;
            flowSquad = false;
            squadRaid = squad;
            squadFollow = false;
            squadModeLatch = 0;
            squadResendAt = 0;
            net.Dawn.SendFlow(new C_CreateRoom { PartySize = flowPartySize, RaidContentId = FlowTownContentId, SquadMode = squad, ForestStart = forestStart > 0 ? forestStart : 1 });
            FlowRecord("MatchSize " + flowPartySize + " content=" + FlowTownContentId + (squad ? " squad" : ""));
        }

        void FlowMatchSquad()
        {
            flowPartySize = 1;
            flowBattleSize = 1;
            flowSquad = true;
            FlowMatch();

            if (!AtMatching)
            {
                flowSquad = false;
            }
        }

        FlowFrame UpdateFlow()
        {
            UpdatePortfolioChat();

            if (net != null && !AtRaid)
            {
                net.Poll(sim);
            }

            if (net?.Dawn.EndReason == "TransportFailure" && !AtDisconnected)
            {
                StopAllCoroutines();
                flowBusy = false;
                inGame = false;

                if (flowParty)
                {
                    Destroy(flowParty);
                }

                bool raid = AtRaid;
                int slot = net.Dawn.LocalSlot;
                flow.Fire(FlowEvent.ConnectionLost);
                flowStatus = "연결이 끊겼습니다. " + (!raid ? "다시 접속해 주세요."
                    : slot == 0 ? "방장 연결이 끊기면 전투가 종료됩니다."
                    : slot > 0 ? "방이 유지되는 동안 3분 안에 같은 캐릭터로 복귀할 수 있습니다."
                    : "전투 상태를 확인할 수 없습니다.");
            }

            if (pendingLaunchTicket != null && flow.Is(FlowStateId.Login) && !flowBusy)
            {
                FlowLogin();
            }

            var state = flow.Current;

            if (AtRaid)
            {
                state.Update();
                return FlowFrame.RaidDone;
            }   // RaidState.Update runs the whole raid frame (RaidDemoApp.RaidFrame.cs)
            if (Input.GetKeyDown(KeyCode.F12))
            {
                Capture("flow-manual.png");
            }

            if (state != null)
            {
                state.Update();
            }

            if (dawnHud != null)
            {
                dawnHud.Display(
                    new PlayerState { Hp = 100, MaxHp = 100, Mp = 100, MaxMp = 100 },
                    !farmShopOpen && !RaidRewardsVisible && (AtTown || AtMatching));
            }

            if (FlowAutoGate && state != null && state.UpdateAuto())
            {
                return FlowFrame.Return;
            }

            float flowDeadline = portfolioDemo
                ? 900
                : flowReentryAuto ? Mathf.Max(420, flowReturnAfter * 2 + 120) : Mathf.Max(180, flowReturnAfter + 120);

            if (flowAuto && !OfflineParty && Time.realtimeSinceStartup - startedAt > flowDeadline && !flowAuditWritten)
            {
                FlowRecord("Timeout");
                WriteFlowAudit();
                QuitWithEvidence(2);
            }

            return FlowFrame.Return;
        }

        void WriteFlowAudit()
        {
            Directory.CreateDirectory(smokeDirectory);
            File.WriteAllLines(Path.Combine(smokeDirectory, "flow-audit.txt"), flowAudit);
            net?.Dawn.WriteAudit(smokeDirectory);
            File.WriteAllText(
                Path.Combine(smokeDirectory, "render-result.json"),
                JsonUtility.ToJson(
                    new DawnRenderResult
                    {
                        errors = errors,
                        frames = frameCount,
                        repaints = guiRepaints,
                        width = Screen.width,
                        height = Screen.height,
                        localSlot = net.LocalPlayerId,
                        players = sim.Players.Count,
                        autoInput = flowAuto
                    },
                    true));
            File.WriteAllText(
                Path.Combine(smokeDirectory, "flow-result.json"),
                JsonUtility.ToJson(
                    new FlowResult
                    {
                        completed = flowReturned && flowMe != null && (!flowTownWalkRoundTrip || flowTownWalkReturned),
                        townWalkRoundTrip = flowTownWalkRoundTrip,
                        townWalkReturned = flowTownWalkReturned,
                        errors = errors,
                        stage = FlowStageName,
                        items = flowItems.Count,
                        equipped = flowItems.Where(x => x.Equipped).Select(x => x.TemplateId).ToArray(),
                        account = flowAccount,
                        character = flowCharacter,
                        raidLook = flowFirstRaidLook,
                        returnedLook = flowReturnedLook,
                        loadedLook = flowLoadedLook
                    },
                    true));
        }

        [Serializable]
        class FlowResult
        {
            public bool completed, townWalkRoundTrip, townWalkReturned;
            public int errors, items;
            public int[] equipped;
            public string stage, account, character, raidLook, returnedLook, loadedLook;
        }

        void FlowAcceptAppearance(string look)
        {
            localLook = string.IsNullOrEmpty(look) ? JobDefaultLook(LocalJob) : look;

            if (!string.IsNullOrEmpty(look))
            {
                PlayerPrefs.SetString("DawnLook/" + flowCharacter, look);
                PlayerPrefs.Save();
            }
        }

        void FlowSendAppearance(bool initializeOnly = false)
        {
            if (!AtTown || flowAppearancePending || flowMe == null || net?.Dawn == null)
            {
                return;
            }

            flowAppearancePending = true;
            flowStatus = "코디를 서버에 저장하고 있습니다…";
            net.Dawn.SendFlow(new C_Appearance { Look = localLook, InitializeOnly = initializeOnly });
            FlowRecord("AppearanceSaveRequested " + (initializeOnly ? "Import" : "Edit"));
        }

        GuiResult DrawFlow()
        {
            var state = flow.Current;
            GuiResult result;

            if (state == null)
            {
                FlowDrawLoading();
                result = GuiResult.Done;
            }   // loading screen: no state
            else
            {
                result = state.OnGUI();
            }

            return result;
        }

        // offGui: IMGUI 제거 B단계 — 마을 카메라 렌더 직후 ActorPass로 몸만 그린다 (이름은 uGUI, RaidDemoApp.UiTownWorld.cs)
        void DrawFlowPeople(bool offGui = false)
        {
            if (flowCamera == null)
            {
                return;
            }

            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            float ox = (Screen.width - 1280 * scale) * .5f, oy = (Screen.height - 800 * scale) * .5f;
            float zoom = FlowTownZoom;

            foreach (var p in flowPeople.Values)
            {
                if (p.PosInfo == null || (!flowPublic && p.ObjectId != flowMe?.ObjectId))
                {
                    continue;
                }

                var world = flowCamera.WorldToScreenPoint(new Vector3(p.PosInfo.PosX, p.PosInfo.PosY, 0));
                var point = new Vector2((world.x - ox) / scale, (Screen.height - world.y - oy) / scale);
                // 2026-11-20 (user: "귀검사 마을에서 뛰는거 없애줘"): the town has no run -- moving is always [move motion] Move.ani ("walk").
                string clipName = p.PosInfo.State == Google.Protobuf.Protocol.PlayerState.Moving ? "walk" : "idle";
                int townFacing = p.PosInfo.MoveDir == MoveDir.Left ? -1 : 1;

                if (offGui)
                {
                    using (ProjectDawn.View.ActorPass.Character(20000 + p.ObjectId, JobKey((CharacterJob)p.Job), p.ObjectId == flowMe?.ObjectId))
                    {
                        DrawFlowPersonBody(p, clipName, point, zoom, townFacing);
                    }

                    continue;
                }

                DrawFlowPersonBody(p, clipName, point, zoom, townFacing);
                Label(
                    new Rect(point.x - 110, point.y - 155 * zoom, 220, 24),
                    p.Name,
                    14,
                    p.ObjectId == flowMe?.ObjectId ? cyan : Color.white,
                    true,
                    TextAnchor.MiddleCenter);
            }
        }

        void DrawFlowPersonBody(ObjectInfo p, string clipName, Vector2 point, float zoom, int townFacing)
        {
            var townJob = (CharacterJob)p.Job;
            DrawReferenceAuraAt(townJob, point, 1.3f * zoom, townFacing, false); // 2026-12-11 worn aura behind the body (town only)
            DrawFlowPersonBodyOnly(p, clipName, point, zoom, townFacing);
            DrawReferenceAuraAt(townJob, point, 1.3f * zoom, townFacing, true);
            DrawReferenceTitleAt(townJob, point, 1.3f * zoom);
        }

        void DrawFlowPersonBodyOnly(ObjectInfo p, string clipName, Vector2 point, float zoom, int townFacing)
        {
            {
                if (IsImportedJob((CharacterJob)p.Job))
                {
                    DrawImportedPose(
                        (CharacterJob)p.Job,
                        clipName,
                        Time.unscaledTime,
                        point,
                        1.3f * zoom,
                        townFacing,
                        Color.white,
                        look: p.Appearance);
                }
                else if (p.Job == 1)
                {
                    DrawMuseIdle(point, 1.3f * zoom, townFacing, Color.white, clipName == "walk", p.Appearance);
                }
                else
                {
                    DrawAvatar(
                        p.Appearance,
                        PlayerFrame(new RaidMotion.Pose(clipName, Time.unscaledTime, false, townFacing)),
                        point + new Vector2(RaidMotion.BodyClipOffsetX(clipName) * 1.3f * zoom * townFacing, 0f),
                        1.3f * zoom,
                        townFacing,
                        Color.white);
                }
            }
        }

        void DrawFlowInventory()
        {
            DrawOriginalEquipmentWindow();
        }
    }
}
