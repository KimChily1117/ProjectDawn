using Google.Protobuf;
using Google.Protobuf.Protocol;
using ServerCore;
using System;
using System.Collections.Generic;

class PacketManager
{
    #region Singleton
    static PacketManager _instance = new PacketManager();

    public static PacketManager Instance
    {
        get
        {
            return _instance;
        }
    }
    #endregion

    PacketManager()
    {
        Register();
    }

    Dictionary<ushort, Action<PacketSession, ArraySegment<byte>, ushort>> _onRecv = new Dictionary<ushort, Action<PacketSession, ArraySegment<byte>, ushort>>();
    Dictionary<ushort, Action<PacketSession, IMessage>> _handler = new Dictionary<ushort, Action<PacketSession, IMessage>>();

    public Action<PacketSession, IMessage, ushort> CustomHandler
    {
        get; set;
    }

    public void Register()
    {
        _onRecv.Add((ushort)MsgId.CLiveCharacterLookup, MakePacket<C_LiveCharacterLookup>); // 2026-12-01 Neople live lookup
        _handler.Add(
            (ushort)MsgId.CLiveCharacterLookup,
            (s, p) => ((Server.ClientSession)s).HandleLiveCharacterLookup((C_LiveCharacterLookup)p));
        _onRecv.Add((ushort)MsgId.CCharacterSelect, MakePacket<C_CharacterSelect>); // 2026-11-20 Esc menu
        _handler.Add((ushort)MsgId.CCharacterSelect, (s, p) => ((Server.ClientSession)s).HandleCharacterSelect((C_CharacterSelect)p));
        _onRecv.Add((ushort)MsgId.CFarmShop, MakePacket<C_FarmShop>);
        _handler.Add((ushort)MsgId.CFarmShop, (s, p) => ((Server.ClientSession)s).HandleFarmShop((C_FarmShop)p));
        _onRecv.Add((ushort)MsgId.CStorage, MakePacket<C_Storage>); // 2026-12-06 vaults
        _handler.Add((ushort)MsgId.CStorage, (s, p) => ((Server.ClientSession)s).HandleStorage((C_Storage)p));
        _onRecv.Add((ushort)MsgId.CAccountSettings, MakePacket<C_AccountSettings>); // 2026-12-17 personal settings
        _handler.Add((ushort)MsgId.CAccountSettings, (s, p) => ((Server.ClientSession)s).HandleAccountSettings((C_AccountSettings)p));
        _onRecv.Add((ushort)MsgId.CMail, MakePacket<C_Mail>); // 2026-12-06 mailbox
        _onRecv.Add((ushort)MsgId.CNpcShop, MakePacket<C_NpcShop>); // 2026-12-06 Seria's NPC shop (gold)
        _handler.Add((ushort)MsgId.CNpcShop, (s, p) => ((Server.ClientSession)s).HandleNpcShop((C_NpcShop)p));
        _onRecv.Add((ushort)MsgId.CAuction, MakePacket<C_Auction>);
        _handler.Add((ushort)MsgId.CAuction, (s, p) => ((Server.ClientSession)s).HandleAuction((C_Auction)p));
        _onRecv.Add((ushort)MsgId.CTrade, MakePacket<C_Trade>); // 2026-12-06 1:1 trade
        _handler.Add((ushort)MsgId.CTrade, (s, p) => ((Server.ClientSession)s).HandleTrade((C_Trade)p));
        _handler.Add((ushort)MsgId.CMail, (s, p) => ((Server.ClientSession)s).HandleMail((C_Mail)p));
        _onRecv.Add((ushort)MsgId.CClaimWeapon, MakePacket<C_ClaimWeapon>);
        _handler.Add((ushort)MsgId.CClaimWeapon, (s, p) => ((Server.ClientSession)s).HandleClaimWeapon((C_ClaimWeapon)p));
        _onRecv.Add((ushort)MsgId.CRaidInterfere, MakePacket<C_RaidInterfere>); // 2026-12-06 Nabel 꿈의 간섭 (GameRoom_Interfere.cs)
        _handler.Add((ushort)MsgId.CRaidInterfere, (s, p) => ((Server.ClientSession)s).HandleRaidInterfere((C_RaidInterfere)p));
        _onRecv.Add((ushort)MsgId.CRaidCinematicSkip, MakePacket<C_RaidCinematicSkip>);
        _handler.Add((ushort)MsgId.CRaidCinematicSkip, (s, p) => ((Server.ClientSession)s).HandleCinematicSkip((C_RaidCinematicSkip)p));
        _onRecv.Add((ushort)MsgId.CChat, MakePacket<C_Chat>);
        _handler.Add((ushort)MsgId.CChat, (s, p) => ((Server.ClientSession)s).HandleChat((C_Chat)p));
        _onRecv.Add((ushort)MsgId.CChannelList, MakePacket<C_ChannelList>);
        _handler.Add((ushort)MsgId.CChannelList, PacketHandler.C_ChannelListHandler);
        _onRecv.Add((ushort)MsgId.CAppearance, MakePacket<C_Appearance>);
        _handler.Add((ushort)MsgId.CAppearance, (s, p) => ((Server.ClientSession)s).HandleAppearance((C_Appearance)p));
        _onRecv.Add((ushort)MsgId.CTownGate, MakePacket<C_TownGate>);
        _handler.Add((ushort)MsgId.CTownGate, (s, p) => ((Server.ClientSession)s).HandleTownGate((C_TownGate)p));
        _onRecv.Add((ushort)MsgId.CRaidLeave, MakePacket<C_RaidLeave>);
        _handler.Add((ushort)MsgId.CRaidLeave, (s, p) => ((Server.ClientSession)s).HandleRaidLeave((C_RaidLeave)p));
        _onRecv.Add((ushort)MsgId.CRaidClockResponse, MakePacket<C_RaidClockResponse>);
        _handler.Add((ushort)MsgId.CRaidClockResponse, (s, p) => ((Server.ClientSession)s).HandleRaidClockResponse((C_RaidClockResponse)p));
        _onRecv.Add((ushort)MsgId.CRaidHello, MakePacket<C_RaidHello>);
        _handler.Add((ushort)MsgId.CRaidHello, (s, p) => ((Server.ClientSession)s).HandleRaidHello((C_RaidHello)p));
        _onRecv.Add((ushort)MsgId.CRaidInput, MakePacket<C_RaidInput>);
        _handler.Add((ushort)MsgId.CRaidInput, (s, p) => ((Server.ClientSession)s).HandleRaidInput((C_RaidInput)p));
        _onRecv.Add((ushort)MsgId.CRaidProposal, MakePacket<C_RaidProposal>);
        _handler.Add((ushort)MsgId.CRaidProposal, (s, p) => ((Server.ClientSession)s).HandleRaidProposal((C_RaidProposal)p));
        _onRecv.Add((ushort)MsgId.CMove, MakePacket<C_Move>);
        _handler.Add((ushort)MsgId.CMove, PacketHandler.C_MoveHandler);
        _onRecv.Add((ushort)MsgId.CSkill, MakePacket<C_Skill>);
        _handler.Add((ushort)MsgId.CSkill, PacketHandler.C_SkillHandler);
        _onRecv.Add((ushort)MsgId.CSceneMove, MakePacket<C_SceneMove>);
        _handler.Add((ushort)MsgId.CSceneMove, PacketHandler.C_SceneMoveHandler);
        _onRecv.Add((ushort)MsgId.CJump, MakePacket<C_Jump>);
        _handler.Add((ushort)MsgId.CJump, PacketHandler.C_JumpHandler);
        _onRecv.Add((ushort)MsgId.CCollision, MakePacket<C_Collision>);
        _handler.Add((ushort)MsgId.CCollision, PacketHandler.C_CollisionHandler);
        _onRecv.Add((ushort)MsgId.CLogin, MakePacket<C_Login>);
        _handler.Add((ushort)MsgId.CLogin, PacketHandler.C_LoginHandler);
        _onRecv.Add((ushort)MsgId.CCreatePlayer, MakePacket<C_CreatePlayer>);
        _handler.Add((ushort)MsgId.CCreatePlayer, PacketHandler.C_CreatePlayerHandler);
        _onRecv.Add((ushort)MsgId.CEnterGame, MakePacket<C_EnterGame>);
        _handler.Add((ushort)MsgId.CEnterGame, PacketHandler.C_EnterGameHandler);
        _onRecv.Add((ushort)MsgId.CCreateRoom, MakePacket<C_CreateRoom>);
        _handler.Add((ushort)MsgId.CCreateRoom, PacketHandler.C_CreateRoomHandler);
        _onRecv.Add((ushort)MsgId.CCancelMatch, MakePacket<C_CancelMatch>);
        _handler.Add((ushort)MsgId.CCancelMatch, PacketHandler.C_CancelMatchHandler);
        _onRecv.Add((ushort)MsgId.CEnterParty, MakePacket<C_EnterParty>);
        _handler.Add((ushort)MsgId.CEnterParty, PacketHandler.C_EnterPartyHandler);
        _onRecv.Add((ushort)MsgId.CEquipItem, MakePacket<C_EquipItem>);
        _handler.Add((ushort)MsgId.CEquipItem, PacketHandler.C_EquipItemHandler);
        _onRecv.Add((ushort)MsgId.CUdpHello, MakePacket<C_UdpHello>);
        _handler.Add((ushort)MsgId.CUdpHello, PacketHandler.C_UdpHelloHandler);
        _onRecv.Add((ushort)MsgId.CUdpMove, MakePacket<C_UdpMove>);
        _handler.Add((ushort)MsgId.CUdpMove, PacketHandler.C_UdpMoveHandler);
        _onRecv.Add((ushort)MsgId.CSceneReady, MakePacket<C_SceneReady>);
        _handler.Add((ushort)MsgId.CSceneReady, PacketHandler.C_SceneReadyHandler);
        _onRecv.Add((ushort)MsgId.CChannelMove, MakePacket<C_ChannelMove>);
        _handler.Add((ushort)MsgId.CChannelMove, PacketHandler.C_ChannelMoveHandler);
    }

    public void OnRecvPacket(PacketSession session, ArraySegment<byte> buffer)
    {
        ushort count = 0;

        ushort size = BitConverter.ToUInt16(buffer.Array, buffer.Offset);
        count += 2;
        ushort id = BitConverter.ToUInt16(buffer.Array, buffer.Offset + count);
        count += 2;

        Action<PacketSession, ArraySegment<byte>, ushort> action = null;

        if (_onRecv.TryGetValue(id, out action))
        {
            action.Invoke(session, buffer, id);
        }
    }

    void MakePacket<T>(PacketSession session, ArraySegment<byte> buffer, ushort id) where T : IMessage, new()
    {
        if (session is Server.ClientSession client &&
            (client.MyPlayer?.Room?.UsesRaidCore == true || (client.RaidProtocolVersion > 0 && client.IsTransferring)) &&
            id != (ushort)MsgId.CAccountSettings && id != (ushort)MsgId.CRaidCinematicSkip && id != (ushort)MsgId.CRaidInterfere && id != (ushort)MsgId.CChat && id != (ushort)MsgId.CRaidLeave && id != (ushort)MsgId.CRaidClockResponse && id != (ushort)MsgId.CRaidInput && id != (ushort)MsgId.CRaidProposal && id != (ushort)MsgId.CSceneReady)
        {
            return;
        }

        // the settings set is the one large message; its own limit is AccountSettings.MaxBytes
        if (id >= (ushort)MsgId.CRaidHello && id != (ushort)MsgId.CAccountSettings && buffer.Count > 512)
        {
            session.Disconnect();
            return;
        }

        T pkt = new T();
        pkt.MergeFrom(buffer.Array, buffer.Offset + 4, buffer.Count - 4);

        if (CustomHandler != null)
        {
            CustomHandler.Invoke(session, pkt, id);
        }
        else
        {
            Action<PacketSession, IMessage> action = null;

            if (_handler.TryGetValue(id, out action))
            {
                action.Invoke(session, pkt);
            }
        }
    }

    public Action<PacketSession, IMessage> GetPacketHandler(ushort id)
    {
        Action<PacketSession, IMessage> action = null;

        if (_handler.TryGetValue(id, out action))
        {
            return action;
        }

        return null;
    }
}
