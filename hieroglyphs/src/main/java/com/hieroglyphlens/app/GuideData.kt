package com.hieroglyphlens.app

// Generated from Unicode names (EGYPTIAN HIEROGLYPH …) so each sign matches its Gardiner code.

object GuideData {
    data class Sign(val glyphs: String, val code: String, val sound: String, val meaning: String, val note: String)
    data class King(val name: String, val where: String, val throne: String, val throneGlyphs: String, val throneCodes: String, val birth: String, val birthGlyphs: String, val birthCodes: String, val note: String)
    data class God(val name: String, val look: String)

    val ALPHABET = listOf(
        Sign("𓄿", "G1", "ꜣ", "a (glottal stop)", "Egyptian vulture"),
        Sign("𓇋", "M17", "j / ꞽ", "i, y", "Flowering reed"),
        Sign("𓇌", "M17A", "y", "y", "Two reeds"),
        Sign("𓂝", "D36", "ꜥ", "a (deep ‘ayn, like Arabic ع)", "Forearm"),
        Sign("𓅱", "G43", "w", "w, u", "Quail chick"),
        Sign("𓏲", "Z7", "w", "w, u (hieratic form of the chick)", "Coil"),
        Sign("𓃀", "D58", "b", "b", "Foot"),
        Sign("𓊪", "Q3", "p", "p", "Stool"),
        Sign("𓆑", "I9", "f", "f", "Horned viper"),
        Sign("𓅓", "G17", "m", "m", "Owl"),
        Sign("𓈖", "N35", "n", "n", "Water ripple"),
        Sign("𓂋", "D21", "r", "r", "Mouth"),
        Sign("𓉔", "O4", "h", "h", "Reed shelter"),
        Sign("𓎛", "V28", "ḥ", "emphatic h (Arabic ح)", "Twisted flax"),
        Sign("𓐍", "Aa1", "ḫ", "kh (Arabic خ)", "Placenta or sieve"),
        Sign("𓄡", "F32", "ẖ", "softer kh", "Animal belly with teats"),
        Sign("𓊃", "O34", "z", "z / s", "Door bolt"),
        Sign("𓋴", "S29", "s", "s", "Folded cloth"),
        Sign("𓈙", "N37", "š", "sh (Arabic ش)", "Pool"),
        Sign("𓈎", "N29", "ḳ / q", "q (Arabic ق)", "Hill slope"),
        Sign("𓎡", "V31", "k", "k", "Basket with handle"),
        Sign("𓎼", "W11", "g", "hard g", "Jar stand"),
        Sign("𓏏", "X1", "t", "t", "Bread loaf"),
        Sign("𓍿", "V13", "ṯ", "tch", "Tethering rope"),
        Sign("𓂧", "D46", "d", "d", "Hand"),
        Sign("𓆓", "I10", "ḏ", "dj", "Cobra"),
    )

    val WORDS = listOf(
        Sign("𓋹", "S34", "ꜥnḫ", "life", "The ankh. Gods hold it to the king's nose: they are giving him life."),
        Sign("𓊽", "R11", "ḏd", "stability, endurance", "The djed pillar, backbone of Osiris."),
        Sign("𓌀", "S40", "wꜣs", "dominion, power", "The was-sceptre carried by gods."),
        Sign("𓏙𓋹𓊽𓌀", "X8 S34 R11 S40", "dj ꜥnḫ ḏd wꜣs", "given life, stability and dominion", "Ends countless royal captions, often followed by ‘like Ra forever’."),
        Sign("𓇓𓆤", "M23 L2", "nswt-bjtj", "King of Upper and Lower Egypt", "Sedge and bee. Introduces the king's throne name (the first cartouche)."),
        Sign("𓅭𓇳", "G39 N5", "sꜣ-Rꜥ", "Son of Ra", "Duck and sun disc. Introduces the king's birth name (the second cartouche)."),
        Sign("𓎟𓇾𓇾", "V30 N16 N16", "nb-tꜣwj", "Lord of the Two Lands", "Basket over two land signs: Upper and Lower Egypt."),
        Sign("𓎟𓈍𓏥", "V30 N28 Z2", "nb-ḫꜥw", "Lord of Appearances / Crowns", "Often stands before the birth name."),
        Sign("𓊹𓄤", "R8 F35", "nṯr nfr", "the good god", "A title of the living king."),
        Sign("𓇋𓏠𓈖", "M17 Y5 N35", "Jmn", "Amun", "Reed, gaming board, water: ‘the Hidden One’, god of Karnak. Often written first in a name out of respect."),
        Sign("𓇋𓏠𓈖𓇳", "M17 Y5 N35 N5", "Jmn-Rꜥ", "Amun-Ra", "King of the gods, lord of Karnak."),
        Sign("𓌸𓇋𓇋", "U6 M17 M17", "mrj", "beloved (of)", "Hoe. In mrj-Jmn ‘beloved of Amun’ inside cartouches."),
        Sign("𓊵𓏏𓊪", "R4 X1 Q3", "ḥtp", "offering; peace, satisfied", "Loaf on a reed mat."),
        Sign("𓇓𓊵𓏙", "M23 R4 X8", "ḥtp-dj-nswt", "an offering which the king gives", "Opens the offering formula on tomb walls and stelae. ‘King’ is written first, out of respect."),
        Sign("𓆓𓂧𓌃", "I10 D46 S43", "ḏd-mdw", "words spoken (by…)", "Introduces the speech of a god or king in a caption."),
        Sign("𓇳", "N5", "Rꜥ", "Ra, sun; day", "Also the determinative for time words."),
        Sign("𓅃", "G5", "Ḥr", "Horus", "Falcon. Begins the king's Horus name."),
        Sign("𓆄", "H6", "mꜣꜥt", "Maat: truth, order, justice", "Ostrich feather. The king offers a small Maat figure to the gods."),
        Sign("𓂀", "D10", "wḏꜣt", "the Eye of Horus", "Healing and wholeness."),
        Sign("𓉐𓉻", "O1 O29", "pr-ꜥꜣ", "‘Great House’: pharaoh", "The palace, later the king himself."),
        Sign("𓇼", "N14", "sbꜣ / dwꜣ", "star; to adore", "Stars cover tomb and temple ceilings."),
        Sign("𓅨", "G36", "wr", "great", "Swallow."),
        Sign("𓍷", "V10", "šnw", "cartouche", "An oval rope ring around royal names: protection by encircling."),
        Sign("𓏤", "Z1", "", "‘this sign means the thing shown’", "A single stroke after a sign."),
        Sign("𓏥", "Z2", "", "plural", "Three strokes after a word."),
        Sign("𓀀", "A1", "", "determinative: man, person", "Determinatives are not read aloud; they show what kind of word it is."),
        Sign("𓁐", "B1", "", "determinative: woman", ""),
        Sign("𓀭", "A40", "", "determinative: god, king", ""),
        Sign("𓈉", "N25", "", "determinative: foreign land, desert", "Three hills: names of foreign countries and enemies."),
    )

    val KINGS = listOf(
        King("Hatshepsut", "Deir el-Bahari, Karnak (obelisks, Red Chapel)", "Mꜣꜥt-kꜣ-Rꜥ (Maatkare): ‘Truth is the soul of Ra’", "𓇳𓆄𓂓", "N5 H6 D28", "Ḫnmt-Jmn Ḥꜣt-šps.wt (Hatshepsut): ‘Foremost of noble women’", "𓇋𓏠𓈖𓄂𓀻", "M17 Y5 N35 F4 A50", "Female king of the 18th Dynasty. Many of her names were later hacked out."),
        King("Thutmose III", "Karnak (Festival Hall, Annals), Deir el-Bahari", "Mn-ḫpr-Rꜥ (Menkheperre): ‘Lasting is the form of Ra’", "𓇳𓏠𓆣", "N5 Y5 L1", "Ḏḥwtj-ms (Djehutymes): ‘Thoth is born’", "𓅝𓄟𓋴", "G26 F31 S29", "The most common cartouche on scarabs and at Karnak."),
        King("Amenhotep III", "Luxor Temple (colonnade, sun court), Colossi of Memnon", "Nb-mꜣꜥt-Rꜥ (Nebmaatre): ‘Lord of truth is Ra’", "𓇳𓆄𓎟", "N5 H6 V30", "Jmn-ḥtp ḥqꜣ-Wꜣst (Amenhotep, ruler of Thebes)", "𓇋𓏠𓈖𓊵𓏏𓊪𓋾𓋆", "M17 Y5 N35 R4 X1 Q3 S38 R19", "Builder of Luxor Temple's inner part."),
        King("Tutankhamun", "Luxor Temple (Opet reliefs, later taken over by Horemheb), Valley of the Kings", "Nb-ḫprw-Rꜥ (Nebkheperure): ‘Lord of forms is Ra’", "𓇳𓆣𓏥𓎟", "N5 L1 Z2 V30", "Twt-ꜥnḫ-Jmn (Tutankhamun): ‘Living image of Amun’", "𓇋𓏠𓈖𓏏𓅱𓏏𓋹", "M17 Y5 N35 X1 G43 X1 S34", "His cartouches are often recut with Horemheb's names."),
        King("Seti I", "Karnak Hypostyle Hall (north half), Qurna temple, Abydos", "Mn-mꜣꜥt-Rꜥ (Menmaatre): ‘Lasting is the truth of Ra’", "𓇳𓏠𓆄", "N5 Y5 H6", "Stj (Sety), followed by mrj-n-Ptḥ ‘beloved of Ptah’", "𓃩𓏏𓇋𓇋", "E20 X1 M17 M17", "The Seth animal in his name is sometimes replaced by an Osiris figure. Signs shown: the Sety part."),
        King("Ramesses II", "Luxor Temple (pylon, court), Karnak Hypostyle Hall, Ramesseum", "Wsr-mꜣꜥt-Rꜥ stp-n-Rꜥ (Usermaatre Setepenre): ‘The truth of Ra is strong, chosen of Ra’", "𓇳𓄊𓆄𓍉𓈖𓇳", "N5 F12 H6 U21 N35 N5", "Rꜥ-ms-sw mrj-Jmn (Ramesses Meryamun): ‘Ra bore him, beloved of Amun’", "𓇳𓄟𓋴𓇓𓌸𓇋𓏠𓈖", "N5 F31 S29 M23 U6 M17 Y5 N35", "The commonest names in Luxor. Look for a seated Maat goddess with a feather inside the throne name."),
        King("Ramesses III", "Medinet Habu, Karnak (temple in the first court)", "Wsr-mꜣꜥt-Rꜥ mrj-Jmn (Usermaatre Meryamun)", "𓇳𓄊𓆄𓌸𓇋𓏠𓈖", "N5 F12 H6 U6 M17 Y5 N35", "Rꜥ-ms-sw ḥqꜣ-Jwnw (Ramesses, ruler of Heliopolis)", "𓇳𓄟𓋴𓇓𓋾𓉺", "N5 F31 S29 M23 S38 O28", "Throne name starts like Ramesses II's: the ending differs."),
        King("Alexander the Great", "Luxor Temple (bark shrine behind the court of Amenhotep III)", "Stp-n-Rꜥ mrj-Jmn (Setepenre Meryamun)", "𓇳𓍉𓈖𓌸𓇋𓏠𓈖", "N5 U21 N35 U6 M17 Y5 N35", "ꜣlksjndrs (Alexandros)", "𓄿𓃭𓎡𓋴𓇋𓈖𓂧𓂋𓋴", "G1 E23 V31 S29 M17 N35 D46 D21 S29", "Shown as a pharaoh offering to Amun-Min."),
    )

    val GODS = listOf(
        God("Amun / Amun-Ra", "Man with a crown of two tall plumes, sometimes blue skin. Lord of Karnak."),
        God("Mut", "Woman with a vulture headdress and the double crown. Wife of Amun."),
        God("Khonsu", "Young man with a sidelock, tight cap, and moon disc in a crescent; holds crook, flail and was. Son of Amun and Mut."),
        God("Amun-Min (Kamutef)", "Wrapped figure, ithyphallic, one arm raised behind a flail, two plumes. Fertility form of Amun; common at Luxor Temple."),
        God("Montu", "Falcon head with sun disc and two plumes. War god of Thebes."),
        God("Ra-Horakhty", "Falcon head with a sun disc and cobra."),
        God("Horus", "Falcon or falcon-headed man with the double crown."),
        God("Hathor", "Woman with cow horns around a sun disc, or a cow; at Dendera a face with cow ears."),
        God("Osiris", "Mummiform, green or black skin, white crown with feathers (atef), crook and flail."),
        God("Isis", "Woman with a throne sign on her head, or horns and disc like Hathor."),
        God("Thoth", "Ibis head, often writing on a palette; or a baboon."),
        God("Anubis", "Jackal head; embalmer and guide of the dead."),
        God("Ptah", "Mummiform, close-fitting cap, straight beard, holding a combined sceptre."),
        God("Maat", "Woman with a single ostrich feather on her head."),
        God("Sekhmet", "Lioness head with sun disc; many statues in the Mut temple at Karnak."),
        God("The king", "Crowns: white (Upper Egypt), red (Lower), double, blue war crown (khepresh), nemes headcloth. Usually offering, receiving life, or smiting enemies."),
    )
}
