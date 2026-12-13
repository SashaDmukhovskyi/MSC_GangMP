using System;
using MSCLoader;
using Steamworks;
using UnityEngine;

namespace GangMP
{
    // Scene-local. The game owns Steam initialization and callback dispatch.
    public sealed class LobbyMenu : MonoBehaviour
    {
        const string Protocol = "gangmp-menu-2";
        enum Page { Closed, Home, Invite, Pending, Room }
        Page page;
        string status = "";
        CSteamID room, owner;
        CallResult<LobbyCreated_t> created;
        CallResult<LobbyEnter_t> entered;
        Callback<GameLobbyJoinRequested_t> invite;
        float deadline;
        bool abandon;

        void Update()
        {
            if (ModLoader.CurrentScene != CurrentScene.MainMenu)
            {
                Destroy(gameObject);
                return;
            }
            if (page == Page.Pending && Time.realtimeSinceStartup > deadline)
                status = "Still waiting for Steam.";
            if (page == Page.Room) Try(link.Tick);
            if (page == Page.Room && Time.frameCount % 60 == 0)
                Try(delegate {
                    if (!SteamUser.BLoggedOn() || SteamMatchmaking.GetLobbyOwner(room) != owner)
                        Close("Host disconnected.");
                });
        }

        void Try(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                ModConsole.Print("[GangMP] " + ex);
                Close("Steam unavailable. Check the console.");
            }
        }

        void Close(string message)
        {
            abandon = false;
            page = message == "" ? Page.Closed : Page.Home;
            status = message;
            var previous = room;
            room = CSteamID.Nil;
            try
            {
                if (link != null) { link.Dispose(); link = null; }
                draft = "";
                if (created != null) created.Cancel();
                if (entered != null) entered.Cancel();
                if (invite != null) invite.Dispose();
                if (previous.IsValid()) SteamMatchmaking.LeaveLobby(previous);
            }
            catch (Exception ex) { ModConsole.Print("[GangMP] " + ex); }
            invite = null;
        }

        void OnDestroy() { Close(""); }

        void Begin(bool host)
        {
            if (!SteamUser.BLoggedOn()) { status = "Sign in to Steam first."; return; }
            status = "";
            if (host)
            {
                Pending();
                created = CallResult<LobbyCreated_t>.Create(OnCreated);
                created.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, 4));
            }
            else
            {
                page = Page.Invite;
                invite = Callback<GameLobbyJoinRequested_t>.Create(OnInvite);
            }
        }

        void Pending()
        {
            page = Page.Pending;
            deadline = Time.realtimeSinceStartup + 15;
        }

        void OnCreated(LobbyCreated_t data, bool failed)
        {
            Try(delegate {
                if (failed || data.m_eResult != EResult.k_EResultOK)
                { Close("Create failed: " + data.m_eResult); return; }
                room = new CSteamID(data.m_ulSteamIDLobby);
                if (abandon) { Close(""); return; }
                owner = SteamUser.GetSteamID();
                if (!SteamMatchmaking.SetLobbyData(room, "gangmp", Protocol))
                { Close("Could not configure lobby."); return; }
                link = new LobbyLink(room, owner);
                page = Page.Room;
            });
        }

        void OnInvite(GameLobbyJoinRequested_t data)
        {
            if (page != Page.Invite) return;
            Try(delegate {
                Pending();
                entered = CallResult<LobbyEnter_t>.Create(OnEntered);
                entered.Set(SteamMatchmaking.JoinLobby(data.m_steamIDLobby));
            });
        }

        void OnEntered(LobbyEnter_t data, bool failed)
        {
            Try(delegate {
                if (failed || data.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                { Close("Join failed: " + data.m_EChatRoomEnterResponse); return; }
                room = new CSteamID(data.m_ulSteamIDLobby);
                if (abandon) { Close(""); return; }
                if (SteamMatchmaking.GetLobbyData(room, "gangmp") != Protocol)
                { Close("Incompatible lobby."); return; }
                owner = SteamMatchmaking.GetLobbyOwner(room);
                link = new LobbyLink(room, owner);
                page = Page.Room;
            });
        }

        LobbyLink link;
        string draft = "";
        Vector2 scroll;
        int previousLines;
        void OnGUI()
        {
            if (ModLoader.CurrentScene != CurrentScene.MainMenu) return;
            var matrix = GUI.matrix;
            float scale = Mathf.Min(1f, Mathf.Min(Screen.height / 520f, Screen.width / 620f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float right = Screen.width / scale - Mathf.Max(112, Screen.width / scale * .12f);
            float top = (Screen.height / scale - 480) / 2;
            try
            {
                if (page == Page.Closed)
                {
                    if (GUI.Button(new Rect(right-190, top, 190, 42), abandon ? "WAITING FOR STEAM" : "MULTIPLAYER") && !abandon)
                        page = Page.Home;
                    return;
                }
                GUI.BeginGroup(new Rect(right - 380, top, 380, 480));
                try
                {
                    var color = GUI.color;
                    GUI.color = new Color(.055f,.08f,.1f,.97f);
                    GUI.DrawTexture(new Rect(0,0,380,480), Texture2D.whiteTexture);
                    GUI.color = new Color(1f,.76f,.22f);
                    GUI.DrawTexture(new Rect(0,0,380,4), Texture2D.whiteTexture);
                    GUI.Label(new Rect(16,12,350,24), "GANG MP     /     STEAM     /     0.0.2 DEV");
                    GUI.color = color;
                    if (page == Page.Room) Try(DrawRoom);
                    else if (page == Page.Home)
                    {
                        if (GUI.Button(new Rect(16,66,348,40), "HOST GAME   /   4 PLAYERS")) Try(delegate { Begin(true); });
                        if (GUI.Button(new Rect(16,116,348,40), "JOIN FRIEND")) Try(delegate { Begin(false); });
                    }
                    else GUI.Label(new Rect(16,70,348,80), page == Page.Invite
                        ? "Accept a GangMP invite in Steam (Shift+Tab)." : "Waiting for Steam...");
                    if (page != Page.Room) GUI.Label(new Rect(16,350,348,60), status);
                    if (GUI.Button(new Rect(16,430,348,34), page == Page.Room ? "LEAVE LOBBY" : "BACK"))
                    {
                        if (page == Page.Pending) { abandon = true; page = Page.Closed; }
                        else Close("");
                    }
                }
                finally { GUI.EndGroup(); }
            }
            finally { GUI.matrix = matrix; }
        }

        void DrawRoom()
        {
            int count = Math.Min(4, SteamMatchmaking.GetNumLobbyMembers(room));
            for (int i = 0; i < count; i++)
            {
                var id = SteamMatchmaking.GetLobbyMemberByIndex(room, i);
                GUI.Label(new Rect(16,40+i*23,262,22),
                    (id == owner ? "[HOST] " : "") + LobbyLink.Clean(SteamFriends.GetFriendPersonaName(id)));
                GUI.Label(new Rect(294,40+i*23,72,22), link.Latency(id));
            }
            GUI.Label(new Rect(16,134,348,22), "CHAT   [T]             P2P   TX " + link.Tx + "    RX " + link.Rx);
            string history = link.History;
            float height = Mathf.Max(110, GUI.skin.label.CalcHeight(new GUIContent(history), 320));
            if (previousLines != history.GetHashCode()) { scroll.y = height; previousLines = history.GetHashCode(); }
            scroll = GUI.BeginScrollView(new Rect(16,158,348,110), scroll, new Rect(0,0,320,height));
            GUI.Label(new Rect(0,0,320,height), history);
            GUI.EndScrollView();

            var e = Event.current;
            bool send = false;
            if (e.type == EventType.KeyDown)
            {
                bool focused = GUI.GetNameOfFocusedControl() == "GangMPChat";
                if (!focused && e.keyCode == KeyCode.T) { GUI.FocusControl("GangMPChat"); e.Use(); }
                else if (focused && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                { send = true; e.Use(); }
                else if (focused && e.keyCode == KeyCode.Escape) { GUI.FocusControl(null); e.Use(); }
            }
            GUI.SetNextControlName("GangMPChat");
            draft = GUI.TextField(new Rect(16,276,270,30), draft, 120);
            if (GUI.Button(new Rect(290,276,74,30), "SEND") || send)
            {
                link.Chat(draft);
                draft = "";
                GUI.FocusControl(null);
            }
            GUI.Label(new Rect(16,314,348,24), link.Status);
            GUI.Label(new Rect(16,338,348,24), "Lobby test only. World loading is disabled.");
            if (owner == SteamUser.GetSteamID())
            {
                if (GUI.Button(new Rect(16,380,160,36), "INVITE FRIEND"))
                    SteamFriends.ActivateGameOverlayInviteDialog(room);
                if (GUI.Button(new Rect(180,380,184,36), link.Testing ? "TESTING..." : "START GAME  [TEST]"))
                    link.StartTest();
            }
        }
    }
}
