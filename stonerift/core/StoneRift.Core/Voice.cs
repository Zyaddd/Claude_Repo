using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace StoneRift.Core
{
    public enum VoiceIntent { Unknown, Attack, ToAttackPosition, ToGuardPosition, EndTurn, Summon, UseTechnique, SetTrap, PlayField }

    public sealed class VoiceCommand
    {
        public VoiceIntent Intent;
        public CreatureState Actor;
        public CreatureState Target;
        public bool Direct;
        /// <summary>The card from the hand to play (summon, technique, trap or field).</summary>
        public CardInstance HandCard;
        public Position SummonPosition = Position.Attack;
        /// <summary>Why the command could not be turned into an action, for the on-screen hint.</summary>
        public string Problem;

        /// <summary>The engine action, or null if the command is incomplete.</summary>
        public GameAction ToAction(int player)
        {
            switch (Intent)
            {
                case VoiceIntent.EndTurn:
                    return new EndTurn { Player = player };
                case VoiceIntent.Attack when Actor != null && (Target != null || Direct):
                    return new Attack { Player = player, AttackerId = Actor.InstanceId, TargetId = Target?.InstanceId };
                case VoiceIntent.ToAttackPosition when Actor != null:
                    return new ChangePosition { Player = player, CreatureId = Actor.InstanceId, To = Position.Attack };
                case VoiceIntent.ToGuardPosition when Actor != null:
                    return new ChangePosition { Player = player, CreatureId = Actor.InstanceId, To = Position.Guard };
                case VoiceIntent.Summon when HandCard != null:
                    return new SummonCreature { Player = player, CardId = HandCard.InstanceId, Position = SummonPosition };
                case VoiceIntent.UseTechnique when HandCard != null && (Target != null || !Game.TechniqueNeedsTarget(HandCard.Def)):
                    return new UseTechnique { Player = player, CardId = HandCard.InstanceId, TargetId = Target?.InstanceId };
                case VoiceIntent.SetTrap when HandCard != null:
                    return new SetTrap { Player = player, CardId = HandCard.InstanceId };
                case VoiceIntent.PlayField when HandCard != null:
                    return new PlayField { Player = player, CardId = HandCard.InstanceId };
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// Turns what the speech recogniser heard into a game action by meaning, not by a fixed phrase.
    /// "ماجرون اهجم الحارس"، "اجعل التنين يهاجم حارس المرايا"، "خلّي البلوري يضرب الناري"،
    /// "هاجم بأقوى كائن عندي على أضعف كائن عنده"، "ماجرون ضد كوارتون" and "make Magron hit the warden"
    /// all work. Creatures can be named, or described by faction, strength or slot, and small
    /// recognition slips are tolerated because the parser only chooses among the few cards in play.
    /// When two creatures fit equally well it asks which one was meant.
    /// </summary>
    public static class VoiceCommandParser
    {
        // Verbs are matched by stem, so "اهجم"، "هاجم"، "يهاجم"، "تهاجم"، "هجوم"، "attacks" all count.
        static readonly string[] AttackStems = { "هجم", "هاجم", "هجوم", "ضرب", "دمر", "حطم", "سحق", "انقض", "قاتل", "اكتسح", "اجتاح", "افترس", "باغت", "اقتحم", "صدم", "نطح", "attack", "hit", "strike", "smash", "destroy", "crush", "charge", "fight", "kill", "bash", "punch" };
        static readonly string[] AttackExact = { "اقض", "كل", "vs", "versus" };
        static readonly string[] GuardStems = { "دفاع", "دافع", "احمي", "تحصن", "حصن", "تحامي", "defend", "defense", "defence", "guard", "protect", "shield" };
        static readonly string[] GuardExact = { "احم", "صد", "اصمد", "block" };
        static readonly string[] PositionWords = { "وضع", "وضعيه", "حاله", "تحول", "اتحول", "حول", "تحويل", "انتقل", "بدل", "mode", "position", "switch", "stance" };
        static readonly string[] DirectWords = { "مباشر", "مباشره", "مباشرا", "لاعب", "خصم", "عدو", "منافس", "direct", "directly", "player", "opponent", "enemy", "face" };
        static readonly string[] PlayWords = { "انزل", "نزل", "نزلي", "استدع", "استدعي", "استدعاء", "اطلع", "طلع", "اظهر", "العب", "حط", "ضع", "استخدم", "شغل", "فعل", "جهز", "ادخل", "اطلق", "summon", "play", "use", "call", "set", "cast", "deploy" };
        static readonly string[] TrapWords = { "فخ", "الفخ", "trap" };
        static readonly string[] EndWords = { "انه", "انهي", "انهاء", "خلص", "خلصت", "انتهي", "انهيت", "اختم", "انتهيت", "end", "finish", "done", "pass" };
        static readonly string[] TurnWords = { "دور", "دوري", "الدور", "جوله", "نوبه", "turn" };
        // Words that point at the target ("على"، "ضد"، "against") or at the attacker ("يا"، "بـ"، "with").
        static readonly string[] TargetPreps = { "على", "علي", "عل", "ضد", "نحو", "باتجاه", "تجاه", "صوب", "الى", "الي", "on", "at", "against", "vs", "versus", "into" };
        static readonly string[] ActorMarks = { "يا", "with", "using" };
        static readonly string[] Fillers = { "يا", "ايها", "على", "علي", "عل", "الى", "الي", "the", "on", "to", "at", "and", "و", "قم", "ب", "يلا", "go", "a", "an" };

        static readonly Dictionary<Faction, string[]> FactionWords = new Dictionary<Faction, string[]>
        {
            [Faction.Magma] = new[] { "ناري", "نار", "حمم", "حممي", "بركاني", "بركان", "ماجما", "جمر", "magma", "fire", "lava", "flame" },
            [Faction.Tide] = new[] { "مائي", "ماء", "مد", "بحري", "بحر", "موج", "جليدي", "ثلجي", "تيار", "tide", "water", "ice", "sea", "ocean" },
            [Faction.Volt] = new[] { "برق", "برقي", "كهربائي", "كهرباء", "كهربا", "صاعق", "صاعقه", "volt", "lightning", "electric", "thunder", "spark" },
            [Faction.Crystal] = new[] { "بلوري", "بلور", "بلوره", "كريستال", "كريستالي", "زجاجي", "crystal", "glass" },
            [Faction.Gravity] = new[] { "جاذبيه", "ثقالي", "جاذبي", "gravity", "dark" },
        };
        static readonly string[] StrongestWords = { "اقوي", "اكبر", "اعظم", "اضخم", "اشرس", "strongest", "biggest", "largest", "toughest" };
        static readonly string[] WeakestWords = { "اضعف", "اصغر", "weakest", "smallest", "tiniest" };
        static readonly Dictionary<string, int> Ordinals = new Dictionary<string, int>
        {
            ["اول"] = 0, ["اولاني"] = 0, ["first"] = 0, ["ثاني"] = 1, ["تاني"] = 1, ["second"] = 1,
            ["ثالث"] = 2, ["تالت"] = 2, ["third"] = 2, ["رابع"] = 3, ["fourth"] = 3, ["خامس"] = 4, ["fifth"] = 4,
        };

        /// <summary>Lower-case, no diacritics, unified alef/yaa/taa marbuta, punctuation removed.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            foreach (var ch0 in text.ToLowerInvariant())
            {
                char ch = ch0;
                if (ch >= 'ً' && ch <= 'ْ' || ch == 'ـ' || ch == 'ٰ') continue; // tashkeel, tatweel
                switch (ch)
                {
                    case 'أ': case 'إ': case 'آ': case 'ٱ': ch = 'ا'; break;
                    case 'ة': ch = 'ه'; break;
                    case 'ى': ch = 'ي'; break;
                    case 'ؤ': ch = 'و'; break;
                    case 'ئ': ch = 'ي'; break;
                }
                sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
            }
            return string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Normalised words with the article "ال" removed, so "الهجوم" and "هجوم" match.</summary>
        public static List<string> Tokens(string text) =>
            Normalize(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(StripArticle).ToList();

        static string StripArticle(string w)
        {
            if (w.Length > 4 && (w.StartsWith("وال") || w.StartsWith("بال") || w.StartsWith("فال"))) return w.Substring(3);
            if (w.Length > 3 && w.StartsWith("ال")) return w.Substring(2);
            if (w.Length > 3 && w.StartsWith("لل")) return w.Substring(2);
            return w;
        }

        /// <summary>
        /// Words said with "بـ" ("هاجم بالتنين"، "اضرب بماجرون") name the attacker, not the target.
        /// </summary>
        static List<bool> InstrumentFlags(string text) =>
            Normalize(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.Length > 4 && w.StartsWith("بال") || w.Length > 4 && w[0] == 'ب' && !w.StartsWith("باتجاه") && !w.StartsWith("بر")).ToList();

        public static VoiceCommand Parse(Game game, int player, string heard)
        {
            var tokens = Tokens(heard);
            var cmd = new VoiceCommand();
            var me = game.Players[player];
            var foe = game.Opponent(player);

            if (tokens.Count == 0) return Unknown(cmd, Loc.Get("voice.nothing"));

            // End turn: "أنهِ الدور" / "انتهيت" / "خلصت دوري" / "end turn" / "pass".
            bool mentionsTurn = tokens.Any(t => TurnWords.Contains(t));
            bool endVerb = tokens.Any(t => EndWords.Contains(t));
            if (endVerb && (mentionsTurn || tokens.Count <= 2 && !tokens.Any(t => IsVerb(t, AttackStems, AttackExact))))
            {
                cmd.Intent = VoiceIntent.EndTurn;
                return cmd;
            }

            var ctx = new Context(tokens, InstrumentFlags(heard));
            int attackAt = IndexOfVerb(tokens, AttackStems, AttackExact);
            int guardAt = IndexOfVerb(tokens, GuardStems, GuardExact);
            bool positionPhrase = tokens.Any(t => IsAny(t, PositionWords));

            var handPlay = ParseHandPlay(game, player, ctx, attackAt, guardAt);
            if (handPlay != null) return handPlay;

            int actionAt;
            if (guardAt >= 0 && (attackAt < 0 || positionPhrase))
            {
                cmd.Intent = VoiceIntent.ToGuardPosition;
                actionAt = guardAt;
            }
            else if (attackAt >= 0 && positionPhrase)
            {
                cmd.Intent = VoiceIntent.ToAttackPosition;
                actionAt = attackAt;
            }
            else if (attackAt >= 0)
            {
                cmd.Intent = VoiceIntent.Attack;
                actionAt = attackAt;
            }
            else
            {
                // No verb at all: "ماجرون ضد كوارتون" or "التنين على الحارس" still means an attack
                // when one of my creatures and one of theirs are both mentioned.
                int prep = tokens.FindIndex(t => TargetPreps.Contains(t));
                var mineNamed = me.LivingCreatures.Where(c => NameMatch(ctx, c, out _) != null).ToList();
                var theirsNamed = foe.LivingCreatures.Where(c => NameMatch(ctx, c, out _) != null).ToList();
                if (mineNamed.Count > 0 && (theirsNamed.Count > 0 || prep >= 0 && tokens.Skip(prep + 1).Any(t => DirectWords.Contains(t))))
                {
                    cmd.Intent = VoiceIntent.Attack;
                    actionAt = prep >= 0 ? prep
                        : theirsNamed.Select(c => NameMatch(ctx, c, out _).Value.Index).Min();
                }
                else return Unknown(cmd, Loc.Get("voice.unknown"));
            }

            // The attacker: whichever of my creatures the sentence describes best.
            var mine = me.LivingCreatures.ToList();
            var actorPick = PickBest(ctx, mine, mine, actionAt, Role.Actor);
            if (actorPick.Ambiguous != null) return Problem(cmd, Loc.Get("voice.ambiguous", actorPick.Best.Def.Name, actorPick.Ambiguous.Def.Name));
            cmd.Actor = actorPick.Best;
            if (cmd.Actor == null)
            {
                var candidates = mine.Where(c => cmd.Intent != VoiceIntent.Attack || CanAttackNow(game, c)).ToList();
                if (candidates.Count == 1) cmd.Actor = candidates[0];
                else return Problem(cmd, Loc.Get(candidates.Count == 0 ? "voice.no_actor" : "voice.which_actor"));
            }

            if (cmd.Intent != VoiceIntent.Attack) return cmd;

            var theirs = foe.LivingCreatures.ToList();
            var targetPick = PickBest(ctx, theirs, theirs, actionAt, Role.Target);
            if (targetPick.Ambiguous != null) return Problem(cmd, Loc.Get("voice.ambiguous", targetPick.Best.Def.Name, targetPick.Ambiguous.Def.Name));
            cmd.Target = targetPick.Best;
            if (cmd.Target != null) return cmd;

            var attackable = theirs.Where(c => !game.IsProtected(c)).ToList();
            if (tokens.Any(t => DirectWords.Contains(t)) || attackable.Count == 0)
            {
                cmd.Direct = true;
                return cmd;
            }
            if (attackable.Count == 1)
            {
                cmd.Target = attackable[0];
                return cmd;
            }
            return Problem(cmd, Loc.Get("voice.which_target"));
        }

        /// <summary>
        /// Commands that play a card from the hand: "استدعِ ماجرون"، "استخدم شعاع النواة على تيتانوكس"،
        /// "ضع مرآة البلور"، "العب قلب البركان". Returns null when the sentence is about creatures on the table.
        /// </summary>
        static VoiceCommand ParseHandPlay(Game game, int player, Context ctx, int attackAt, int guardAt)
        {
            var tokens = ctx.Tokens;
            var me = game.Players[player];
            var foe = game.Opponent(player);
            bool playVerb = tokens.Any(t => IsAny(t, PlayWords));
            bool boardVerb = attackAt >= 0 || guardAt >= 0;

            var inHand = FindNameMentions(ctx, me.Hand, c => c.Def).OrderBy(m => m.Index).ThenBy(m => m.Distance).ToList();
            var onBoardIds = new HashSet<string>(me.LivingCreatures.Where(c => NameMatch(ctx, c, out _) != null).Select(c => c.Def.Id));

            foreach (var m in inHand)
            {
                var card = m.Item;
                var cmd = new VoiceCommand { HandCard = card };
                switch (card.Def.Type)
                {
                    case CardType.Creature:
                        // "ماجرون اهجم" means the one on the table if there is one; "استدعِ ماجرون" means the one in hand.
                        if (!playVerb && (onBoardIds.Contains(card.Def.Id) || attackAt >= 0)) continue;
                        cmd.Intent = VoiceIntent.Summon;
                        cmd.SummonPosition = guardAt >= 0 ? Position.Guard : Position.Attack;
                        return cmd;

                    case CardType.Trap:
                        cmd.Intent = VoiceIntent.SetTrap;
                        return cmd;

                    case CardType.Field:
                        cmd.Intent = VoiceIntent.PlayField;
                        return cmd;

                    case CardType.Technique:
                        cmd.Intent = VoiceIntent.UseTechnique;
                        if (!Game.TechniqueNeedsTarget(card.Def)) return cmd;
                        var side = (Game.TechniqueTargetsEnemy(card.Def) ? foe : me).LivingCreatures.ToList();
                        // Everything after the technique's name describes the target.
                        var pick = PickBest(ctx, side, side, m.Index + m.Length - 1, Role.Target, skipFrom: m.Index, skipTo: m.Index + m.Length);
                        if (pick.Ambiguous != null) return Problem(cmd, Loc.Get("voice.ambiguous", pick.Best.Def.Name, pick.Ambiguous.Def.Name));
                        cmd.Target = pick.Best;
                        if (cmd.Target == null)
                        {
                            if (side.Count == 1) cmd.Target = side[0];
                            else return Problem(cmd, Loc.Get(side.Count == 0 ? "voice.no_tech_target" : "voice.which_tech_target"));
                        }
                        return cmd;
                }
            }

            // "ضع الفخ" with a single trap in hand needs no name.
            if (tokens.Any(t => TrapWords.Contains(t)))
            {
                var traps = me.Hand.Where(c => c.Def.Type == CardType.Trap).ToList();
                if (traps.Count == 1) return new VoiceCommand { Intent = VoiceIntent.SetTrap, HandCard = traps[0] };
                return Problem(new VoiceCommand { Intent = VoiceIntent.SetTrap }, Loc.Get(traps.Count == 0 ? "voice.no_trap" : "voice.which_trap"));
            }

            if (playVerb && !boardVerb)
            {
                var creatures = me.Hand.Where(c => c.Def.Type == CardType.Creature).ToList();
                return Problem(new VoiceCommand { Intent = VoiceIntent.Summon },
                    Loc.Get(creatures.Count == 0 ? "voice.no_creature_in_hand" : "voice.which_card"));
            }
            return null;
        }

        // ---------------------------------------------------------------- describing creatures

        enum Role { Actor, Target }

        sealed class Context
        {
            public readonly List<string> Tokens;
            public readonly List<bool> Instrument;
            public Context(List<string> tokens, List<bool> instrument)
            {
                Tokens = tokens;
                Instrument = instrument.Count == tokens.Count ? instrument : tokens.Select(_ => false).ToList();
            }
        }

        struct Pick { public CreatureState Best; public CreatureState Ambiguous; }

        /// <summary>
        /// Which role a word at <paramref name="i"/> describes: "يا"/"بـ"/"with" before it mean the attacker,
        /// "على"/"ضد"/"against" mean the target; otherwise words before the verb describe the attacker and words after it the target.
        /// </summary>
        static Role RoleAt(Context ctx, int i, int pivot)
        {
            if (ctx.Instrument[i]) return Role.Actor;
            for (int k = i - 1; k >= Math.Max(0, i - 3); k--)
            {
                var t = ctx.Tokens[k];
                if (ActorMarks.Contains(t)) return Role.Actor;
                if (TargetPreps.Contains(t)) return Role.Target;
            }
            return i < pivot ? Role.Actor : Role.Target;
        }

        /// <summary>
        /// Scores each creature against the sentence. A spoken name is strong evidence wherever it is said
        /// (it can only be one creature); descriptions ("البلوري"، "الأقوى"، "الثاني") only count for the role
        /// the word sits in, so "البلوري يهاجم الناري" picks my crystal creature and their magma one.
        /// </summary>
        static Pick PickBest(Context ctx, List<CreatureState> candidates, List<CreatureState> side, int pivot, Role role, int skipFrom = -1, int skipTo = -1)
        {
            var scored = new List<(CreatureState c, int score)>();
            if (candidates.Count == 0) return default;
            int maxAtk = side.Max(c => c.Def.Attack + c.TempAttack);
            int minAtk = side.Min(c => c.Def.Attack + c.TempAttack);
            foreach (var c in candidates)
            {
                int score = 0;
                var nm = NameMatch(ctx, c, out _, skipFrom, skipTo);
                if (nm != null)
                {
                    score += 10 - nm.Value.Distance;
                    if (RoleAt(ctx, nm.Value.Index, pivot) == role) score += 2;
                }
                var factionWords = FactionWords.TryGetValue(c.Def.Faction, out var fw) ? fw : Array.Empty<string>();
                int atk = c.Def.Attack + c.TempAttack;
                int describe = 0;
                for (int i = 0; i < ctx.Tokens.Count; i++)
                {
                    if (i >= skipFrom && i < skipTo) continue;
                    if (RoleAt(ctx, i, pivot) != role) continue;
                    var t = ctx.Tokens[i];
                    // "بأقوى"، "والبلوري"، "للناري": drop a glued one-letter prefix.
                    if (t.Length > 3 && "وبلف".IndexOf(t[0]) >= 0 && !factionWords.Contains(t)) t = StripArticle(t.Substring(1));
                    if (factionWords.Contains(t)) describe += 4;
                    else if (side.Count > 1 && StrongestWords.Contains(t) && atk == maxAtk) describe += 4;
                    else if (side.Count > 1 && WeakestWords.Contains(t) && atk == minAtk) describe += 4;
                    else if (Ordinals.TryGetValue(t, out var slot) && c.Slot == slot) describe += 3;
                }
                score += describe;
                if (score > 0) scored.Add((c, score));
            }
            if (scored.Count == 0) return default;
            var ordered = scored.OrderByDescending(s => s.score).ThenBy(s => s.c.Slot).ToList();
            var pick = new Pick { Best = ordered[0].c };
            // Two different cards fit equally well → ask. Two copies of the same card → either is fine.
            if (ordered.Count > 1 && ordered[1].score == ordered[0].score && ordered[1].c.Def.Id != ordered[0].c.Def.Id)
                pick.Ambiguous = ordered[1].c;
            return pick;
        }

        static bool CanAttackNow(Game g, CreatureState c) =>
            g.Validate(new Attack { Player = c.Owner, AttackerId = c.InstanceId, TargetId = null }) is var e &&
            e != ActionError.InGuardPosition && e != ActionError.Frozen && e != ActionError.AlreadyAttacked &&
            e != ActionError.SummonedThisTurn && e != ActionError.CreatureNotFound;

        static VoiceCommand Unknown(VoiceCommand c, string why) { c.Intent = VoiceIntent.Unknown; c.Problem = why; return c; }
        static VoiceCommand Problem(VoiceCommand c, string why) { c.Problem = why; return c; }

        static bool IsAny(string token, string[] words) =>
            words.Any(w => w == token || (w.Length >= 4 && token.Length >= 4 && Levenshtein(w, token) <= 1));

        /// <summary>True when the word is one of the verbs, in any person or tense ("اهجم"، "يهاجم"، "هاجمه"، "attacks").</summary>
        static bool IsVerb(string token, string[] stems, string[] exact)
        {
            if (exact.Contains(token)) return true;
            foreach (var s in stems)
            {
                if (token == s) return true;
                if (token.Length >= s.Length && token.Length <= s.Length + 4 && token.Contains(s)) return true;
                if (s.Length >= 4 && token.Length >= 4 && Levenshtein(s, token) <= 1) return true;
            }
            return false;
        }

        static int IndexOfVerb(List<string> tokens, string[] stems, string[] exact)
        {
            for (int i = 0; i < tokens.Count; i++)
                if (IsVerb(tokens[i], stems, exact)) return i;
            return -1;
        }

        struct NameMention<T> { public T Item; public int Index; public int Length; public int Distance; }

        static NameMention<CreatureState>? NameMatch(Context ctx, CreatureState c, out int distance, int skipFrom = -1, int skipTo = -1)
        {
            var found = FindNameMentions(ctx, new[] { c }, x => x.Def, skipFrom, skipTo);
            distance = found.Count > 0 ? found[0].Distance : int.MaxValue;
            return found.Count > 0 ? found[0] : (NameMention<CreatureState>?)null;
        }

        /// <summary>Finds where each card's name (or alias) is said, allowing small slips and a joined "بـ"/"و"/"ل".</summary>
        static List<NameMention<T>> FindNameMentions<T>(Context ctx, IEnumerable<T> items, Func<T, CardDefinition> def, int skipFrom = -1, int skipTo = -1)
        {
            var tokens = ctx.Tokens;
            var found = new List<NameMention<T>>();
            var seenDefs = new HashSet<string>();
            foreach (var item in items)
            {
                var d = def(item);
                if (!seenDefs.Add(d.Id) && typeof(T) == typeof(CardInstance)) continue; // Copies in hand: the first is enough.
                NameMention<T>? best = null;
                foreach (var name in d.SpokenNames())
                {
                    var nameTokens = Tokens(name).Where(t => !Fillers.Contains(t)).ToList();
                    if (nameTokens.Count == 0) continue;
                    string joined = string.Join(" ", nameTokens);
                    for (int i = 0; i + nameTokens.Count <= tokens.Count; i++)
                    {
                        if (skipFrom >= 0 && i < skipTo && i + nameTokens.Count > skipFrom) continue;
                        string window = string.Join(" ", tokens.Skip(i).Take(nameTokens.Count));
                        int dist = Levenshtein(joined, window);
                        // "بماجرون"، "وماجرون"، "لماجرون": a one-letter prefix glued to the name.
                        if (window.Length > joined.Length && "وبلف".IndexOf(window[0]) >= 0)
                            dist = Math.Min(dist, Levenshtein(joined, window.Substring(1)));
                        if (dist <= Allowed(joined.Length) && (best == null || dist < best.Value.Distance))
                            best = new NameMention<T> { Item = item, Index = i, Length = nameTokens.Count, Distance = dist };
                    }
                }
                if (best != null) found.Add(best.Value);
            }
            return found;
        }

        static int Allowed(int length) => length >= 8 ? 2 : length >= 4 ? 1 : 0;

        public static int Levenshtein(string a, string b)
        {
            if (a == b) return 0;
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                (prev, cur) = (cur, prev);
            }
            return prev[b.Length];
        }
    }
}
