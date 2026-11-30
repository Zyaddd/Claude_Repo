using System.Collections.Generic;

namespace StoneRift.Core
{
    public enum Lang { Ar, En }

    /// <summary>
    /// Every sentence the game shows or says, in Modern Standard Arabic and English.
    /// Arabic is the default; the menu can switch to English at any time.
    /// </summary>
    public static class Loc
    {
        public static Lang Current = Lang.Ar;

        public static bool IsArabic => Current == Lang.Ar;

        static readonly Dictionary<string, (string Ar, string En)> Table = new Dictionary<string, (string, string)>
        {
            // Voice commands.
            ["voice.nothing"] = ("لم أسمع شيئًا.", "I didn't hear anything."),
            ["voice.unknown"] = ("لم أفهم الأمر. قل مثلًا: «ماجرون، اهجم الحارس» أو «أنهِ الدور».",
                                  "I didn't understand. Try “Magron, attack the warden” or “end turn”."),
            ["voice.no_actor"] = ("لا يوجد لديك كائن يستطيع ذلك الآن.", "None of your creatures can do that right now."),
            ["voice.which_actor"] = ("أيّ كائناتك تقصد؟ اذكر اسمه.", "Which of your creatures? Say its name."),
            ["voice.which_target"] = ("مَن تهاجم؟ اذكر اسم أحد كائنات الخصم.", "Attack whom? Name one of the opponent's creatures."),
            ["voice.ambiguous"] = ("هل تقصد «{0}» أم «{1}»؟", "Do you mean “{0}” or “{1}”?"),
            ["voice.no_tech_target"] = ("لا يوجد هدف لهذه التقنية.", "This technique has no target."),
            ["voice.which_tech_target"] = ("على أيّ كائن تستخدمها؟ اذكر اسمه.", "Use it on which creature? Say its name."),
            ["voice.no_trap"] = ("لا يوجد فخ في يدك.", "You have no trap in hand."),
            ["voice.which_trap"] = ("أيّ فخ؟ اذكر اسمه.", "Which trap? Say its name."),
            ["voice.no_creature_in_hand"] = ("لا توجد كائنات في يدك.", "You have no creatures in hand."),
            ["voice.which_card"] = ("أيّ بطاقة؟ اذكر اسمها.", "Which card? Say its name."),
        };

        /// <summary>The sentence for <paramref name="key"/> in the current language, with {0}, {1}… filled in.</summary>
        public static string Get(string key, params object[] args)
        {
            if (!Table.TryGetValue(key, out var t)) return key;
            var s = Current == Lang.En ? t.En : t.Ar;
            return args == null || args.Length == 0 ? s : string.Format(s, args);
        }

        /// <summary>Picks the Arabic or English wording, for sentences that live next to the code that shows them.</summary>
        public static string Pick(string ar, string en) => Current == Lang.En ? en : ar;

        /// <summary>Adds or replaces sentences (the Unity layer registers its interface text here).</summary>
        public static void Register(string key, string ar, string en) => Table[key] = (ar, en);

        public static bool Has(string key) => Table.ContainsKey(key);
    }
}
