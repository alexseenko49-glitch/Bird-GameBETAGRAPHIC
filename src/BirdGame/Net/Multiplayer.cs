using System;
using System.Collections.Generic;
using System.Numerics;

namespace BirdGame.Net
{
    /// <summary>
    /// Multiplayer configuration (0.2 Beta): player-hosted servers (LAN discovery + direct connect, see docs/MULTIPLAYER.md).
    /// There is no central server; Local Mode never touches the network.
    /// </summary>
    public static class MultiplayerConfig
    {
        /// <summary>Player-hosted servers exist since 0.2 Beta.</summary>
        public const bool ServersAvailable = true;
        /// <summary>Voice chat with other players is not implemented. The microphone is only used locally for NPC reactions.</summary>
        public const bool VoiceChatEnabled = false;
        public const int MaxPlayersPerSession = 16;
    }

    public sealed class ChatMessage
    {
        public string Sender;
        public string Text;
        public double Time;
        /// <summary>System messages (hints, achievements) are drawn in a different color.</summary>
        public bool System;
    }

    /// <summary>Snapshot of the local player that a networked session would replicate.</summary>
    public struct PlayerState
    {
        public string BirdId;
        public Vector3 Position;
        public float Yaw;
        public bool Flying;
    }

    /// <summary>
    /// Abstraction of a game session. LocalSession (the only implementation in the beta) keeps everything on this PC.
    /// A future NetworkSession would send chat and player states to a server.
    /// </summary>
    public interface INetworkSession : IDisposable
    {
        bool IsOnline { get; }
        string LocalPlayerName { get; }
        /// <summary>Messages received (for LocalSession: the local player's own messages).</summary>
        IReadOnlyList<ChatMessage> Messages { get; }
        event Action<ChatMessage> MessageReceived;
        void SendChat(string text, double time);
        void PostSystem(string text, double time);
        void UpdateLocalPlayer(PlayerState state);
        void Update(float dt);
    }

    /// <summary>Offline session: chat messages are only echoed into the local chat log. Nothing is sent anywhere.</summary>
    public sealed class LocalSession : INetworkSession
    {
        public const int MaxMessages = 60;
        public const int MaxLength = 120;
        readonly List<ChatMessage> _messages = new List<ChatMessage>();

        public LocalSession(string playerName) { LocalPlayerName = string.IsNullOrEmpty(playerName) ? "Bird" : playerName; }

        public bool IsOnline { get { return false; } }
        public string LocalPlayerName { get; private set; }
        public IReadOnlyList<ChatMessage> Messages { get { return _messages; } }
        public event Action<ChatMessage> MessageReceived;
        public PlayerState LastLocalState { get; private set; }

        public void SendChat(string text, double time)
        {
            if (text == null) return;
            text = text.Trim();
            if (text.Length == 0) return;
            if (text.Length > MaxLength) text = text.Substring(0, MaxLength);
            Add(new ChatMessage { Sender = LocalPlayerName, Text = text, Time = time });
        }

        public void PostSystem(string text, double time) { Add(new ChatMessage { Sender = null, Text = text, Time = time, System = true }); }

        /// <summary>Adds a message that arrived over the network (multiplayer chat log).</summary>
        public void Receive(ChatMessage m)
        {
            if (m == null || string.IsNullOrEmpty(m.Text)) return;
            if (m.Text.Length > MaxLength) m.Text = m.Text.Substring(0, MaxLength);
            Add(m);
        }

        void Add(ChatMessage m)
        {
            _messages.Add(m);
            if (_messages.Count > MaxMessages) _messages.RemoveAt(0);
            if (MessageReceived != null) MessageReceived(m);
        }

        public void UpdateLocalPlayer(PlayerState state) { LastLocalState = state; }
        public void Update(float dt) { }
        public void Dispose() { }
    }
}
