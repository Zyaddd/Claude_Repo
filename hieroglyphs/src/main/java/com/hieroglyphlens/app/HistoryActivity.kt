package com.hieroglyphlens.app

import android.app.Activity
import android.graphics.BitmapFactory
import android.os.Bundle
import android.view.Gravity
import android.widget.ImageView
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
import java.text.DateFormat
import java.util.Date

/** Every photo taken, newest first, with its reading or its status. Photos not yet read can be read here. */
class HistoryActivity : Activity() {

    private lateinit var list: LinearLayout
    private val watched = HashMap<String, () -> Unit>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        list = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dpi(14), 0, dpi(14), dpi(24))
        }
        setContentView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            addView(topBar("History", { finish() }))
            addView(ScrollView(this@HistoryActivity).apply { addView(list) }, LinearLayout.LayoutParams(-1, 0, 1f))
        })
    }

    override fun onStart() {
        super.onStart()
        render()
    }

    override fun onStop() {
        watched.forEach { (id, l) -> Jobs.unlisten(id, l) }
        watched.clear()
        super.onStop()
    }

    private fun render() {
        watched.forEach { (id, l) -> Jobs.unlisten(id, l) }
        watched.clear()
        list.removeAllViews()
        val entries = Store(this).list()
        if (entries.isEmpty()) {
            list.addView(text("No photos yet. Point the camera at a wall and tap the shutter.", 15f, Ui.MUTED).apply {
                gravity = Gravity.CENTER
                setPadding(dpi(20), dpi(60), dpi(20), 0)
            })
            return
        }
        val unread = entries.filter { it.reading() == null && Jobs.startedAt(it.id) == null }
        if (unread.size > 1 && Prefs(this).apiKey.isNotBlank()) {
            list.addView(chip("Read all ${unread.size} unread photos", filled = true) {
                unread.forEach { Jobs.start(this, it) }
                render()
            }.margins(this, t = 4, b = 4))
        }
        for (e in entries) {
            val l: () -> Unit = { render() }
            Jobs.listen(e.id, l)
            watched[e.id] = l
            list.addView(row(e).apply { layoutParams = lp(); margins(this@HistoryActivity, t = 10) })
        }
    }

    private fun row(e: Entry): LinearLayout {
        val thumb = ImageView(this).apply {
            scaleType = ImageView.ScaleType.CENTER_CROP
            clipToOutline = true
            background = Ui.rounded(Ui.CARD_HI, dp(10f))
            setImageBitmap(BitmapFactory.decodeFile(e.photo.path, BitmapFactory.Options().apply { inSampleSize = 8 }))
        }
        val r = e.reading()
        val title = r?.groups?.firstOrNull { it.kind == "cartouche" }?.label
            ?: r?.groups?.firstOrNull()?.label
            ?: e.site
            ?: "Photo"
        val status = when {
            Jobs.startedAt(e.id) != null -> "Reading…"
            r != null -> r.summary
            e.error() != null -> "Not read: " + e.error()
            else -> "Not read yet"
        }
        val time = DateFormat.getDateTimeInstance(DateFormat.MEDIUM, DateFormat.SHORT).format(Date(e.time))
        val texts = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            addView(text(title, 16f, Ui.SAND, bold = true).apply { maxLines = 1 })
            addView(text(listOfNotNull(e.site, time).joinToString(" · "), 12f, Ui.GOLD))
            addView(text(status, 13f, Ui.MUTED).apply { maxLines = 3; margins(this@HistoryActivity, t = 4) })
        }
        val row = LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            addView(thumb, LinearLayout.LayoutParams(dpi(76), dpi(76)))
            addView(texts, LinearLayout.LayoutParams(0, -2, 1f).apply { leftMargin = dpi(12) })
        }
        return card(row).apply {
            setPadding(dpi(10), dpi(10), dpi(10), dpi(10))
            setOnClickListener { ReadingActivity.open(this@HistoryActivity, e.id) }
        }
    }
}
