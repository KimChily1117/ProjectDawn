using Google.Protobuf.Protocol;

namespace Server
{
    // 2026-12-06 12-player alliance part B: Nabel 꿈의 간섭 (GameRoom_Interfere.cs). C_RaidInterfere action: 1 request entry into
    //  target_party's dungeon (leader), 2 accept the confirm window, 3 decline it / go back home as a guest.
    public partial class ClientSession
    {
        internal bool InterfereMove;                      // the pending S_SceneMove is a seat move (not a resume / town transfer)
        internal int InterfereHp = 1000, InterfereMp = 1000; // finalized HP / MP permille carried with the seat
        public void HandleRaidInterfere(C_RaidInterfere packet)
        {
            var room = MyPlayer?.Room;

            if (packet == null || room == null || IsTransferring || !room.UsesRaidCore || packet.Action < 1 || packet.Action > 3)
            {
                return;
            }

            room.Push(() => room.HandleInterfere(this, packet.Action, packet.TargetParty));
        }
    }
}
