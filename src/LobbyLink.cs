using System;
using System.Collections.Generic;
using System.Text;
using Steamworks;
using UnityEngine;

namespace GangMP
{
    internal sealed class LobbyLink : IDisposable
    {
        const int Channel = 4721;
        sealed class Peer
        {
            public int Ping = -1;
            public float Last = -100, Sent;
            public string Token;
            public bool Ack;
        }
        readonly Dictionary<CSteamID, Peer> peers = new Dictionary<CSteamID, Peer>();
        readonly byte[] buffer = new byte[1024];
        readonly CSteamID room, owner, me;
        readonly string prefix;
        readonly Callback<P2PSessionRequest_t> requests;
        readonly List<string> lines = new List<string>();
        float next, deadline;
        string test;
        public int Tx, Rx;
        public string Status = "Network test only - no world loading.";
        public string History { get { return string.Join("\n", lines.ToArray()); } }
        public bool Testing { get { return test != null; } }

        public LobbyLink(CSteamID lobby, CSteamID host)
        {
            room = lobby;
            owner = host;
            me = SteamUser.GetSteamID();
            prefix = "G2/" + room.m_SteamID + "/";
            requests = Callback<P2PSessionRequest_t>.Create(OnRequest);
        }

        bool Member(CSteamID id)
        {
            for (int i = 0; i < SteamMatchmaking.GetNumLobbyMembers(room); i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(room, i) == id) return true;
            return false;
        }

        void OnRequest(P2PSessionRequest_t request)
        {
            if (Member(request.m_steamIDRemote))
                SteamNetworking.AcceptP2PSessionWithUser(request.m_steamIDRemote);
        }

        public void Dispose()
        {
            requests.Dispose();
            foreach (var id in peers.Keys) SteamNetworking.CloseP2PChannelWithUser(id, Channel);
        }

        bool Send(CSteamID id, string message, bool reliable)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(prefix + message);
            if (!SteamNetworking.SendP2PPacket(id, bytes, (uint)bytes.Length,
                reliable ? EP2PSend.k_EP2PSendReliable : EP2PSend.k_EP2PSendUnreliable, Channel)) return false;
            Tx++;
            return true;
        }

        public string Latency(CSteamID id)
        {
            if (id == me) return "YOU";
            Peer p;
            return peers.TryGetValue(id, out p) && Time.realtimeSinceStartup - p.Last < 6
                ? p.Ping + " ms" : "...";
        }

        void Refresh(float now)
        {
            foreach (var id in new List<CSteamID>(peers.Keys))
                if (!Member(id))
                {
                    SteamNetworking.CloseP2PChannelWithUser(id, Channel);
                    peers.Remove(id);
                    CancelTest();
                }
            for (int i = 0; i < SteamMatchmaking.GetNumLobbyMembers(room); i++)
            {
                var id = SteamMatchmaking.GetLobbyMemberByIndex(room, i);
                if (id == me || !id.IsValid()) continue;
                if (!peers.ContainsKey(id)) { peers.Add(id, new Peer()); CancelTest(); }
                var p = peers[id];
                p.Sent = now;
                p.Token = Guid.NewGuid().ToString("N");
                Send(id, "P" + p.Token, false);
            }
        }

        void CancelTest()
        {
            if (Testing) Status = "Players changed. Retry the test.";
            test = null;
        }

        public void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= next) { Refresh(now); next = now + 2; }
            if (Testing && now > deadline) { test = null; Status = "Start test timed out."; }
            for (int i = 0; i < 32; i++)
            {
                uint size;
                CSteamID from;
                if (!SteamNetworking.ReadP2PPacket(buffer, (uint)buffer.Length, out size, out from, Channel)) break;
                Peer p;
                if (size > buffer.Length || !peers.TryGetValue(from, out p) || !Member(from)) continue;
                string raw = Encoding.UTF8.GetString(buffer, 0, (int)size);
                if (!raw.StartsWith(prefix, StringComparison.Ordinal) || raw.Length <= prefix.Length + 1) continue;
                string body = raw.Substring(prefix.Length + 1);
                Rx++;
                switch (raw[prefix.Length])
                {
                    case 'P': if (body.Length == 32) Send(from, "R" + body, false); break;
                    case 'R':
                        if (body == p.Token)
                        {
                            p.Token = null;
                            p.Last = now;
                            p.Ping = Mathf.RoundToInt((now - p.Sent) * 1000);
                        }
                        break;
                    case 'C': if (body.Length <= 120) AddLine(from, body); break;
                    case 'S':
                        if (from == owner && body.Length == 32)
                            Status = Send(owner, "A" + body, true) ? "Start test received. Reply sent." : "Reply failed.";
                        break;
                    case 'A':
                        if (me != owner || body != test) break;
                        p.Ack = true;
                        if (AllReady())
                        {
                            Status = "Start test OK - all guests replied.";
                            test = null;
                            foreach (var id in peers.Keys) Send(id, "Dok", true);
                        }
                        break;
                    case 'D': if (from == owner && body == "ok") Status = "Start test OK - all guests replied."; break;
                }
            }
        }

        bool AllReady()
        {
            if (peers.Count + 1 != SteamMatchmaking.GetNumLobbyMembers(room)) return false;
            foreach (var pair in peers) if (!pair.Value.Ack || !Member(pair.Key)) return false;
            return true;
        }

        public void StartTest()
        {
            if (Testing || me != owner) return;
            if (peers.Count == 0 || peers.Count + 1 != SteamMatchmaking.GetNumLobbyMembers(room))
            { Status = "Wait for a guest to connect."; return; }
            test = Guid.NewGuid().ToString("N");
            deadline = Time.realtimeSinceStartup + 10;
            Status = "Waiting for replies...";
            foreach (var pair in peers)
            {
                pair.Value.Ack = false;
                Send(pair.Key, "S" + test, true);
            }
        }

        public static string Clean(string s)
        {
            return s.Replace('<', '(').Replace('>', ')').Replace('\n', ' ').Replace('\r', ' ');
        }

        void AddLine(CSteamID id, string text)
        {
            lines.Add(Clean(SteamFriends.GetFriendPersonaName(id) + ": " + text));
            if (lines.Count > 30) lines.RemoveAt(0);
        }

        public void Chat(string text)
        {
            text = text.Trim();
            if (text.Length == 0 || text.Length > 120) return;
            AddLine(me, text);
            foreach (var id in peers.Keys)
                if (Member(id) && !Send(id, "C" + text, true)) Status = "Chat send failed.";
        }
    }
}
