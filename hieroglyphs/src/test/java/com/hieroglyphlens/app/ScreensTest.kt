package com.hieroglyphlens.app

import android.app.Activity
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.RectF
import android.os.Looper
import android.view.View
import androidx.test.core.app.ApplicationProvider
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import java.io.File
import java.time.Duration

/**
 * Checks the pure logic (image sizing, parsing) and renders each screen with Robolectric's
 * native graphics into build/snapshots for visual review. No network: the reading is a fixture.
 */
@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [34], qualifiers = "w393dp-h852dp-xxhdpi")
class ScreensTest {
    private val ctx: Context = ApplicationProvider.getApplicationContext()

    @Test
    fun sizingMatchesTheApi() {
        // Reference values from the API documentation (standard tier).
        assertEquals(1456 to 819, ImageSizing.resizedSize(1920, 1080, 1568, 1568))
        assertEquals(924 to 1307, ImageSizing.resizedSize(1075, 1520, 1568, 1568))
        // A 12 MP phone photo on the high-resolution tier.
        val (w, h) = ImageSizing.resizedSize(4000, 3000)
        assertTrue(w <= 2576 && h <= 2576 && Math.ceil(w / 28.0) * Math.ceil(h / 28.0) <= 4784)
        assertEquals(800 to 600, ImageSizing.resizedSize(800, 600))
    }

    @Test
    fun parseClampsAndOrdersBoxes() {
        val r = Reading.parse(FIXTURE, 1000, 750)
        assertEquals(5, r.groups.size)
        r.groups.forEach { assertTrue(it.x0 < it.x1 && it.y0 < it.y1 && it.x1 <= 1000 && it.y1 <= 750) }
    }

    private fun wall(): Bitmap {
        val b = Bitmap.createBitmap(1000, 750, Bitmap.Config.ARGB_8888)
        val c = Canvas(b)
        c.drawColor(Color.rgb(196, 160, 112))
        val p = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.rgb(150, 112, 70); style = Paint.Style.STROKE; strokeWidth = 6f }
        // Column dividers, a cartouche and some "signs".
        for (x in listOf(120f, 330f, 540f)) c.drawLine(x, 40f, x, 710f, p)
        c.drawRoundRect(RectF(160f, 80f, 300f, 420f), 70f, 70f, p)
        val f = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = Color.rgb(120, 84, 50) }
        for (i in 0 until 6) c.drawCircle(230f, 120f + i * 50f, 16f, f)
        for (i in 0 until 10) c.drawRect(380f, 60f + i * 62f, 490f, 90f + i * 62f, f)
        c.drawOval(RectF(640f, 140f, 900f, 700f), f)
        c.drawCircle(770f, 110f, 40f, f)
        return b
    }

    private fun snap(name: String, a: Activity) {
        shadowOf(Looper.getMainLooper()).idleFor(Duration.ofMillis(800))
        val v: View = a.window.decorView
        val bmp = Bitmap.createBitmap(v.width.coerceAtLeast(1), v.height.coerceAtLeast(1), Bitmap.Config.ARGB_8888)
        v.draw(Canvas(bmp))
        val dir = File("build/snapshots").apply { mkdirs() }
        File(dir, "$name.png").outputStream().use { bmp.compress(Bitmap.CompressFormat.PNG, 100, it) }
    }

    private fun <T : Activity> launch(cls: Class<T>, intent: Intent? = null): T {
        val c = if (intent == null) Robolectric.buildActivity(cls) else Robolectric.buildActivity(cls, intent)
        return c.setup().visible().get()
    }

    @Test
    fun renderScreens() {
        val store = Store(ctx)
        Prefs(ctx).apiKey = "sk-ant-test"
        val e = store.create(wall(), "Karnak Temple")
        e.readingFile.writeText(FIXTURE)

        val intent = Intent(ctx, ReadingActivity::class.java).putExtra("id", e.id)
        val reading = launch(ReadingActivity::class.java, intent)
        snap("reading", reading)

        // Tap the first card: the photo zooms to that group and dims the rest.
        val overlay = findOverlay(reading.window.decorView)!!
        overlay.focus(0)
        snap("reading-selected", reading)

        val pending = store.create(wall(), null)
        val pend = launch(ReadingActivity::class.java, Intent(ctx, ReadingActivity::class.java).putExtra("id", pending.id))
        snap("reading-unread", pend)

        snap("history", launch(HistoryActivity::class.java))
        snap("settings", launch(SettingsActivity::class.java))
        snap("guide", launch(GuideActivity::class.java))
    }

    private fun findOverlay(v: View): OverlayView? {
        if (v is OverlayView) return v
        if (v is android.view.ViewGroup) for (i in 0 until v.childCount) findOverlay(v.getChildAt(i))?.let { return it }
        return null
    }

    companion object {
        val FIXTURE = """
        {"has_hieroglyphs":true,
         "summary":"A column of royal titles naming Ramesses II, beside a figure of Amun-Ra receiving an offering.",
         "scene":"The king offers two jars of wine to Amun-Ra, who wears the two tall plumes.",
         "reading_direction":"Columns, right to left: the birds face right.",
         "full_transliteration":"nswt-bjtj nb-tꜣwj (wsr-mꜣꜥt-rꜥ stp-n-rꜥ) dj ꜥnḫ mj rꜥ",
         "full_translation":"The King of Upper and Lower Egypt, Lord of the Two Lands, Usermaatre Setepenre, given life like Ra.",
         "confidence":"medium",
         "notes":"Ramesses II (about 1279–1213 BC) carved his names all over Karnak's Hypostyle Hall.",
         "groups":[
          {"kind":"cartouche","label":"Ramesses II (throne name)","x0":160,"y0":80,"x1":300,"y1":420,"hieroglyphs":"𓇳𓄊𓆄𓍉𓈖","gardiner":"N5 F12 H6 U21 N35","transliteration":"wsr-mꜣꜥt-rꜥ stp-n-rꜥ","translation":"The truth of Ra is strong, chosen of Ra","note":"Sun disc at the top, the jackal-head wsr sign and the feather of Maat.","confidence":"high"},
          {"kind":"text","label":"Lord of the Two Lands","x0":370,"y0":50,"x1":500,"y1":330,"hieroglyphs":"𓎟𓇾𓇾","gardiner":"V30 N16 N16","transliteration":"nb-tꜣwj","translation":"Lord of the Two Lands","note":"","confidence":"high"},
          {"kind":"text","label":"Given life like Ra","x0":370,"y0":340,"x1":500,"y1":690,"hieroglyphs":"𓏙𓋹","gardiner":"X8 S34","transliteration":"dj ꜥnḫ mj rꜥ","translation":"given life like Ra","note":"Lower part is worn.","confidence":"low"},
          {"kind":"figure","label":"Amun-Ra","x0":630,"y0":60,"x1":910,"y1":710,"hieroglyphs":"","gardiner":"","transliteration":"","translation":"Amun-Ra, king of the gods","note":"Two tall plumes on the crown.","confidence":"medium"},
          {"kind":"sign","label":"Sun disc","x0":205,"y0":95,"x1":255,"y1":140,"hieroglyphs":"𓇳","gardiner":"N5","transliteration":"rꜥ","translation":"Ra","note":"","confidence":"high"},
          {"kind":"text","label":"Empty","x0":10,"y0":10,"x1":10,"y1":40,"hieroglyphs":"","gardiner":"","transliteration":"","translation":"","note":"","confidence":"low"}
         ]}
        """.trimIndent()
    }
}
