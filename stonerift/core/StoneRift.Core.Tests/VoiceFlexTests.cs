using System.Linq;
using StoneRift.Core;
using Xunit;
using static StoneRift.Core.Tests.TestKit;

namespace StoneRift.Core.Tests
{
    /// <summary>Any sentence that means "this creature attacks that one" should work, not one fixed template.</summary>
    public class VoiceFlexTests
    {
        /// <summary>Me: Magron (magma, 2400) + Quarton (crystal, 400). Foe: Mirror Warden (crystal, 1400) + Wahaj (magma, 700).</summary>
        static (Game g, CreatureState magron, CreatureState quarton, CreatureState warden, CreatureState wahaj) Board()
        {
            var g = EmptyMatch();
            var magron = Summon(g, 0, "magron");
            var quarton = Summon(g, 0, "quarton");
            EndTurn(g);
            var warden = Summon(g, 1, "mirror_warden");
            var wahaj = Summon(g, 1, "wahaj");
            EndTurn(g); EndTurn(g); EndTurn(g);
            return (g, magron, quarton, warden, wahaj);
        }

        [Theory]
        [InlineData("اجعل ماجرون يهاجم حارس المرايا")]
        [InlineData("دع التنين يضرب الحارس")]
        [InlineData("خلي ماجرون يدمر الحارس")]
        [InlineData("ماجرون ضد الحارس")]
        [InlineData("هاجم بماجرون على حارس المرايا")]
        [InlineData("هاجم الحارس بالتنين")]
        [InlineData("أريد أن يهاجم ماجرون حارسَ المرايا")]
        [InlineData("انقض يا تنين الحمم على الحارس")]
        [InlineData("make Magron hit the warden")]
        [InlineData("Magron attacks the warden")]
        [InlineData("magron vs warden")]
        [InlineData("send magron against the warden")]
        [InlineData("هاجم بأقوى كائن عندي على الحارس")]
        public void ManyWaysToSayTheSameAttack(string heard)
        {
            var (g, magron, _, warden, _) = Board();
            var cmd = VoiceCommandParser.Parse(g, 0, heard);
            Assert.Equal(VoiceIntent.Attack, cmd.Intent);
            Assert.Same(magron, cmd.Actor);
            Assert.Same(warden, cmd.Target);
        }

        [Theory]
        [InlineData("خلي البلوري يهاجم الناري")]
        [InlineData("الكائن البلوري يهاجم الكائن الناري")]
        [InlineData("crystal one attack the fire one")]
        public void DescribedByFaction(string heard)
        {
            var (g, _, quarton, _, wahaj) = Board();
            var cmd = VoiceCommandParser.Parse(g, 0, heard);
            Assert.Same(quarton, cmd.Actor);
            Assert.Same(wahaj, cmd.Target);
        }

        [Fact]
        public void SameFactionWordOnBothSidesFollowsTheSentence()
        {
            var (g, magron, _, warden, _) = Board();
            // "الناري" before the verb is mine (Magron); "البلوري" after it is theirs (the warden).
            var cmd = VoiceCommandParser.Parse(g, 0, "الناري يهاجم البلوري");
            Assert.Same(magron, cmd.Actor);
            Assert.Same(warden, cmd.Target);
        }

        [Theory]
        [InlineData("أقوى كائن عندي يهاجم أضعف كائن عنده")]
        [InlineData("my strongest attacks their weakest")]
        public void DescribedByStrength(string heard)
        {
            var (g, magron, _, _, wahaj) = Board();
            var cmd = VoiceCommandParser.Parse(g, 0, heard);
            Assert.Same(magron, cmd.Actor);
            Assert.Same(wahaj, cmd.Target);
        }

        [Fact]
        public void DirectAttackInStandardArabic()
        {
            var g = EmptyMatch();
            var magron = Summon(g, 0, "magron");
            EndTurn(g);
            Summon(g, 1, "wahaj");
            EndTurn(g);
            var cmd = VoiceCommandParser.Parse(g, 0, "ماجرون، هاجم الخصم مباشرة");
            Assert.Same(magron, cmd.Actor);
            Assert.True(cmd.Direct);
        }

        [Fact]
        public void TwoEqualCandidatesAsk()
        {
            var g = EmptyMatch();
            Summon(g, 0, "quarton");
            Summon(g, 0, "mirror_warden");
            EndTurn(g);
            Summon(g, 1, "wahaj");
            EndTurn(g); EndTurn(g); EndTurn(g);
            var cmd = VoiceCommandParser.Parse(g, 0, "البلوري يهاجم وهج");
            Assert.Null(cmd.ToAction(0));
            Assert.Contains("كوارتون", cmd.Problem);
        }

        [Theory]
        [InlineData("أنهِ الدور")]
        [InlineData("انتهيت")]
        [InlineData("pass")]
        public void EndTurnInOtherWords(string heard)
        {
            var (g, _, _, _, _) = Board();
            Assert.Equal(VoiceIntent.EndTurn, VoiceCommandParser.Parse(g, 0, heard).Intent);
        }

        [Theory]
        [InlineData("استدعِ ماجرون", "magron", VoiceIntent.Summon)]
        [InlineData("أنزل حارس المرايا في وضع الدفاع", "mirror_warden", VoiceIntent.Summon)]
        [InlineData("summon Magron", "magron", VoiceIntent.Summon)]
        [InlineData("فعّل قلب البركان", "volcano_heart", VoiceIntent.PlayField)]
        [InlineData("ضع مرآة البلور", "crystal_mirror", VoiceIntent.SetTrap)]
        [InlineData("استخدم بلورة طاقة", "energy_crystal", VoiceIntent.UseTechnique)]
        public void PlayingFromHandInStandardArabic(string heard, string cardId, VoiceIntent intent)
        {
            var g = EmptyMatch();
            foreach (var id in new[] { "magron", "mirror_warden", "volcano_heart", "crystal_mirror", "energy_crystal" })
                g.DebugAddToHand(0, Card(id));
            var cmd = VoiceCommandParser.Parse(g, 0, heard);
            Assert.Equal(intent, cmd.Intent);
            Assert.Equal(cardId, cmd.HandCard?.Def.Id);
            if (cardId == "mirror_warden") Assert.Equal(Position.Guard, cmd.SummonPosition);
        }

        [Fact]
        public void MessagesFollowTheLanguage()
        {
            var (g, _, _, _, _) = Board();
            try
            {
                Loc.Current = Lang.En;
                Assert.Equal(Loc.Get("voice.unknown"), VoiceCommandParser.Parse(g, 0, "blah blah").Problem);
                Assert.Contains("understand", VoiceCommandParser.Parse(g, 0, "blah blah").Problem);
            }
            finally { Loc.Current = Lang.Ar; }
        }

        [Fact]
        public void EveryCardHasStandardArabicAndEnglishText()
        {
            foreach (var c in Db.Cards)
            {
                Assert.False(string.IsNullOrWhiteSpace(c.TextAr), c.Id);
                Assert.False(string.IsNullOrWhiteSpace(c.TextEn), c.Id);
                // Common Egyptian-dialect words must not appear in card text.
                foreach (var w in new[] { "لما ", "يقدر", "اللي", "بتاع", "محدش", "إيدك", "مية ", "زيادة.", "بس " })
                    Assert.DoesNotContain(w, c.TextAr);
            }
        }
    }
}
