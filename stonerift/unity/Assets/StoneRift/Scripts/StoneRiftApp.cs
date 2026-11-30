using System.Collections;
using System.Collections.Generic;
using System.Linq;
using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// The whole app: menu, placing the arena, a match against the bot or a friend, touch and voice controls, and the HUD.
    /// Created automatically when the app starts, so the scene can be empty.
    /// Multiplayer screens and networking live in StoneRiftApp.Multiplayer.cs.
    /// </summary>
    public sealed partial class StoneRiftApp : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<StoneRiftApp>() == null) new GameObject("StoneRift").AddComponent<StoneRiftApp>();
        }

        enum Mode { Menu, Lobby, Decks, Scan, Playing }

        ArRig _rig;
        ArenaPlacer _placer;
        ArenaView _arena;
        VoiceInput _voice;
        CardDatabase _db;
        Game _game;
        IBot _bot;
        BotLevel _botLevel = BotLevel.Normal;
        Mode _mode = Mode.Menu;
        string _playerDeck = "magma_volt";

        int _selectedCreature = -1;
        int _selectedHandCard = -1;
        int _targetingTechnique = -1;
        bool _busy, _botRunning, _typing;
        string _typed = "";
        string _message = "";
        Vector2 _handScroll;
        string _loadError;

        /// <summary>This phone's player: 0 against the bot or as host, 1 when joining a friend.</summary>
        int Me => _session?.LocalPlayer ?? 0;
        int Opp => 1 - Me;
        bool VsBot => _session == null;
        string OpponentName => _session?.OpponentName ?? L("الحاسوب", "The computer");
        readonly Queue<List<GameEvent>> _eventQueue = new Queue<List<GameEvent>>();
        bool _needsSync;

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            Loc.Current = PlayerPrefs.GetString(LanguageKey, "Ar") == "En" ? Lang.En : Lang.Ar;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            gameObject.AddComponent<Sfx>();
            _voice = gameObject.AddComponent<VoiceInput>();
            _voice.Heard += OnHeard;

            try { _db = LoadDatabase(); }
            catch (System.Exception e) { _loadError = e.Message; Debug.LogException(e); }
            if (_db != null) LoadCustomDecks();
            if (_db != null)
                _voice.Init(_db.Cards.SelectMany(c => c.SpokenNames()));

            _rig = ArRig.Create();
            var arenaRoot = new GameObject("Arena Root").transform;
            _arena = ArenaView.Create(arenaRoot);
            _placer = gameObject.AddComponent<ArenaPlacer>();
            _placer.Rig = _rig;
            _placer.ArenaRoot = arenaRoot;
            _placer.IsOverUi = IsOverUi;
            _placer.enabled = false;
        }

        static CardDatabase LoadDatabase()
        {
            string cards = null, decks = null;
#if UNITY_EDITOR
            cards = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.stonerift.core/Data/cards.json")?.text;
            decks = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Packages/com.stonerift.core/Data/decks.json")?.text;
#endif
            cards = cards ?? Resources.Load<TextAsset>("StoneRiftData/cards")?.text;
            decks = decks ?? Resources.Load<TextAsset>("StoneRiftData/decks")?.text;
            if (cards == null || decks == null) throw new System.Exception("Card data is missing from the build.");
            return CardDatabase.FromJson(cards, decks);
        }

        void StartMatch()
        {
            var playerDeck = ResolveDeck(_playerDeck);
            string botDeck = BotDeckFor(playerDeck);
            int seed = System.Environment.TickCount;
            _game = Game.Create(_db.Expand(playerDeck), _db.Expand(_db.GetDeck(botDeck)), seed,
                name0: L("أنت", "You"), name1: L("الحاسوب", "The computer"));
            _bot = Bots.Create(_botLevel, seed ^ 0x5bd1);
            BeginPlaying();
            Say(_game.ActivePlayer == Me ? L("القرعة لصالحك، ابدأ!", "You won the toss. Your move!") : L("الحاسوب يبدأ", "The computer goes first"));
        }

        /// <summary>Shared by bot and friend matches once the Game exists.</summary>
        void BeginPlaying()
        {
            _selectedCreature = _selectedHandCard = _targetingTechnique = -1;
            _busy = _botRunning = false;
            _eventQueue.Clear();
            _mode = Mode.Playing;
            _placer.enabled = true;
            CreatureView.LocalPlayer = Me;
            // The arena is drawn with player 0 nearest; turn it round when this phone is player 1.
            _arena.transform.localRotation = Quaternion.Euler(0, Me == 0 ? 0 : 180, 0);
            _arena.Sync(_game);
        }

        // ------------------------------------------------------------------ frame loop

        void Update()
        {
            UpdateNetwork();
            UpdateScanner();
            ScreenFx.Alpha = Mathf.Max(0f, ScreenFx.Alpha - Time.unscaledDeltaTime * 3f);
            if (_mode != Mode.Playing || _game == null) return;
            if (!_placer.Placed)
            {
                // Nothing to animate until the arena is on the table; draw the current state once it is.
                _eventQueue.Clear();
                _needsSync = true;
                return;
            }
            if (_needsSync && !_busy)
            {
                _needsSync = false;
                _arena.Sync(_game);
            }

            if (!_busy && _eventQueue.Count > 0) StartCoroutine(Play(_eventQueue.Dequeue()));

            if (VsBot && _game.Phase == Phase.Main && _game.ActivePlayer == Opp && !_busy && !_botRunning)
                StartCoroutine(BotTurn());

            var input = TouchInput.Current;
            if (input.Tapped && !_busy && !IsOverUi(input.TapPosition) && _game.ActivePlayer == Me && _game.Phase == Phase.Main)
                HandleTap(input.TapPosition);

            foreach (var v in _arena.AllViews) v.SetSelected(v.InstanceId == _selectedCreature);
        }

        void HandleTap(Vector2 screenPos)
        {
            var ray = _rig.Cam.ScreenPointToRay(screenPos);
            CreatureView hit = null;
            if (Physics.Raycast(ray, out var info, 20f)) hit = info.collider.GetComponentInParent<CreatureView>();

            if (hit == null)
            {
                _selectedCreature = -1;
                return;
            }

            if (_targetingTechnique >= 0)
            {
                int technique = _targetingTechnique;
                _targetingTechnique = -1;
                Run(new UseTechnique { Player = Me, CardId = technique, TargetId = hit.InstanceId });
                return;
            }

            if (hit.Owner == Me)
            {
                _selectedCreature = _selectedCreature == hit.InstanceId ? -1 : hit.InstanceId;
                _selectedHandCard = -1;
                if (_selectedCreature >= 0) Say(hit.Def.Name + L(": المس أحد كائنات الخصم لتهاجمه", ": tap an enemy creature to attack it"));
            }
            else if (_selectedCreature >= 0)
            {
                Run(new Attack { Player = Me, AttackerId = _selectedCreature, TargetId = hit.InstanceId });
                _selectedCreature = -1;
            }
            else
            {
                Say(hit.Def.Name + ": " + hit.Def.Text);
            }
        }

        bool Run(GameAction action)
        {
            if (_busy) return false;
            if (_session != null)
            {
                // Both phones animate the move when the host confirms it (ActionApplied).
                var err = _session.Submit(action);
                if (err != ActionError.None) Say(ErrorText(err));
                return err == ActionError.None;
            }
            var r = _game.Execute(action);
            if (!r.Ok)
            {
                Say(ErrorText(r.Error));
                return false;
            }
            StartCoroutine(Play(r.Events));
            return true;
        }

        IEnumerator Play(List<GameEvent> events)
        {
            _busy = true;
            foreach (var e in events)
            {
                Narrate(e);
                yield return _arena.Animate(e, _game);
            }
            _arena.Sync(_game);
            if (_selectedCreature >= 0 && _game.FindCreature(_selectedCreature) == null) _selectedCreature = -1;
            if (_selectedHandCard >= 0 && !_game.Players[Me].Hand.Any(c => c.InstanceId == _selectedHandCard)) _selectedHandCard = -1;
            _busy = false;
        }

        IEnumerator BotTurn()
        {
            _botRunning = true;
            yield return new WaitForSeconds(0.8f);
            for (int i = 0; i < 40 && _game.Phase == Phase.Main && _game.ActivePlayer == Opp; i++)
            {
                var action = _bot.ChooseAction(_game, Opp);
                if (action == null) break;
                var r = _game.Execute(action);
                if (!r.Ok) { _game.Execute(new EndTurn { Player = Opp }); break; }
                yield return Play(r.Events);
                yield return new WaitForSeconds(action is EndTurn ? 0.1f : 0.55f);
            }
            _botRunning = false;
        }

        // ------------------------------------------------------------------ voice

        void OnHeard(List<string> guesses)
        {
            if (_game == null || _mode != Mode.Playing) return;
            if (_game.ActivePlayer != Me || _busy || (_session?.AwaitingHost ?? false)) { Say(L("انتظر حتى يحين دورك", "Wait for your turn")); return; }

            VoiceCommand first = null;
            foreach (var g in guesses)
            {
                var cmd = VoiceCommandParser.Parse(_game, Me, g);
                first = first ?? cmd;
                var action = cmd.ToAction(Me);
                if (action != null && _game.Validate(action) == ActionError.None)
                {
                    Say("«" + g + "»");
                    Run(action);
                    return;
                }
            }
            var fallback = first?.ToAction(Me);
            if (fallback != null) Say(ErrorText(_game.Validate(fallback)));
            else Say("«" + guesses[0] + "»: " + (first?.Problem ?? L("لم أفهم", "I didn't understand")));
        }

        // ------------------------------------------------------------------ text

        void Say(string text) => _message = text;

        string Name(int? instanceId)
        {
            if (!instanceId.HasValue) return "";
            var c = _game.FindCard(instanceId.Value);
            return c == null ? "" : c.Def.Name.Split('،')[0];
        }

        void Narrate(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.TurnStarted: Say(e.Player == Me ? L("دورك!", "Your turn!") : L("دور ", "Turn: ") + OpponentName + "…"); break;
                case GameEventType.CreatureSummoned: Say(Name(e.Target) + L(" يدخل الحلبة", " enters the arena")); break;
                case GameEventType.AttackDeclared:
                    Say(Name(e.Source) + L(" يهاجم ", " attacks ") + (e.Target.HasValue ? Name(e.Target) : (e.Player == Me ? OpponentName + L(" مباشرةً", " directly") : L("أنت مباشرةً", "you directly"))));
                    break;
                case GameEventType.TrapTriggered: Say(L("فخ! ", "Trap! ") + Name(e.Source)); break;
                case GameEventType.CreatureDestroyed: Say(Name(e.Target) + L(" تحطّم", " is destroyed")); break;
                case GameEventType.TechniqueUsed: Say(L("تقنية: ", "Technique: ") + Name(e.Source)); break;
                case GameEventType.FieldPlayed: Say(L("تغيّرت الحلبة: ", "The arena changes: ") + Name(e.Source)); break;
                case GameEventType.CreatureFrozen: Say(Name(e.Target) + L(" تجمّد", " is frozen")); break;
                case GameEventType.GameOver: Say(e.Player == Me ? L("فزت!", "You win!") : L("خسرت هذه المرة", "You lost this time")); break;
            }
        }

        static string ErrorText(ActionError e)
        {
            switch (e)
            {
                case ActionError.NotYourTurn: return L("ليس دورك", "It's not your turn");
                case ActionError.NotEnoughEnergy: return L("طاقتك لا تكفي", "Not enough energy");
                case ActionError.NoFreeSlot: return L("لا توجد خانة فارغة", "No free slot");
                case ActionError.NoAttacksOnFirstTurn: return L("لا هجوم في الدور الأول من المباراة", "No attacks on the first turn of the match");
                case ActionError.SummonedThisTurn: return L("استُدعي هذا الكائن للتو؛ يستطيع الهجوم في الدور القادم", "Just summoned; it can attack next turn");
                case ActionError.AlreadyAttacked: return L("هاجم هذا الكائن بالفعل في هذا الدور", "This creature has already attacked this turn");
                case ActionError.InGuardPosition: return L("الكائن في وضع الدفاع؛ غيّر وضعه أولًا", "It is in guard position; switch it first");
                case ActionError.Frozen: return L("الكائن متجمّد", "The creature is frozen");
                case ActionError.TargetProtected: return L("هذا الكائن محميّ في هذا الدور", "That creature is protected this turn");
                case ActionError.MustAttackCreaturesFirst: return L("يجب أن تهاجم كائنات الخصم أولًا", "You must attack the opponent's creatures first");
                case ActionError.AlreadyChangedPosition: return L("غيّرت وضعه بالفعل في هذا الدور", "You already changed its position this turn");
                case ActionError.AlreadyInPosition: return L("إنه في هذا الوضع أصلًا", "It is already in that position");
                case ActionError.TargetRequired: return L("اختر هدفًا", "Choose a target");
                case ActionError.InvalidTarget: return L("هذا الهدف غير صالح", "That target is not valid");
                case ActionError.NothingToRevive: return L("لم يتحطّم أيّ من كائناتك بعد", "None of your creatures has been destroyed yet");
                case ActionError.GameOver: return L("انتهت المباراة", "The match is over");
                default: return e.ToString();
            }
        }

        static string TypeName(CardType t) =>
            t == CardType.Creature ? L("كائن", "Creature") : t == CardType.Technique ? L("تقنية", "Technique") : t == CardType.Trap ? L("فخ", "Trap") : L("حلبة", "Field");

        // ------------------------------------------------------------------ HUD (IMGUI keeps it asset-free)

        const float VirtualHeight = 900f;
        float _ui = 1f;
        float VW => Screen.width / _ui;
        readonly List<Rect> _uiRects = new List<Rect>();
        GUIStyle _label, _big, _button, _card, _box;

        bool IsOverUi(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x / _ui, (Screen.height - screenPos.y) / _ui);
            return _uiRects.Any(r => r.Contains(p));
        }

        static string T(string s) => ArabicShaper.Fix(s);
        /// <summary>The Arabic (فصحى) or English wording, by the chosen interface language.</summary>
        static string L(string ar, string en) => Loc.Pick(ar, en);
        const string LanguageKey = "stonerift.language";

        void Styles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            _label.normal.textColor = Color.white;
            _big = new GUIStyle(_label) { fontSize = 34, fontStyle = FontStyle.Bold };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 20, wordWrap = true };
            _card = new GUIStyle(GUI.skin.button) { fontSize = 15, wordWrap = true, alignment = TextAnchor.UpperCenter, padding = new RectOffset(4, 4, 6, 4) };
            _box = new GUIStyle(GUI.skin.box);
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0, 0, 0, 0.55f));
            bg.Apply();
            _box.normal.background = bg;
        }

        Rect Ui(Rect r) { _uiRects.Add(r); return r; }

        void OnGUI()
        {
            Styles();
            if (ScreenFx.Alpha > 0.01f && Event.current.type == EventType.Repaint)
            {
                var old = GUI.color;
                GUI.color = new Color(ScreenFx.Color.r, ScreenFx.Color.g, ScreenFx.Color.b, ScreenFx.Alpha);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
            }
            _ui = Screen.height / VirtualHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(_ui, _ui, 1));
            if (Event.current.type == EventType.Layout) _uiRects.Clear();

            if (_loadError != null)
            {
                GUI.Label(new Rect(20, 300, VW - 40, 200), "Error: " + _loadError, _label);
                return;
            }
            if (_mode == Mode.Menu) { DrawMenu(); return; }
            if (_mode == Mode.Lobby) { DrawLobby(); return; }
            if (_mode == Mode.Decks) { DrawDeckBuilder(); return; }
            if (_mode == Mode.Scan) { DrawScanner(); return; }
            if (!_placer.Placed) { DrawPlacement(); return; }

            DrawTopBar();
            if (_game.Phase == Phase.GameOver) { DrawGameOver(); return; }
            if (DrawConnectionBanner()) return;
            DrawActions();
            DrawHand();
        }

        void DrawMenu()
        {
            float w = Mathf.Min(VW - 40, 520), x = (VW - w) / 2;
            GUI.Box(new Rect(0, 0, VW, VirtualHeight), GUIContent.none, _box);
            GUI.Label(new Rect(x, 40, w, 60), "STONERIFT", _big);
            GUI.Label(new Rect(x, 100, w, 40), T(L("ستون ريفت: صدع الحجر", "StoneRift")), _big);
            GUI.Label(new Rect(x, 160, w, 40), T(L("اختر مجموعتك:", "Choose your deck:")), _label);
            float y = 205 + DrawDeckChooser(x, 205, w) + 8;

            string[] levels = { L("سهل", "Easy"), L("متوسط", "Normal"), L("صعب", "Hard") };
            float lw = w / 3f;
            for (int i = 0; i < 3; i++)
            {
                GUI.backgroundColor = (int)_botLevel == i ? new Color(1f, 0.8f, 0.3f) : Color.white;
                if (GUI.Button(new Rect(x + i * lw, y, lw - 6, 45), T(levels[i]), _button)) _botLevel = (BotLevel)i;
            }
            y += 52;
            GUI.backgroundColor = new Color(0.4f, 1f, 0.5f);
            if (GUI.Button(new Rect(x, y, w, 70), T(L("مباراة ضد الحاسوب", "Play vs computer")), _button)) StartMatch();
            y += 82;
            GUI.backgroundColor = new Color(0.45f, 0.8f, 1f);
            if (GUI.Button(new Rect(x, y, w, 75), T(L("العب مع صديق (الشبكة نفسها)", "Play a friend (same Wi-Fi)")), _button)) OpenLobby();
            y += 87;
            GUI.backgroundColor = new Color(0.85f, 0.7f, 1f);
            if (GUI.Button(new Rect(x, y, w, 60), T(L("جرّب البطاقات المطبوعة", "Try printed cards")), _button)) OpenScanner();
            GUI.backgroundColor = Color.white;
            y += 68;
            if (GUI.Button(new Rect(x, y, w / 2 - 4, 50), T(CreatureAudio.Muted ? L("الأصوات: مغلقة", "Sound: off") : L("الأصوات: مفعّلة", "Sound: on")), _button))
            {
                CreatureAudio.Muted = !CreatureAudio.Muted;
                AudioListener.volume = CreatureAudio.Muted ? 0f : 1f;
            }
            // Shown in the other language, so a player who can't read the current one can still find it.
            if (GUI.Button(new Rect(x + w / 2 + 4, y, w / 2 - 4, 50), Loc.IsArabic ? "English" : T("العربية"), _button))
            {
                Loc.Current = Loc.IsArabic ? Lang.En : Lang.Ar;
                PlayerPrefs.SetString(LanguageKey, Loc.Current.ToString());
                PlayerPrefs.Save();
                _voice?.ApplyLanguage();
            }
        }

        void DrawPlacement()
        {
            float w = VW - 40;
            var panel = Ui(new Rect(20, 40, w, 170));
            GUI.Box(panel, GUIContent.none, _box);
            string text = !string.IsNullOrEmpty(_rig.Status) ? _rig.Status
                : _placer.HasTarget ? L("المس الشاشة لتضع الحلبة هنا", "Tap the screen to place the arena here")
                : L("وجّه الكاميرا نحو الطاولة وحرّك الهاتف ببطء حتى تظهر الدائرة", "Point the camera at the table and move the phone slowly until the circle appears");
            GUI.Label(new Rect(30, 50, w - 20, 100), T(text), _label);
            if (!_rig.Fallback && GUI.Button(Ui(new Rect(20 + w / 2 - 150, 150, 300, 50)), T(L("العب دون واقع معزّز", "Play without AR")), _button))
                _rig.EnableFallback("");
        }

        void DrawTopBar()
        {
            var bar = Ui(new Rect(0, 0, VW, 92));
            GUI.Box(bar, GUIContent.none, _box);
            var me = _game.Players[Me];
            var bot = _game.Players[Opp];
            float third = VW / 3;
            GUI.Label(new Rect(0, 4, third, 44), T(L($"أنت: {me.Life}", $"You: {me.Life}")) , _label);
            GUI.Label(new Rect(0, 44, third, 40), T(L($"طاقة {me.Energy}/{me.MaxEnergy}  مجموعة {me.Deck.Count}", $"Energy {me.Energy}/{me.MaxEnergy}  Deck {me.Deck.Count}")), _label);
            string turn = _game.Phase == Phase.GameOver ? L("انتهت", "Over") : _game.ActivePlayer == Me ? L("دورك", "Your turn") : L("دور ", "Turn: ") + OpponentName;
            GUI.Label(new Rect(third, 4, third, 44), T(turn), _big);
            GUI.Label(new Rect(third * 2, 4, third, 44), T($"{OpponentName}: {bot.Life}"), _label);
            GUI.Label(new Rect(third * 2, 44, third, 40), T(L($"طاقة {bot.Energy}/{bot.MaxEnergy}  يد {bot.Hand.Count}", $"Energy {bot.Energy}/{bot.MaxEnergy}  Hand {bot.Hand.Count}")), _label);

            var msg = !string.IsNullOrEmpty(_voice.Status) && (_voice.Listening || _voice.Thinking) ? _voice.Status : _message;
            if (!string.IsNullOrEmpty(msg))
            {
                var r = Ui(new Rect(10, 96, VW - 20, 56));
                GUI.Box(r, GUIContent.none, _box);
                GUI.Label(r, T(msg), _label);
            }
        }

        void DrawGameOver()
        {
            float w = Mathf.Min(VW - 40, 500), x = (VW - w) / 2;
            var r = Ui(new Rect(x, 280, w, 300));
            GUI.Box(r, GUIContent.none, _box);
            GUI.Label(new Rect(x, 300, w, 80), T(_game.Winner == Me ? L("فزت!", "You win!") : L("خسرت", "You lost")), _big);
            if (VsBot && GUI.Button(new Rect(x + 30, 400, w - 60, 70), T(L("مباراة جديدة", "New match")), _button)) StartMatch();
            if (GUI.Button(new Rect(x + 30, 485, w - 60, 70), T(L("القائمة", "Menu")), _button)) BackToMenu();
        }

        void DrawActions()
        {
            float y = VirtualHeight - 290, h = 80;
            var area = Ui(new Rect(0, y - 10, VW, h + 20));
            GUI.Box(area, GUIContent.none, _box);
            bool myTurn = _game.ActivePlayer == Me && !_busy && !(_session?.AwaitingHost ?? false);
            GUI.enabled = myTurn;

            var hand = _game.Players[Me].Hand.FirstOrDefault(c => c.InstanceId == _selectedHandCard);
            var creature = _selectedCreature >= 0 ? _game.FindCreature(_selectedCreature) : null;

            if (_typing)
            {
                GUI.enabled = true;
                _typed = GUI.TextField(new Rect(10, y, VW - 230, h), _typed, _button);
                if (GUI.Button(new Rect(VW - 215, y, 100, h), T(L("نفّذ", "Go")), _button) && _typed.Trim().Length > 0)
                {
                    OnHeard(new List<string> { _typed });
                    _typed = "";
                    _typing = false;
                }
                if (GUI.Button(new Rect(VW - 110, y, 100, h), T(L("إلغاء", "Cancel")), _button)) _typing = false;
            }
            else if (_targetingTechnique >= 0)
            {
                GUI.Label(new Rect(10, y, VW - 140, h), T(L("المس الكائن الذي تريد استخدام التقنية عليه", "Tap the creature to use the technique on")), _label);
                if (GUI.Button(new Rect(VW - 125, y, 115, h), T(L("إلغاء", "Cancel")), _button)) _targetingTechnique = -1;
            }
            else if (hand != null)
            {
                var def = hand.Def;
                var buttons = new List<(string, GameAction)>();
                switch (def.Type)
                {
                    case CardType.Creature:
                        buttons.Add((L("استدعاء للهجوم", "Summon: attack"), new SummonCreature { Player = Me, CardId = hand.InstanceId, Position = Position.Attack }));
                        buttons.Add((L("استدعاء للدفاع", "Summon: guard"), new SummonCreature { Player = Me, CardId = hand.InstanceId, Position = Position.Guard }));
                        break;
                    case CardType.Trap: buttons.Add((L("ضع الفخ", "Set trap"), new SetTrap { Player = Me, CardId = hand.InstanceId })); break;
                    case CardType.Field: buttons.Add((L("فعّل الحلبة", "Play field"), new PlayField { Player = Me, CardId = hand.InstanceId })); break;
                    case CardType.Technique: buttons.Add((L("استخدم", "Use"), new UseTechnique { Player = Me, CardId = hand.InstanceId })); break;
                }
                float bw = (VW - 20) / (buttons.Count + 1);
                for (int i = 0; i < buttons.Count; i++)
                {
                    var (label, action) = buttons[i];
                    if (!GUI.Button(new Rect(10 + i * bw, y, bw - 8, h), T(label), _button)) continue;
                    if (action is UseTechnique cs && Game.TechniqueNeedsTarget(def))
                    {
                        var err = _game.Validate(new UseTechnique { Player = Me, CardId = cs.CardId, TargetId = -1 });
                        if (err == ActionError.NotEnoughEnergy) Say(ErrorText(err));
                        else { _targetingTechnique = cs.CardId; Say(L("المس الهدف", "Tap the target")); }
                    }
                    else Run(action);
                    _selectedHandCard = -1;
                }
                if (GUI.Button(new Rect(10 + buttons.Count * bw, y, bw - 8, h), T(L("إلغاء", "Cancel")), _button)) _selectedHandCard = -1;
            }
            else if (creature != null)
            {
                float bw = (VW - 20) / 3;
                if (GUI.Button(new Rect(10, y, bw - 8, h), T(L("هجوم مباشر", "Direct attack")), _button))
                    Run(new Attack { Player = Me, AttackerId = creature.InstanceId });
                if (GUI.Button(new Rect(10 + bw, y, bw - 8, h), T(creature.Position == Position.Attack ? L("وضع الدفاع", "Guard") : L("وضع الهجوم", "Attack stance")), _button))
                    Run(new ChangePosition { Player = Me, CreatureId = creature.InstanceId });
                if (GUI.Button(new Rect(10 + bw * 2, y, bw - 8, h), T(L("إلغاء", "Cancel")), _button)) _selectedCreature = -1;
            }
            else
            {
                float bw = (VW - 20) / 4;
                GUI.backgroundColor = _voice.Listening ? new Color(1f, 0.35f, 0.35f) : _voice.Ready ? new Color(1f, 0.85f, 0.4f) : new Color(0.7f, 0.7f, 0.7f);
                string micLabel = _voice.Listening ? L("انتهيت", "Done") : _voice.Thinking ? L("أفكّر…", "Thinking…") : L("تحدّث", "Speak");
                if (GUI.Button(new Rect(10, y, bw * 1.5f - 8, h), T(micLabel), _button))
                {
                    _voice.Toggle();
                    if (!_voice.Listening && !_voice.Thinking) Say(_voice.Status);
                }
                GUI.backgroundColor = Color.white;
                if (GUI.Button(new Rect(10 + bw * 1.5f, y, bw * 0.75f - 8, h), T(L("اكتب", "Type")), _button)) _typing = true;
                if (GUI.Button(new Rect(10 + bw * 2.25f, y, bw - 8, h), T(L("إنهاء الدور", "End turn")), _button)) Run(new EndTurn { Player = Me });
                GUI.enabled = true;
                if (GUI.Button(new Rect(10 + bw * 3.25f, y, bw * 0.75f - 8, h), T(L("نقل الحلبة", "Move arena")), _button)) _placer.ResetPlacement();
            }
            GUI.enabled = true;
        }

        void DrawHand()
        {
            float h = 190, y = VirtualHeight - h;
            var area = Ui(new Rect(0, y, VW, h));
            GUI.Box(area, GUIContent.none, _box);
            var me = _game.Players[Me];
            const float cw = 125, gap = 8;
            float contentW = Mathf.Max(VW, me.Hand.Count * (cw + gap) + gap);
            _handScroll = GUI.BeginScrollView(new Rect(0, y + 5, VW, h - 5), _handScroll, new Rect(0, 0, contentW, h - 25));
            for (int i = 0; i < me.Hand.Count; i++)
            {
                var c = me.Hand[i];
                var def = c.Def;
                bool affordable = def.Cost <= me.Energy;
                GUI.backgroundColor = Color.Lerp(CreatureView.FactionColor(def.Faction), Color.white, _selectedHandCard == c.InstanceId ? 0.7f : 0.25f);
                GUI.enabled = _game.ActivePlayer == Me && !_busy;
                string stats = def.Type == CardType.Creature ? $"{def.Attack} / {def.Defense}" : T(TypeName(def.Type));
                string text = T(def.Name.Split('،')[0]) + "\n" + T(L($"طاقة {def.Cost}", $"Energy {def.Cost}")) + "\n" + stats;
                var content = new GUIContent(text, T(def.Text));
                var style = new GUIStyle(_card);
                style.normal.textColor = affordable ? Color.white : new Color(1, 1, 1, 0.45f);
                if (GUI.Button(new Rect(gap + i * (cw + gap), 0, cw, h - 30), content, style))
                {
                    _selectedHandCard = _selectedHandCard == c.InstanceId ? -1 : c.InstanceId;
                    _selectedCreature = -1;
                    if (_selectedHandCard >= 0) Say(def.Name + ": " + def.Text);
                }
            }
            GUI.EndScrollView();
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
        }
    }
}
