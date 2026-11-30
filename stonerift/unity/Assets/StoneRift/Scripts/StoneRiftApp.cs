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

        Rect Ui(Rect r) { _uiRects.Add(r); return r; }
    }
}
