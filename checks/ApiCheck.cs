using Steamworks;
using HutongGames.PlayMaker;

// Compile only. Never include this type in the mod.
internal static class ApiCheck
{
    internal static void Check(CSteamID id, byte[] buffer, PlayMakerFSM machine)
    {
        SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, 4);
        SteamMatchmaking.JoinLobby(id);
        SteamNetworking.SendP2PPacket(id, buffer, (uint)buffer.Length, EP2PSend.k_EP2PSendReliable, 0);
        uint size;
        CSteamID sender;
        SteamNetworking.ReadP2PPacket(buffer, (uint)buffer.Length, out size, out sender, 0);
        FsmState state = machine.Fsm.ActiveState;
    }
}
