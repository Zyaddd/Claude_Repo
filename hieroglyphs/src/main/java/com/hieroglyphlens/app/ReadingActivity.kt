package com.hieroglyphlens.app

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.content.Intent
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.Typeface
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.view.inputmethod.EditorInfo
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.ScrollView
import com.hieroglyphlens.app.Ui.card
import com.hieroglyphlens.app.Ui.chip
import com.hieroglyphlens.app.Ui.dp
import com.hieroglyphlens.app.Ui.dpi
import com.hieroglyphlens.app.Ui.lp
import com.hieroglyphlens.app.Ui.margins
import com.hieroglyphlens.app.Ui.text
import com.hieroglyphlens.app.Ui.topBar
import java.text.DateFormat
import java.util.Date

/** Shows one photo with its reading drawn over it, and the full reading below. */
class ReadingActivity : Activity() {

    companion object {
        fun open(ctx: Context, id: String, start: Boolean = false) =
            ctx.startActivity(Intent(ctx, ReadingActivity::class.java).putExtra("id", id).putExtra("start", start))
    }

    private lateinit var store: Store
    private lateinit var entry: Entry
    private lateinit var overlay: OverlayView
    private lateinit var body: LinearLayout
    private lateinit var scroll: ScrollView
    private lateinit var imageBox: FrameLayout
    private val groupCards = ArrayList<View>()
    private val ticker = Handler(Looper.getMainLooper())
    private var layoutMode = 0 // 0 split, 1 photo large, 2 text large
    private val listener: () -> Unit = { render() }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        store = Store(this)
        val id = intent.getStringExtra("id")
        entry = id?.let { store.load(it) } ?: run { finish(); return }

        overlay = OverlayView(this).apply {
            bitmap = BitmapFactory.decodeFile(entry.photo.path)
            onSelect = { i -> highlight(i, scrollTo = true) }
        }
        imageBox = FrameLayout(this).apply {
            setBackgroundColor(Color.BLACK)
            addView(overlay, FrameLayout.LayoutParams(-1, -1))
            addView(chip("Fit") { overlay.resetZoom() }, FrameLayout.LayoutParams(-2, -2, Gravity.BOTTOM or Gravity.END).apply {
                setMargins(dpi(10), dpi(10), dpi(10), dpi(10))
            })
        }
        val handle = text("⇕  photo / text", 12f, Ui.MUTED).apply {
            gravity = Gravity.CENTER
            setPadding(0, dpi(6), 0, dpi(6))
            setOnClickListener { layoutMode = (layoutMode + 1) % 3; applyLayout() }
        }
        body = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dpi(14), dpi(4), dpi(14), dpi(28))
        }
        scroll = ScrollView(this).apply { addView(body) }

        val labels = chip("Labels") { overlay.showLabels = !overlay.showLabels }
        val share = chip("Share") { share() }
        val title = entry.site ?: DateFormat.getDateTimeInstance(DateFormat.MEDIUM, DateFormat.SHORT).format(Date(entry.time))
        setContentView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            addView(topBar(title, { finish() }, labels, share))
            addView(imageBox, LinearLayout.LayoutParams(-1, 0, 1.15f))
            addView(handle)
            addView(scroll, LinearLayout.LayoutParams(-1, 0, 1f))
        })

        if (intent.getBooleanExtra("start", false) && savedInstanceState == null &&
            !entry.readingFile.exists() && Jobs.startedAt(entry.id) == null
        ) {
            Jobs.start(this, entry)
        }
        render()
    }

    override fun onStart() {
        super.onStart()
        Jobs.listen(entry.id, listener)
        render()
    }

    override fun onStop() {
        Jobs.unlisten(entry.id, listener)
        ticker.removeCallbacksAndMessages(null)
        super.onStop()
    }

    private fun applyLayout() {
        val (img, txt) = when (layoutMode) { 1 -> 3f to 1f; 2 -> 0.6f to 2f; else -> 1.15f to 1f }
        (imageBox.layoutParams as LinearLayout.LayoutParams).weight = img
        (scroll.layoutParams as LinearLayout.LayoutParams).weight = txt
        imageBox.requestLayout()
    }

    private fun section(title: String) = text(title.uppercase(), 12f, Ui.GOLD, bold = true).apply {
        letterSpacing = 0.08f
        margins(this@ReadingActivity, b = 6)
    }

    /** Adds a block to the text column with [top] dp above it (other margins kept). */
    private fun add(v: View, top: Int = 10) {
        if (v.layoutParams == null) v.layoutParams = lp()
        (v.layoutParams as ViewGroup.MarginLayoutParams).topMargin = dpi(top)
        body.addView(v)
    }

    private fun render() {
        ticker.removeCallbacksAndMessages(null)
        body.removeAllViews()
        groupCards.clear()
        val started = Jobs.startedAt(entry.id)
        val reading = entry.reading()
        overlay.scanning = started != null
        overlay.groups = if (started == null) reading?.groups.orEmpty() else emptyList()

        when {
            started != null -> renderRunning(started)
            reading != null -> renderReading(reading)
            else -> renderNotRead(entry.error())
        }
    }

    private fun renderRunning(started: Long) {
        val status = text("Reading the signs…", 17f, Ui.SAND, bold = true)
        val tip = text(
            "This usually takes 20–90 seconds. You can leave this screen or take more photos; " +
                "the reading continues and appears in History.", 14f, Ui.MUTED
        ).apply { margins(this@ReadingActivity, t = 6) }
        val row = LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            addView(ProgressBar(this@ReadingActivity).apply { isIndeterminate = true }, LinearLayout.LayoutParams(dpi(28), dpi(28)))
            addView(status.apply { margins(this@ReadingActivity, l = 12) })
        }
        add(card(row, tip), top = 6)
        val tick = object : Runnable {
            override fun run() {
                val s = (System.currentTimeMillis() - started) / 1000
                status.text = "Reading the signs…  ${s}s"
                ticker.postDelayed(this, 1000)
            }
        }
        tick.run()
    }

    private fun renderNotRead(error: String?) {
        val prefs = Prefs(this)
        val msg = when {
            prefs.apiKey.isBlank() -> "Add your Claude API key in Settings, then read this photo."
            error != null -> error
            else -> "This photo hasn't been read yet."
        }
        val buttons = LinearLayout(this).apply {
            addView(chip("Read this photo", filled = true) { Jobs.start(this@ReadingActivity, entry) })
            if (prefs.apiKey.isBlank() || error?.contains("key", ignoreCase = true) == true) {
                addView(chip("Settings") { startActivity(Intent(this@ReadingActivity, SettingsActivity::class.java)) }
                    .margins(this@ReadingActivity, l = 8))
            }
        }
        add(card(text(msg, 15f), buttons.apply { margins(this@ReadingActivity, t = 12) }), top = 6)
        addFooter()
    }

    private fun renderReading(r: Reading) {
        // Summary
        val badge = text("Confidence: ${r.confidence}", 12f, confidenceColor(r.confidence), bold = true)
        add(card(badge, text(r.summary, 16f).apply { margins(this@ReadingActivity, t = 6) }), top = 6)

        if (r.fullTranslation.isNotBlank()) {
            add(section("Translation"), 18)
            val c = card(text(r.fullTranslation, 17f, Ui.SAND))
            if (r.fullTransliteration.isNotBlank()) c.addView(text(r.fullTransliteration, 14f, Ui.MUTED, italic = true).apply { margins(this@ReadingActivity, t = 8) })
            if (r.readingDirection.isNotBlank()) c.addView(text("↳ " + r.readingDirection, 13f, Ui.MUTED).apply { margins(this@ReadingActivity, t = 8) })
            add(c, 0)
        }
        if (r.scene.isNotBlank()) {
            add(section("The scene"), 18)
            add(card(text(r.scene, 15f)), 0)
        }
        if (r.groups.isNotEmpty()) {
            add(section("Names, words and figures · tap to find"), 18)
            r.groups.forEachIndexed { i, g ->
                val c = groupCard(g)
                c.setOnClickListener { highlight(i, scrollTo = false); overlay.focus(i) }
                groupCards += c
                add(c, if (i == 0) 0 else 8)
            }
        }
        if (r.notes.isNotBlank()) {
            add(section("Good to know"), 18)
            add(card(text(r.notes, 15f)), 0)
        }

        add(section("Ask about this photo"), 18)
        val input = EditText(this).apply {
            hint = "e.g. What does the cartouche on the left say?"
            setHintTextColor(Ui.MUTED)
            setTextColor(Ui.SAND)
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_SENTENCES
            imeOptions = EditorInfo.IME_ACTION_SEND
            background = Ui.rounded(Ui.CARD_HI, dp(10f))
            setPadding(dpi(12), dpi(10), dpi(12), dpi(10))
        }
        val ask = chip("Ask and read again", filled = true) {
            Jobs.start(this, entry, input.text.toString().ifBlank { null })
        }
        input.setOnEditorActionListener { _, id, _ -> if (id == EditorInfo.IME_ACTION_SEND) { ask.performClick(); true } else false }
        add(card(input, ask.apply { margins(this@ReadingActivity, t = 10) }), 0)
        addFooter()
    }

    private fun groupCard(g: Group): LinearLayout {
        val color = Ui.kindColor(g.kind)
        val head = LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            addView(View(this@ReadingActivity).apply { background = Ui.rounded(color, dp(5f)) }, LinearLayout.LayoutParams(dpi(10), dpi(10)))
            addView(text(Ui.kindName(g.kind).uppercase(), 11f, color, bold = true).apply { letterSpacing = 0.08f; margins(this@ReadingActivity, l = 8) })
            if (g.confidence != "high") addView(text("· ${g.confidence} confidence", 11f, Ui.MUTED).apply { margins(this@ReadingActivity, l = 6) })
        }
        val c = card(head, text(g.label, 17f, Ui.SAND, bold = true).apply { margins(this@ReadingActivity, t = 4) })
        if (g.hieroglyphs.isNotBlank()) c.addView(text(g.hieroglyphs, 30f, Ui.GOLD).apply { margins(this@ReadingActivity, t = 4) })
        if (g.gardiner.isNotBlank()) c.addView(text(g.gardiner, 12f, Ui.MUTED).apply { typeface = Typeface.MONOSPACE })
        if (g.transliteration.isNotBlank()) c.addView(text(g.transliteration, 15f, Ui.SAND, italic = true).apply { margins(this@ReadingActivity, t = 4) })
        if (g.translation.isNotBlank()) c.addView(text(g.translation, 15f, Ui.SAND).apply { margins(this@ReadingActivity, t = 2) })
        if (g.note.isNotBlank()) c.addView(text(g.note, 13f, Ui.MUTED).apply { margins(this@ReadingActivity, t = 6) })
        return c
    }

    private fun addFooter() {
        add(text(
            "Readings are made by Claude and can be wrong, above all on worn or shadowed walls. " +
                "Treat them as a knowledgeable guess and compare with your guidebook.", 12f, Ui.MUTED
        ), 22)
        add(LinearLayout(this).apply {
            addView(chip("Read again") { Jobs.start(this@ReadingActivity, entry) })
            addView(chip("Delete") { confirmDelete() }.margins(this@ReadingActivity, l = 8))
        }, 12)
    }

    private fun highlight(i: Int, scrollTo: Boolean) {
        overlay.select(i)
        groupCards.forEachIndexed { j, v ->
            v.background = Ui.rounded(if (j == i) Ui.CARD_HI else Ui.CARD, dp(14f), if (j == i) dpi(2) else 0, Ui.kindColor(overlay.groups.getOrNull(j)?.kind ?: ""))
        }
        if (scrollTo && i >= 0) groupCards.getOrNull(i)?.let { v -> scroll.post { scroll.smoothScrollTo(0, v.top - dpi(8)) } }
    }

    private fun confidenceColor(c: String) = when (c) {
        "high" -> Ui.FAIENCE
        "low" -> Ui.CARNELIAN
        else -> Ui.GOLD
    }

    private fun share() {
        val r = entry.reading() ?: return
        val text = buildString {
            entry.site?.let { append(it).append("\n\n") }
            append(r.summary).append("\n\n")
            if (r.fullTranslation.isNotBlank()) append("Translation: ").append(r.fullTranslation).append("\n")
            if (r.fullTransliteration.isNotBlank()) append("Transliteration: ").append(r.fullTransliteration).append("\n")
            if (r.scene.isNotBlank()) append("\nScene: ").append(r.scene).append("\n")
            r.groups.forEach { g ->
                append("\n• ").append(g.label)
                if (g.hieroglyphs.isNotBlank()) append("  ").append(g.hieroglyphs)
                if (g.transliteration.isNotBlank()) append("  ").append(g.transliteration)
                if (g.translation.isNotBlank()) append(" — ").append(g.translation)
            }
            if (r.notes.isNotBlank()) append("\n\n").append(r.notes)
        }
        startActivity(Intent.createChooser(Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, text), "Share reading"))
    }

    private fun confirmDelete() {
        AlertDialog.Builder(this, android.R.style.Theme_Material_Dialog_Alert)
            .setMessage("Delete this photo and its reading?")
            .setPositiveButton("Delete") { _, _ -> store.delete(entry.id); finish() }
            .setNegativeButton("Cancel", null)
            .show()
    }
}
