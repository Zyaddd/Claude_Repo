package com.hieroglyphlens.app

import android.app.Activity
import android.graphics.Typeface
import android.os.Bundle
import android.view.Gravity
import android.view.View
import android.widget.GridLayout
import android.widget.LinearLayout
import android.widget.ScrollView
import com.hieroglyphlens.app.Ui.card
import com.hieroglyphlens.app.Ui.chip
import com.hieroglyphlens.app.Ui.dp
import com.hieroglyphlens.app.Ui.dpi
import com.hieroglyphlens.app.Ui.lp
import com.hieroglyphlens.app.Ui.margins
import com.hieroglyphlens.app.Ui.text
import com.hieroglyphlens.app.Ui.topBar

/** An offline pocket guide: how to read, the alphabet, common words, royal names and gods. */
class GuideActivity : Activity() {

    private lateinit var body: LinearLayout
    private lateinit var scroll: ScrollView
    private val anchors = LinkedHashMap<String, View>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        body = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dpi(14), 0, dpi(14), dpi(30))
        }
        scroll = ScrollView(this).apply { addView(body) }

        val jump = LinearLayout(this).apply { setPadding(dpi(10), 0, dpi(10), dpi(8)) }
        val jumpScroll = android.widget.HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(jump)
        }

        section("How to read", "How to read")
        add(card(text(
            "1. Find the direction. People, birds and animals face the start of the line: if they look right, read from the right. Columns read top to bottom.\n\n" +
                "2. Signs are grouped in neat squares; read a square top to bottom, front to back.\n\n" +
                "3. Look for cartouches: the ovals hold a king's names. The sedge and bee (nswt-bjtj) come before the throne name, the duck and sun (sꜣ-Rꜥ) before the birth name.\n\n" +
                "4. Most signs are sounds (like an alphabet, but without vowels). Some stand for a whole word, and some (determinatives) are silent pictures showing what kind of word it is.\n\n" +
                "5. Captions sit next to the figure who speaks or acts. A scene of the king offering usually reads: ‘Giving wine to his father Amun-Ra, that he may be given life.’",
            15f,
        )))

        section("The alphabet", "Alphabet")
        add(grid(GuideData.ALPHABET))

        section("Words you'll see everywhere", "Words")
        GuideData.WORDS.forEach { add(signRow(it), 8) }

        section("Royal names at Luxor", "Kings")
        GuideData.KINGS.forEach { add(kingCard(it), 8) }

        section("Recognising the gods", "Gods")
        GuideData.GODS.forEach { g ->
            add(card(text(g.name, 16f, Ui.GOLD, bold = true), text(g.look, 14f).apply { margins(this@GuideActivity, t = 4) }), 8)
        }

        add(text("Signs are drawn with the phone's hieroglyph font, so details differ from the carved versions.", 12f, Ui.MUTED), 20)

        anchors.keys.forEach { name ->
            jump.addView(chip(name) { anchors[name]?.let { v -> scroll.smoothScrollTo(0, v.top - dpi(6)) } }.margins(this, r = 6))
        }

        setContentView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            addView(topBar("Pocket guide", { finish() }))
            addView(jumpScroll)
            addView(scroll, LinearLayout.LayoutParams(-1, 0, 1f))
        })
    }

    private fun section(title: String, anchor: String) {
        val v = text(title.uppercase(), 12f, Ui.GOLD, bold = true).apply { letterSpacing = 0.08f }
        add(v, 20)
        (v.layoutParams as LinearLayout.LayoutParams).bottomMargin = dpi(6)
        anchors[anchor] = v
    }

    private fun add(v: View, top: Int = 0) {
        if (v.layoutParams == null) v.layoutParams = lp()
        (v.layoutParams as LinearLayout.LayoutParams).topMargin = dpi(top)
        body.addView(v)
    }

    private fun glyph(s: String, size: Float) = text(s, size, Ui.GOLD).apply { includeFontPadding = true }

    private fun grid(signs: List<GuideData.Sign>) = GridLayout(this).apply {
        columnCount = 4
        val w = (resources.displayMetrics.widthPixels - dpi(28)) / 4
        signs.forEach { s ->
            addView(LinearLayout(this@GuideActivity).apply {
                orientation = LinearLayout.VERTICAL
                gravity = Gravity.CENTER_HORIZONTAL
                background = Ui.rounded(Ui.CARD, dp(10f))
                setPadding(dpi(4), dpi(8), dpi(4), dpi(8))
                addView(glyph(s.glyphs, 30f))
                addView(text(s.sound, 16f, Ui.SAND, bold = true))
                addView(text(s.meaning, 11f, Ui.MUTED).apply { gravity = Gravity.CENTER; maxLines = 2 })
                addView(text("${s.code} · ${s.note}", 10f, Ui.MUTED).apply { gravity = Gravity.CENTER; maxLines = 2 })
            }, GridLayout.LayoutParams().apply {
                width = w - dpi(6)
                setMargins(dpi(3), dpi(3), dpi(3), dpi(3))
            })
        }
    }

    private fun signRow(s: GuideData.Sign): View {
        val texts = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            if (s.sound.isNotBlank()) addView(text(s.sound, 15f, Ui.SAND, italic = true))
            addView(text(s.meaning, 15f, Ui.SAND, bold = true))
            if (s.note.isNotBlank()) addView(text(s.note, 13f, Ui.MUTED))
            addView(text(s.code, 11f, Ui.MUTED).apply { typeface = Typeface.MONOSPACE })
        }
        return card(LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            addView(glyph(s.glyphs, 28f).apply { minWidth = dpi(84) })
            addView(texts, LinearLayout.LayoutParams(0, -2, 1f).apply { leftMargin = dpi(10) })
        })
    }

    private fun cartouche(glyphs: String) = text(glyphs, 28f, Ui.GOLD).apply {
        background = Ui.rounded(0, dp(28f), dpi(2), Ui.GOLD)
        setPadding(dpi(16), dpi(4), dpi(22), dpi(4))
    }

    private fun kingCard(k: GuideData.King) = card(
        text(k.name, 18f, Ui.SAND, bold = true),
        text(k.where, 13f, Ui.GOLD),
        text("Throne name", 11f, Ui.MUTED, bold = true).apply { margins(this@GuideActivity, t = 10) },
        cartouche(k.throneGlyphs).apply { margins(this@GuideActivity, t = 4) },
        text(k.throne, 14f).apply { margins(this@GuideActivity, t = 4) },
        text(k.throneCodes, 11f, Ui.MUTED).apply { typeface = Typeface.MONOSPACE },
        text("Birth name", 11f, Ui.MUTED, bold = true).apply { margins(this@GuideActivity, t = 10) },
        cartouche(k.birthGlyphs).apply { margins(this@GuideActivity, t = 4) },
        text(k.birth, 14f).apply { margins(this@GuideActivity, t = 4) },
        text(k.birthCodes, 11f, Ui.MUTED).apply { typeface = Typeface.MONOSPACE },
        text(k.note, 13f, Ui.MUTED).apply { margins(this@GuideActivity, t = 8) },
    )
}
