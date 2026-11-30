using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using StoneRift.Core;
using StoneRift.Core.Net;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// Playing with a friend on the same Wi-Fi or phone hotspot:
    /// one phone hosts, the other finds it in a list (or types its address) and joins.
    /// Each phone places the arena on the table itself and sees the match from its own side.
    /// </summary>
    public sealed partial class StoneRiftApp
    {
        MatchSession _session;
        TcpHost _tcpHost;
        LanBeacon _beacon;
        LanBrowser _browser;
        Task<TcpTransport> _connecting;
        string _hostAddress;
        int _hostPort;
        float _nextReconnect;
        string _lobbyStatus = "";
        string _manualAddress = "";
        string _playerName;
        Vector2 _lobbyScroll;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _multicastLock;
#endif

        const string NameKey = "player_name";

        Dictionary<string, int> DeckCards(string id) => new Dictionary<string, int>(ResolveDeck(id).Cards);

        void OpenLobby()
        {
            if (string.IsNullOrEmpty(_playerName)) _playerName = PlayerPrefs.GetString(NameKey, L("لاعب", "Player"));
            _mode = Mode.Lobby;
            _lobbyStatus = "";
            AcquireMulticastLock();
            try { if (_browser == null) _browser = new LanBrowser(); }
            catch (Exception e)
            {
                _lobbyStatus = L("تعذّر البحث عن مباريات قريبة. اكتب عنوان صديقك بدلًا من ذلك.", "Can't search for nearby matches. Type your friend's address instead.");
                Debug.LogWarning("[StoneRift] Discovery unavailable: " + e.Message);
            }
        }

        void HostMatch()
        {
            SaveName();
            EndSession();
            try { _tcpHost = new TcpHost(Protocol.DefaultPort); }
            catch (Exception) { _tcpHost = new TcpHost(0); } // Default port busy: let the system choose.
            try { _beacon = new LanBeacon(_playerName, _tcpHost.Port); }
            catch (Exception e) { Debug.LogWarning("[StoneRift] Could not announce the match: " + e.Message); }

            _session = MatchSession.CreateHost(_db, _playerName, DeckCards(_playerDeck), Environment.TickCount);
            Subscribe(_session);
            _lobbyStatus = L("بانتظار انضمام صديقك…", "Waiting for your friend to join…");
        }

        void JoinMatch(string address, int port)
        {
            SaveName();
            if (_session == null || _session.IsHost || _session.State == SessionState.Failed)
            {
                EndSession();
                _session = MatchSession.CreateGuest(_db, _playerName, DeckCards(_playerDeck));
                Subscribe(_session);
            }
            _hostAddress = address;
            _hostPort = port;
            _lobbyStatus = L($"جارٍ الاتصال بـ {address}…", $"Connecting to {address}…");
            Connect();
        }

        void Connect()
        {
            string address = _hostAddress;
            int port = _hostPort;
            _connecting = Task.Run(() => TcpTransport.Connect(address, port));
        }

        void Subscribe(MatchSession s)
        {
            s.Started += () =>
            {
                _game = s.Game;
                _beacon?.Dispose();
                _beacon = null;
                BeginPlaying();
                Say(L($"أنت ضد {s.OpponentName}. ", $"You vs {s.OpponentName}. ") + (_game.ActivePlayer == Me ? L("القرعة لصالحك، ابدأ!", "You won the toss. Your move!") : s.OpponentName + L(" يبدأ", " goes first")));
            };
            s.ActionApplied += (_, events) => _eventQueue.Enqueue(events);
            s.Rebuilt += () =>
            {
                _game = s.Game;
                _eventQueue.Clear();
                _needsSync = true;
                Say(L("عاد الاتصال، والمباراة متزامنة.", "Reconnected. The match is in sync."));
            };
            s.RequestRejected += e => Say(ErrorText(e));
        }

        /// <summary>Runs every frame: accepts connections, finishes connection attempts, reads messages, retries after a drop.</summary>
        void UpdateNetwork()
        {
            if (_session == null) return;

            if (_tcpHost != null && _tcpHost.TryAccept(out var incoming)) _session.Attach(incoming);

            if (_connecting != null && _connecting.IsCompleted)
            {
                if (_connecting.Status == TaskStatus.RanToCompletion) _session.Attach(_connecting.Result);
                else if (_mode == Mode.Lobby) _lobbyStatus = L("تعذّر الوصول إلى المباراة. تأكّدا أنكما على الشبكة نفسها.", "Couldn't reach the match. Make sure you're both on the same Wi-Fi.");
                _connecting = null;
            }

            _session.Poll();

            // The guest keeps trying to get back into a dropped match.
            if (!_session.IsHost && _session.State == SessionState.Reconnecting && _connecting == null &&
                _hostAddress != null && Time.time >= _nextReconnect)
            {
                _nextReconnect = Time.time + 3f;
                Connect();
            }

            if (_session.State == SessionState.Failed && _mode == Mode.Lobby) _lobbyStatus = _session.FailureReason ?? L("تعذّر الانضمام إلى المباراة", "Couldn't join the match");
        }

        void SaveName()
        {
            _playerName = string.IsNullOrWhiteSpace(_playerName) ? L("لاعب", "Player") : _playerName.Trim();
            PlayerPrefs.SetString(NameKey, _playerName);
        }

        /// <summary>Closes the match and everything networked.</summary>
        void EndSession()
        {
            _session?.Dispose();
            _session = null;
            _tcpHost?.Dispose();
            _tcpHost = null;
            _beacon?.Dispose();
            _beacon = null;
            _connecting = null;
            _hostAddress = null;
        }

        void BackToMenu()
        {
            StopAllCoroutines();
            EndSession();
            _browser?.Dispose();
            _browser = null;
            ReleaseMulticastLock();
            _game = null;
            _busy = _botRunning = false;
            _eventQueue.Clear();
            _mode = Mode.Menu;
            _placer.ResetPlacement();
            _placer.enabled = false;
        }

        void OnDestroy()
        {
            EndSession();
            _browser?.Dispose();
            ReleaseMulticastLock();
        }

        // ------------------------------------------------------------------ Android: receive broadcasts

        /// <summary>Many phones drop broadcast packets to save battery unless an app asks for them.</summary>
        void AcquireMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_multicastLock != null) return;
            try
            {
                var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
                var context = activity.Call<AndroidJavaObject>("getApplicationContext");
                var wifi = context.Call<AndroidJavaObject>("getSystemService", "wifi");
                _multicastLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "stonerift");
                _multicastLock.Call("acquire");
            }
            catch (Exception e) { Debug.LogWarning("[StoneRift] Multicast lock: " + e.Message); }
#endif
        }

        void ReleaseMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { _multicastLock?.Call("release"); } catch (Exception) { }
            _multicastLock = null;
#endif
        }

        // ------------------------------------------------------------------ screens

        void DrawLobby()
        {
            float w = Mathf.Min(VW - 40, 560), x = (VW - w) / 2, y = 60;
            GUI.Box(new Rect(0, 0, VW, VirtualHeight), GUIContent.none, _box);
            GUI.Label(new Rect(x, y, w, 50), T(L("العب مع صديق", "Play a friend")), _big);
            y += 60;
            GUI.Label(new Rect(x, y, w, 50), T(L("يجب أن تكونا على الشبكة نفسها، أو يشغّل أحدكما نقطة اتصال ويتصل بها الآخر.", "You must be on the same Wi-Fi, or one of you turns on a hotspot and the other joins it.")), _label);
            y += 70;

            GUI.Label(new Rect(x, y, w * 0.35f, 50), T(L("اسمك:", "Your name:")), _label);
            _playerName = GUI.TextField(new Rect(x + w * 0.35f, y, w * 0.65f, 50), _playerName ?? "", 20, UiSkin.Field);
            y += 60;
            GUI.Label(new Rect(x, y, w, 40), T(L("المجموعة: ", "Deck: ") + ResolveDeck(_playerDeck).Name), _label);
            y += 55;

            bool hosting = _session != null && _session.IsHost;
            if (hosting)
            {
                var addresses = NetInfo.LocalIPv4Addresses();
                string addr = addresses.Count > 0 ? string.Join(L("  أو  ", "  or  "), addresses.Select(a => a + ":" + _tcpHost.Port)) : "?";
                GUI.Label(new Rect(x, y, w, 50), T(L("مباراتك ظاهرة لأصدقائك القريبين.", "Your match is visible to nearby friends.")), _label);
                y += 50;
                GUI.Label(new Rect(x, y, w, 60), T(L("إن لم تظهر لديهم، فليكتبوا هذا العنوان:", "If they can't see it, they can type this address:")) + "\n" + addr, _label);
                y += 80;
            }
            else
            {
                GUI.backgroundColor = new Color(0.45f, 1f, 0.55f);
                if (GUI.Button(new Rect(x, y, w, 75), T(L("أنشئ مباراة ودع صديقك ينضم", "Host a match for your friend")), _button)) HostMatch();
                GUI.backgroundColor = Color.white;
                y += 90;

                GUI.Label(new Rect(x, y, w, 40), T(L("أو انضم إلى مباراة قريبة:", "Or join a nearby match:")), _label);
                y += 45;
                var hosts = _browser?.Hosts ?? new List<FoundHost>();
                float listH = 170;
                _lobbyScroll = GUI.BeginScrollView(new Rect(x, y, w, listH), _lobbyScroll, new Rect(0, 0, w - 20, Mathf.Max(listH, hosts.Count * 70)));
                if (hosts.Count == 0) GUI.Label(new Rect(0, 0, w - 20, 60), T(L("جارٍ البحث…", "Searching…")), _label);
                for (int i = 0; i < hosts.Count; i++)
                    if (GUI.Button(new Rect(0, i * 70, w - 20, 62), T(L("انضم إلى مباراة ", "Join ") + hosts[i].Name), _button))
                        JoinMatch(hosts[i].Address, hosts[i].Port);
                GUI.EndScrollView();
                y += listH + 10;

                GUI.Label(new Rect(x, y, w, 40), T(L("أو اكتب العنوان الظاهر لدى صديقك:", "Or type the address shown on your friend's phone:")), _label);
                y += 45;
                _manualAddress = GUI.TextField(new Rect(x, y, w * 0.68f, 60), _manualAddress, 40, UiSkin.Field);
                if (GUI.Button(new Rect(x + w * 0.7f, y, w * 0.3f, 60), T(L("انضم", "Join")), _button) && TryParseAddress(_manualAddress, out var host, out var port))
                    JoinMatch(host, port);
                y += 75;
            }

            if (!string.IsNullOrEmpty(_lobbyStatus)) GUI.Label(new Rect(x, y, w, 70), T(_lobbyStatus), _label);

            if (GUI.Button(new Rect(x, VirtualHeight - 95, w, 70), T(hosting ? L("إلغاء المباراة", "Cancel match") : L("رجوع", "Back")), _button))
            {
                if (hosting) { EndSession(); _lobbyStatus = ""; }
                else BackToMenu();
            }
        }

        static bool TryParseAddress(string text, out string host, out int port)
        {
            host = null;
            port = Protocol.DefaultPort;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Trim().Split(':');
            host = parts[0].Trim();
            if (parts.Length > 1 && !int.TryParse(parts[1], out port)) return false;
            return System.Net.IPAddress.TryParse(host, out _);
        }

        /// <summary>Shown over the match while the friend is away. Returns true when it covers the controls.</summary>
        bool DrawConnectionBanner()
        {
            if (_session == null || _session.State == SessionState.Playing) return false;
            float w = Mathf.Min(VW - 40, 520), x = (VW - w) / 2;
            var r = Ui(new Rect(x, VirtualHeight - 300, w, 220));
            GUI.Box(r, GUIContent.none, _box);
            string text;
            switch (_session.State)
            {
                case SessionState.Reconnecting:
                    text = _session.IsHost ? L($"انقطع الاتصال بـ {_session.OpponentName}. المباراة محفوظة، بانتظار عودته…", $"Lost connection to {_session.OpponentName}. The match is saved; waiting for them…")
                                           : L("انقطع الاتصال. المباراة محفوظة، جارٍ إعادة الاتصال…", "Connection lost. The match is saved; reconnecting…");
                    break;
                case SessionState.Ended: text = L($"غادر {OpponentName} المباراة", $"{OpponentName} left the match"); break;
                case SessionState.Failed: text = _session.FailureReason ?? L("حدثت مشكلة في الاتصال", "A connection problem occurred"); break;
                default: text = L("جارٍ الاتصال…", "Connecting…"); break;
            }
            GUI.Label(new Rect(x + 10, r.y + 15, w - 20, 110), T(text), _label);
            if (GUI.Button(new Rect(x + 30, r.y + 135, w - 60, 65), T(L("غادر المباراة", "Leave match")), _button)) BackToMenu();
            return true;
        }
    }
}
