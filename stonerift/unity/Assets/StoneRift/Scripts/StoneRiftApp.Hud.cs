using System.Collections.Generic;
using System.Linq;
using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// Every screen, drawn with IMGUI in the StoneRift look (see <see cref="UiSkin"/>):
    /// the main menu with the deck's lead creature turning on a rock, the match screen with both players'
    /// panels and a fanned hand of real card faces, the card close-up, and the victory screen.
    /// All sizes are in a virtual 900-pixel-high screen.
    /// </summary>
    public sealed partial class StoneRiftApp
    {
        enum MenuPage { Home, Decks }

        MenuPage _menuPage = MenuPage.Home;
        MenuShowcase _showcase;
        bool _moreOpen;
        readonly Dictionary<string, Texture2D> _cardArt = new Dictionary<string, Texture2D>();
        float _resultShownAt;

        bool MyTurn => _game != null && _game.ActivePlayer == Me && !_busy && !(_session?.AwaitingHost ?? false);

        void Styles()
        {
            UiSkin.Ensure();
            // The older screens (lobby, deck builder, scanner) draw with these; they take the new look too.
            _label = UiSkin.Center;
            _big = new GUIStyle(UiSkin.Title) { fontSize = 34 };
            _button = UiSkin.Button(UiSkin.Gold);
            _box = UiSkin.Panel9;
            _card = UiSkin.Button(UiSkin.Gold);
        }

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

            if (_showcase == null) _showcase = MenuShowcase.Create();
            if (_mode != Mode.Menu) _showcase.Hide();

            if (_loadError != null)
            {
                UiSkin.Backdrop(new Rect(0, 0, VW, VirtualHeight), UiSkin.Magma);
                GUI.Label(new Rect(20, 300, VW - 40, 200), "Error: " + _loadError, UiSkin.Center);
                return;
            }
            switch (_mode)
            {
                case Mode.Menu:
                    if (_menuPage == MenuPage.Decks) DrawDeckPage(); else DrawMenu();
                    return;
                case Mode.Lobby:
                    UiSkin.Backdrop(new Rect(0, 0, VW, VirtualHeight), UiSkin.Tide);
                    DrawLobby();
                    return;
                case Mode.Decks:
                    UiSkin.Backdrop(new Rect(0, 0, VW, VirtualHeight), UiSkin.Crystal);
                    DrawDeckBuilder();
                    return;
                case Mode.Scan:
                    DrawScanner();
                    return;
            }
            if (!_placer.Placed) { DrawPlacement(); return; }

            if (_game.Phase == Phase.GameOver) { DrawGameOver(); return; }
            _resultShownAt = -1;
            DrawOpponentPanel();
            DrawTurnAndMessage();
            if (DrawConnectionBanner()) return;
            DrawMyPanel();
            var hand = _game.Players[Me].Hand.FirstOrDefault(c => c.InstanceId == _selectedHandCard);
            if (hand != null) { DrawCardDetail(hand); return; }
            DrawContextBar();
            DrawHand();
            DrawBottomBar();
            if (_moreOpen) DrawMoreMenu();
        }

        // ------------------------------------------------------------------ helpers

        float W => VW;
        float H => VirtualHeight;

        /// <summary>A two-line button caption: bold title and a dimmer line under it.</summary>
        static string Caption(string title, string sub = null) =>
            sub == null ? T(title) : $"{T(title)}\n<size=15><color=#a99fb6>{T(sub)}</color></size>";

        Texture2D CardArt(CardDefinition def)
        {
            string key = (Loc.IsArabic ? "ar/" : "en/") + def.Id;
            if (!_cardArt.TryGetValue(key, out var tex))
            {
                tex = Resources.Load<Texture2D>("CardArt/" + key) ?? Resources.Load<Texture2D>("CardArt/ar/" + def.Id);
                _cardArt[key] = tex;
            }
            return tex;
        }

        /// <summary>A card face; if the image is missing (an old build), a plain plate with the name.</summary>
        void DrawCardFace(Rect r, CardDefinition def, float alpha = 1f)
        {
            var tex = CardArt(def);
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha);
            if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.StretchToFill);
            else
            {
                GUI.Box(r, GUIContent.none, UiSkin.Button(UiSkin.FactionColor(def.Faction)));
                GUI.Label(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), T(def.Name.Split('،')[0]) + "\n" + def.Cost, UiSkin.Center);
            }
            GUI.color = old;
        }

        static string FirstLetter(string name) => string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();

        CardDefinition LeadCreature(DeckList deck) =>
            deck.Cards.Keys.Select(id => _db.Get(id)).Where(d => d != null && d.Type == CardType.Creature)
                .OrderByDescending(d => d.Cost).ThenByDescending(d => d.Attack).FirstOrDefault();

        string DeckSummary(DeckList deck)
        {
            var factions = deck.Cards.Where(kv => _db.Get(kv.Key) != null && _db.Get(kv.Key).Faction != Faction.None)
                .GroupBy(kv => _db.Get(kv.Key).Faction).OrderByDescending(g => g.Sum(kv => kv.Value))
                .Take(2).Select(g => FactionName(g.Key));
            return L($"{deck.Count} بطاقة · ", $"{deck.Count} cards · ") + string.Join(L(" و", " & "), factions);
        }

        static string FactionName(Faction f) => f switch
        {
            Faction.Magma => L("الحمم", "Magma"),
            Faction.Tide => L("المدّ", "Tide"),
            Faction.Volt => L("البرق", "Volt"),
            Faction.Crystal => L("البلّور", "Crystal"),
            Faction.Gravity => L("الجاذبية", "Gravity"),
            _ => L("محايدة", "Neutral"),
        };

        // ------------------------------------------------------------------ main menu

        void DrawMenu()
        {
            UiSkin.Backdrop(new Rect(0, 0, W, H), UiSkin.Magma);
            var deck = ResolveDeck(_playerDeck);
            var lead = LeadCreature(deck);
            _showcase.Show(lead);

            float w = Mathf.Min(W - 32, 480), x = (W - w) / 2;

            // The lead creature on its rock, behind the title.
            if (_showcase.Texture != null && Event.current.type == EventType.Repaint)
            {
                float sh = H * 0.42f, sw = sh * _showcase.Texture.width / Mathf.Max(1f, _showcase.Texture.height);
                UiSkin.Glow(new Rect(W / 2 - sw * 0.45f, 160, sw * 0.9f, sh * 0.9f), UiSkin.WithAlpha(lead != null ? UiSkin.FactionColor(lead.Faction) : UiSkin.Gold, 0.35f));
                GUI.DrawTexture(new Rect(W / 2 - sw / 2, 120, sw, sh), _showcase.Texture, ScaleMode.ScaleToFit, true);
            }

            // Player badge and the language / sound chips.
            string name = PlayerPrefs.GetString(NameKey, L("لاعب", "Player"));
            var badge = new Rect(Loc.IsArabic ? x + w - 46 : x, 18, 46, 46);
            UiSkin.Badge(badge, FirstLetter(name), UiSkin.Magma);
            GUI.Label(new Rect(Loc.IsArabic ? x + w - 210 : x + 54, 18, 155, 46), T(name), UiSkin.Label);
            float chipX = Loc.IsArabic ? x : x + w - 200;
            if (GUI.Button(Ui(new Rect(chipX, 24, 96, 34)), Loc.IsArabic ? "English" : T("العربية"), UiSkin.Chip))
            {
                Loc.Current = Loc.IsArabic ? Lang.En : Lang.Ar;
                PlayerPrefs.SetString(LanguageKey, Loc.Current.ToString());
                PlayerPrefs.Save();
                _voice?.ApplyLanguage();
            }
            if (GUI.Button(Ui(new Rect(chipX + 104, 24, 96, 34)), T(CreatureAudio.Muted ? L("الصوت ✕", "Sound ✕") : L("الصوت ✓", "Sound ✓")), CreatureAudio.Muted ? UiSkin.Chip : UiSkin.ChipOn))
            {
                CreatureAudio.Muted = !CreatureAudio.Muted;
                AudioListener.volume = CreatureAudio.Muted ? 0f : 1f;
            }

            // Title.
            GUI.Label(new Rect(0, 76, W, 64), "STONERIFT", UiSkin.Title);
            var sub = new GUIStyle(UiSkin.Center) { fontSize = 22 };
            sub.normal.textColor = UiSkin.Gold2;
            GUI.Label(new Rect(0, 134, W, 34), T(L("ستون ريفت · صدع الحجر", "The Stone Rift")), sub);
            UiSkin.Fill(new Rect(W / 2 - 70, 172, 140, 2), UiSkin.WithAlpha(UiSkin.Magma, 0.85f));

            // Buttons, from the bottom up.
            float y = H - 360;
            // Play vs computer: the difficulty chips sit inside the gold button. Their clicks are taken first
            // (invisible buttons), then the button itself, then the chips are drawn on top.
            var main = new Rect(x, y, w, 96);
            string[] levels = { L("سهل", "Easy"), L("متوسط", "Normal"), L("صعب", "Hard") };
            var chips = new Rect[3];
            for (int i = 0; i < 3; i++)
            {
                float cx = Loc.IsArabic ? main.xMax - 26 - (i + 1) * 76 : main.x + 26 + i * 76;
                chips[i] = new Rect(cx, main.y + 56, 70, 28);
                if (GUI.Button(chips[i], GUIContent.none, GUIStyle.none)) _botLevel = (BotLevel)i;
            }
            var mainStyle = new GUIStyle(UiSkin.Button(UiSkin.Gold2, true)) { alignment = Loc.IsArabic ? TextAnchor.UpperRight : TextAnchor.UpperLeft, padding = new RectOffset(26, 26, 12, 6) };
            if (GUI.Button(Ui(main), T(L("معركة ضد الحاسوب", "Battle the computer")), mainStyle)) StartMatch();
            for (int i = 0; i < 3; i++) GUI.Label(chips[i], T(levels[i]), (int)_botLevel == i ? UiSkin.ChipOn : UiSkin.Chip);
            y += 106;

            var side = new GUIStyle(UiSkin.Button(UiSkin.Tide)) { alignment = Loc.IsArabic ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, padding = new RectOffset(24, 24, 6, 6) };
            if (GUI.Button(Ui(new Rect(x, y, w, 70)), Caption(L("تحدَّ صديقًا", "Challenge a friend"), L("على الشبكة نفسها أو نقطة اتصال", "Same Wi-Fi or a hotspot")), side)) OpenLobby();
            y += 80;
            var deckStyle = new GUIStyle(UiSkin.Button(lead != null ? UiSkin.FactionColor(lead.Faction) : UiSkin.Magma)) { alignment = side.alignment, padding = side.padding };
            if (GUI.Button(Ui(new Rect(x, y, w, 70)), Caption(L("المجموعة: ", "Deck: ") + deck.Name, DeckSummary(deck)), deckStyle)) _menuPage = MenuPage.Decks;
            y += 80;
            var scanStyle = new GUIStyle(UiSkin.Button(UiSkin.Crystal)) { alignment = side.alignment, padding = side.padding };
            if (GUI.Button(Ui(new Rect(x, y, w, 70)), Caption(L("امسح بطاقاتك", "Scan your cards"), L("البطاقات المطبوعة تُظهر وحوشها", "Printed cards bring out their creatures")), scanStyle)) OpenScanner();
        }

        void DrawDeckPage()
        {
            UiSkin.Backdrop(new Rect(0, 0, W, H), UiSkin.Crystal);
            _showcase.Show(LeadCreature(ResolveDeck(_playerDeck)));
            float w = Mathf.Min(W - 32, 480), x = (W - w) / 2;
            GUI.Label(new Rect(x, 30, w, 50), T(L("اختر مجموعتك", "Choose your deck")), UiSkin.Heading);
            if (_showcase.Texture != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(0, 80, W, 260), _showcase.Texture, ScaleMode.ScaleToFit, true);
            DrawDeckChooser(x, 350, w);
            if (GUI.Button(Ui(new Rect(x, H - 90, w, 64)), T(L("تمّ", "Done")), UiSkin.Button(UiSkin.Gold2, true))) _menuPage = MenuPage.Home;
        }

        // ------------------------------------------------------------------ placing the arena

        void DrawPlacement()
        {
            float w = Mathf.Min(W - 32, 480), x = (W - w) / 2;
            var panel = Ui(new Rect(x, 30, w, 170));
            UiSkin.Panel(panel);
            string text = !string.IsNullOrEmpty(_rig.Status) ? _rig.Status
                : _placer.HasTarget ? L("المس الشاشة لتضع الحلبة هنا", "Tap the screen to place the arena here")
                : L("وجّه الكاميرا نحو الطاولة وحرّك الهاتف ببطء حتى تظهر الدائرة", "Point the camera at the table and move the phone slowly until the circle appears");
            GUI.Label(new Rect(x + 18, 40, w - 36, 90), T(text), UiSkin.Center);
            if (!_rig.Fallback && GUI.Button(Ui(new Rect(x + 40, 136, w - 80, 52)), T(L("العب دون واقع معزّز", "Play without AR")), UiSkin.Button(UiSkin.Crystal)))
                _rig.EnableFallback("");
        }

        // ------------------------------------------------------------------ match: players

        void DrawPlayerPanel(Rect r, int player, bool mine)
        {
            Ui(r);
            UiSkin.Panel(r);
            var p = _game.Players[player];
            string name = mine ? L("أنت", "You") : OpponentName + (VsBot ? " · " + new[] { L("سهل", "Easy"), L("متوسط", "Normal"), L("صعب", "Hard") }[(int)_botLevel] : "");
            float badge = r.height - 18;
            var badgeRect = new Rect(Loc.IsArabic ? r.xMax - badge - 10 : r.x + 10, r.y + 9, badge, badge);
            UiSkin.Badge(badgeRect, FirstLetter(mine ? PlayerPrefs.GetString(NameKey, L("أنت", "You")) : OpponentName), mine ? UiSkin.Magma : UiSkin.Gravity);
            float innerX = Loc.IsArabic ? r.x + 12 : badgeRect.xMax + 10, innerW = r.width - badge - 34;
            GUI.Label(new Rect(innerX, r.y + 6, innerW, 26), T(name), UiSkin.Label);
            var counts = new GUIStyle(UiSkin.Small) { alignment = Loc.IsArabic ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight };
            string info = mine ? L($"مجموعة {p.Deck.Count}", $"Deck {p.Deck.Count}")
                               : L($"يد {p.Hand.Count} · مجموعة {p.Deck.Count}", $"Hand {p.Hand.Count} · Deck {p.Deck.Count}");
            GUI.Label(new Rect(innerX, r.y + 6, innerW, 26), T(info), counts);
            UiSkin.LifeBar(new Rect(innerX, r.y + 36, innerW, 18), p.Life, _game.Config.StartingLife, mine);
            if (mine) UiSkin.Crystals(new Rect(innerX, r.y + 58, innerW * 0.7f, 16), p.Energy, p.MaxEnergy, _game.Config.MaxEnergy);
        }

        void DrawOpponentPanel() => DrawPlayerPanel(new Rect(16, 14, W - 32, 66), Opp, false);

        void DrawMyPanel() => DrawPlayerPanel(new Rect(16, H - 318, W - 32, 82), Me, true);

        void DrawTurnAndMessage()
        {
            string turn = _game.ActivePlayer == Me ? L("دورك", "Your turn") : L("دور ", "Turn: ") + OpponentName;
            var bs = UiSkin.Banner;
            float tw = Mathf.Max(130, bs.CalcSize(new GUIContent(T(turn))).x + 60);
            var old = GUI.color;
            if (_game.ActivePlayer != Me) GUI.color = new Color(0.75f, 0.7f, 0.85f);
            GUI.Label(new Rect(W / 2 - tw / 2, 90, tw, 44), T(turn), bs);
            GUI.color = old;

            var msg = !string.IsNullOrEmpty(_voice.Status) && (_voice.Listening || _voice.Thinking) ? _voice.Status : _message;
            if (!string.IsNullOrEmpty(msg))
            {
                float mw = Mathf.Min(W - 40, 420);
                var content = new GUIContent(T(msg));
                float mh = Mathf.Max(40, UiSkin.Pill.CalcHeight(content, mw));
                GUI.Label(new Rect(W / 2 - mw / 2, 140, mw, mh), content, UiSkin.Pill);
            }
        }

        // ------------------------------------------------------------------ match: what you can do now

        /// <summary>The strip above your panel: typing, picking a technique's target, or a selected creature's options.</summary>
        void DrawContextBar()
        {
            float y = H - 380, h = 54, x = 16, w = W - 32;
            var creature = _selectedCreature >= 0 ? _game.FindCreature(_selectedCreature) : null;
            GUI.enabled = MyTurn;
            if (_typing)
            {
                GUI.enabled = true;
                Ui(new Rect(x, y, w, h));
                _typed = GUI.TextField(new Rect(x, y, w - 200, h), _typed, UiSkin.Field);
                if (GUI.Button(new Rect(x + w - 192, y, 92, h), T(L("نفّذ", "Go")), UiSkin.Button(UiSkin.Gold2, true)) && _typed.Trim().Length > 0)
                {
                    OnHeard(new List<string> { _typed });
                    _typed = "";
                    _typing = false;
                }
                if (GUI.Button(new Rect(x + w - 92, y, 92, h), T(L("إلغاء", "Cancel")), UiSkin.Button(UiSkin.Mute))) _typing = false;
            }
            else if (_targetingTechnique >= 0)
            {
                var r = Ui(new Rect(x, y, w, h));
                UiSkin.Panel(r);
                GUI.Label(new Rect(x + 14, y, w - 140, h), T(L("المس الكائن الذي تريد استخدام التقنية عليه", "Tap the creature to use the technique on")), UiSkin.Label);
                if (GUI.Button(new Rect(Loc.IsArabic ? x + 6 : x + w - 116, y + 6, 110, h - 12), T(L("إلغاء", "Cancel")), UiSkin.Button(UiSkin.Mute))) _targetingTechnique = -1;
            }
            else if (creature != null)
            {
                Ui(new Rect(x, y - 30, w, h + 30));
                GUI.Label(new Rect(x, y - 30, w, 26), T(creature.Def.Name.Split('،')[0] + L(": المس أحد كائنات الخصم لتهاجمه", ": tap an enemy creature to attack it")), UiSkin.CenterSmall);
                float bw = w / 3;
                if (GUI.Button(new Rect(x, y, bw - 6, h), T(L("هجوم مباشر", "Direct attack")), UiSkin.Button(UiSkin.Magma, true)))
                    Run(new Attack { Player = Me, AttackerId = creature.InstanceId });
                if (GUI.Button(new Rect(x + bw, y, bw - 6, h), T(creature.Position == Position.Attack ? L("وضع الدفاع", "Guard") : L("وضع الهجوم", "Attack stance")), UiSkin.Button(UiSkin.Tide)))
                    Run(new ChangePosition { Player = Me, CreatureId = creature.InstanceId });
                if (GUI.Button(new Rect(x + bw * 2, y, bw - 6, h), T(L("إلغاء", "Cancel")), UiSkin.Button(UiSkin.Mute))) _selectedCreature = -1;
            }
            GUI.enabled = true;
        }

        // ------------------------------------------------------------------ match: the hand

        /// <summary>
        /// The hand as a fan of real card faces. Cards overlap, so the touch is matched by hand against the
        /// rotated cards from the top one down, instead of using IMGUI buttons.
        /// </summary>
        void DrawHand()
        {
            var me = _game.Players[Me];
            int n = me.Hand.Count;
            var area = Ui(new Rect(0, H - 232, W, 160));
            if (n == 0) return;

            const float cw = 92, ch = 128;
            float spread = Mathf.Min(cw * 0.72f, (W - 40 - cw) / Mathf.Max(1, n - 1));
            float total = spread * (n - 1);
            var rects = new Rect[n];
            var angles = new float[n];
            for (int i = 0; i < n; i++)
            {
                // Arabic reads right to left, so the first card is on the right.
                int slot = Loc.IsArabic ? n - 1 - i : i;
                float t = n == 1 ? 0 : slot / (float)(n - 1) - 0.5f;
                float cx = W / 2 - total / 2 + spread * slot;
                float lift = me.Hand[i].InstanceId == _selectedHandCard ? -22 : 0;
                rects[i] = new Rect(cx - cw / 2, area.y + 14 + Mathf.Abs(t) * 26 + lift, cw, ch);
                angles[i] = t * Mathf.Min(36f, n * 5f);
            }

            var e = Event.current;
            if (e.type == EventType.MouseDown && area.Contains(e.mousePosition))
            {
                for (int k = n - 1; k >= 0; k--)
                {
                    var r = rects[k];
                    var local = Quaternion.Euler(0, 0, -angles[k]) * (e.mousePosition - r.center);
                    if (Mathf.Abs(local.x) <= r.width / 2 && Mathf.Abs(local.y) <= r.height / 2)
                    {
                        var c = me.Hand[k];
                        _selectedHandCard = _selectedHandCard == c.InstanceId ? -1 : c.InstanceId;
                        _selectedCreature = -1;
                        _targetingTechnique = -1;
                        e.Use();
                        break;
                    }
                }
            }

            if (e.type != EventType.Repaint) return;
            for (int i = 0; i < n; i++)
            {
                var def = me.Hand[i].Def;
                bool affordable = def.Cost <= me.Energy && MyTurn;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(angles[i], rects[i].center);
                if (affordable) UiSkin.Glow(new Rect(rects[i].x - 14, rects[i].y - 14, rects[i].width + 28, rects[i].height + 28), UiSkin.WithAlpha(UiSkin.FactionColor(def.Faction), 0.45f));
                DrawCardFace(rects[i], def, affordable ? 1f : 0.55f);
                GUI.matrix = m;
            }
        }

        /// <summary>The close-up of a card picked from the hand, with what you can do with it.</summary>
        void DrawCardDetail(CardInstance hand)
        {
            var def = hand.Def;
            Ui(new Rect(0, 0, W, H));
            UiSkin.Fill(new Rect(0, 0, W, H), new Color(0.03f, 0.02f, 0.05f, 0.88f));
            float cw = Mathf.Min(W - 120, 300), ch = cw * 1.397f;
            var card = new Rect(W / 2 - cw / 2, 90, cw, ch);
            UiSkin.Glow(new Rect(card.x - 70, card.y - 70, card.width + 140, card.height + 140), UiSkin.WithAlpha(UiSkin.FactionColor(def.Faction), 0.55f));
            DrawCardFace(card, def);

            var buttons = new List<(string label, Color accent, bool gold, GameAction action)>();
            switch (def.Type)
            {
                case CardType.Creature:
                    buttons.Add((L("استدعاء للهجوم", "Summon to attack"), UiSkin.Gold2, true, new SummonCreature { Player = Me, CardId = hand.InstanceId, Position = Position.Attack }));
                    buttons.Add((L("استدعاء للدفاع", "Summon to guard"), UiSkin.Tide, false, new SummonCreature { Player = Me, CardId = hand.InstanceId, Position = Position.Guard }));
                    break;
                case CardType.Trap: buttons.Add((L("ضع الفخ", "Set trap"), UiSkin.Gold2, true, new SetTrap { Player = Me, CardId = hand.InstanceId })); break;
                case CardType.Field: buttons.Add((L("فعّل الحلبة", "Play field"), UiSkin.Gold2, true, new PlayField { Player = Me, CardId = hand.InstanceId })); break;
                case CardType.Technique: buttons.Add((L("استخدم", "Use"), UiSkin.Gold2, true, new UseTechnique { Player = Me, CardId = hand.InstanceId })); break;
            }

            float x = 22, w = W - 44, y = Mathf.Max(card.yMax + 30, H - 230);
            UiSkin.Gradient(new Rect(0, y - 24, W, H - y + 24), new Color(0.06f, 0.05f, 0.08f, 0.0f), new Color(0.06f, 0.05f, 0.08f, 0.95f));
            GUI.enabled = MyTurn;
            float bw = w / buttons.Count;
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                float bx = Loc.IsArabic ? x + w - (i + 1) * bw : x + i * bw;
                if (!GUI.Button(new Rect(bx + 3, y, bw - 6, 62), T(b.label), UiSkin.Button(b.accent, b.gold))) continue;
                if (b.action is UseTechnique u && Game.TechniqueNeedsTarget(def))
                {
                    var err = _game.Validate(new UseTechnique { Player = Me, CardId = u.CardId, TargetId = -1 });
                    if (err == ActionError.NotEnoughEnergy) Say(ErrorText(err));
                    else { _targetingTechnique = u.CardId; Say(L("المس الهدف", "Tap the target")); }
                }
                else Run(b.action);
                _selectedHandCard = -1;
            }
            GUI.enabled = true;
            if (GUI.Button(new Rect(x + 3, y + 72, w - 6, 54), T(L("إلغاء", "Cancel")), UiSkin.Button(UiSkin.Mute))) _selectedHandCard = -1;

            string shortName = def.Name.Split('،')[0].Split(',')[0];
            string hint = def.Type switch
            {
                CardType.Creature => L($"أو قل: «استدعِ {shortName}»", $"Or say: “summon {shortName}”"),
                CardType.Trap => L($"أو قل: «ضع {shortName}»", $"Or say: “set {shortName}”"),
                CardType.Field => L($"أو قل: «فعّل {shortName}»", $"Or say: “play {shortName}”"),
                _ => L($"أو قل: «استخدم {shortName}»", $"Or say: “use {shortName}”"),
            };
            var hs = new GUIStyle(UiSkin.CenterSmall);
            hs.normal.textColor = UiSkin.Gold2;
            GUI.Label(new Rect(x, y + 132, w, 30), T(hint), hs);
            if (!MyTurn) GUI.Label(new Rect(x, card.y - 50, w, 36), T(L("ليس دورك الآن", "It's not your turn")), UiSkin.CenterSmall);
        }

        // ------------------------------------------------------------------ match: bottom bar

        void DrawBottomBar()
        {
            float y = H - 68;
            Ui(new Rect(0, y - 10, W, 78));
            // Microphone in the middle: the heart of the game.
            var mic = new Rect(W / 2 - 34, y - 12, 68, 68);
            Color micColor = _voice.Listening ? new Color(1f, 0.35f, 0.3f) : _voice.Ready ? UiSkin.Gold : new Color(0.5f, 0.45f, 0.55f);
            string micLabel = _voice.Listening ? L("انتهيت", "Done") : _voice.Thinking ? "…" : L("تحدّث", "Speak");
            GUI.enabled = MyTurn || _voice.Listening;
            if (UiSkin.RoundButton(mic, T(micLabel), micColor, _voice.Listening))
            {
                _voice.Toggle();
                if (!_voice.Listening && !_voice.Thinking) Say(_voice.Status);
            }

            // End turn on the reading-end side, the "more" button on the other.
            float ew = Mathf.Min(150, W / 2 - 60);
            var endRect = Loc.IsArabic ? new Rect(16, y, ew, 50) : new Rect(W - 16 - ew, y, ew, 50);
            GUI.enabled = MyTurn;
            if (GUI.Button(endRect, T(L("إنهاء الدور", "End turn")), UiSkin.Button(UiSkin.Gold2, true))) Run(new EndTurn { Player = Me });
            GUI.enabled = true;
            var moreRect = Loc.IsArabic ? new Rect(W - 16 - 50, y, 50, 50) : new Rect(16, y, 50, 50);
            if (GUI.Button(moreRect, "≡", UiSkin.Button(UiSkin.Mute))) _moreOpen = !_moreOpen;
        }

        /// <summary>Less frequent actions: type a command, move the arena, sound, leave.</summary>
        void DrawMoreMenu()
        {
            float w = 230, h = 4 * 58 + 16;
            var r = Ui(new Rect(Loc.IsArabic ? W - 16 - w : 16, H - 80 - h, w, h));
            UiSkin.Panel(r);
            float y = r.y + 8;
            GUIStyle st = UiSkin.Button(UiSkin.Crystal);
            if (GUI.Button(new Rect(r.x + 8, y, w - 16, 50), T(L("اكتب أمرًا", "Type a command")), st)) { _typing = true; _moreOpen = false; }
            y += 58;
            if (GUI.Button(new Rect(r.x + 8, y, w - 16, 50), T(L("نقل الحلبة", "Move the arena")), st)) { _placer.ResetPlacement(); _moreOpen = false; }
            y += 58;
            if (GUI.Button(new Rect(r.x + 8, y, w - 16, 50), T(CreatureAudio.Muted ? L("تشغيل الصوت", "Sound on") : L("كتم الصوت", "Mute")), st))
            {
                CreatureAudio.Muted = !CreatureAudio.Muted;
                AudioListener.volume = CreatureAudio.Muted ? 0f : 1f;
            }
            y += 58;
            if (GUI.Button(new Rect(r.x + 8, y, w - 16, 50), T(L("غادر المباراة", "Leave match")), UiSkin.Button(UiSkin.Magma))) { _moreOpen = false; BackToMenu(); }
        }

        // ------------------------------------------------------------------ result

        void DrawGameOver()
        {
            if (_resultShownAt < 0) _resultShownAt = Time.time;
            bool won = _game.Winner == Me;
            Ui(new Rect(0, 0, W, H));
            float fade = Mathf.Clamp01((Time.time - _resultShownAt) / 0.6f);
            UiSkin.Fill(new Rect(0, 0, W, H), new Color(0.04f, 0.03f, 0.05f, 0.93f * fade));
            UiSkin.Rays(new Vector2(W / 2, 170), Mathf.Max(W, H) * 0.75f, UiSkin.WithAlpha(won ? UiSkin.Gold : UiSkin.Gravity, 0.22f * fade));
            UiSkin.Glow(new Rect(W / 2 - 220, 20, 440, 300), UiSkin.WithAlpha(won ? UiSkin.Gold : UiSkin.Gravity, 0.35f * fade));

            var title = new GUIStyle(UiSkin.Title) { fontSize = 62 };
            title.normal.textColor = won ? UiSkin.Gold2 : new Color(0.8f, 0.72f, 0.95f);
            GUI.Label(new Rect(0, 90, W, 90), T(won ? L("انتصار!", "Victory!") : L("هزيمة", "Defeat")), title);
            string level = VsBot ? " · " + new[] { L("سهل", "Easy"), L("متوسط", "Normal"), L("صعب", "Hard") }[(int)_botLevel] : "";
            string subtitle = won ? L($"فزت على {OpponentName}", $"You beat {OpponentName}") : L($"فاز {OpponentName} هذه المرة", $"{OpponentName} won this time");
            GUI.Label(new Rect(0, 176, W, 30), T(subtitle + level), new GUIStyle(UiSkin.Center) { normal = { textColor = UiSkin.Gold2 } });

            // Stats from the match log.
            var log = _game.Log;
            int destroyed = log.Count(e => e.Type == GameEventType.CreatureDestroyed && e.Player == Opp);
            int damage = log.Where(e => (e.Type == GameEventType.BattleDamage || e.Type == GameEventType.EffectDamage) && e.Player == Opp).Sum(e => e.Amount);
            int turns = log.Count(e => e.Type == GameEventType.TurnStarted);
            var stats = new[] { (turns.ToString(), L("أدوار", "Turns")), (destroyed.ToString(), L("وحوش دمّرتها", "Creatures destroyed")), (damage.ToString("N0"), L("ضرر", "Damage")) };
            float sw = Mathf.Min(120, (W - 60) / 3), sx = W / 2 - (sw * 3 + 16) / 2;
            for (int i = 0; i < 3; i++)
            {
                int k = Loc.IsArabic ? 2 - i : i;
                var r = new Rect(sx + k * (sw + 8), 240, sw, 84);
                UiSkin.Panel(r);
                var num = new GUIStyle(UiSkin.Center) { fontSize = 28, fontStyle = FontStyle.Bold };
                num.normal.textColor = UiSkin.Gold2;
                GUI.Label(new Rect(r.x, r.y + 8, r.width, 40), stats[i].Item1, num);
                GUI.Label(new Rect(r.x, r.y + 48, r.width, 28), T(stats[i].Item2), UiSkin.CenterSmall);
            }

            // Star of the match: the creature of mine that attacked most.
            var star = log.Where(e => e.Type == GameEventType.AttackDeclared && e.Player == Me && e.CardId != null)
                .GroupBy(e => e.CardId).OrderByDescending(g => g.Count()).Select(g => _db.Get(g.Key)).FirstOrDefault();
            if (star != null)
            {
                GUI.Label(new Rect(0, 340, W, 26), T(L("نجم المباراة", "Star of the match")), UiSkin.CenterSmall);
                float cw = 116, ch = cw * 1.397f;
                var cr = new Rect(W / 2 - cw / 2, 372, cw, ch);
                UiSkin.Glow(new Rect(cr.x - 40, cr.y - 40, cr.width + 80, cr.height + 80), UiSkin.WithAlpha(UiSkin.FactionColor(star.Faction), 0.5f));
                DrawCardFace(cr, star);
            }

            float bx = Mathf.Max(30, W / 2 - 220), bw = W - bx * 2;
            if (VsBot && GUI.Button(new Rect(bx, H - 190, bw, 72), T(L("مباراة أخرى", "Play again")), UiSkin.Button(UiSkin.Gold2, true))) StartMatch();
            if (GUI.Button(new Rect(bx, H - 106, bw, 60), T(L("القائمة الرئيسية", "Main menu")), UiSkin.Button(UiSkin.Gold))) BackToMenu();
        }
    }
}
