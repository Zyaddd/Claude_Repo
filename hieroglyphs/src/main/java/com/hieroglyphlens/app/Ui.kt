package com.hieroglyphlens.app

import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.LinearLayout
import android.widget.TextView

/** Colours and small view builders shared by all screens (no XML layouts). */
object Ui {
    val BG = Color.rgb(16, 26, 44)
    val CARD = Color.rgb(27, 40, 64)
    val CARD_HI = Color.rgb(40, 58, 92)
    val GOLD = Color.rgb(217, 178, 106)
    val SAND = Color.rgb(234, 219, 192)
    val MUTED = Color.rgb(150, 160, 180)
    val FAIENCE = Color.rgb(64, 196, 182)
    val LAPIS = Color.rgb(110, 150, 255)
    val CARNELIAN = Color.rgb(232, 110, 80)

    fun kindColor(kind: String) = when (kind) {
        "cartouche" -> GOLD
        "figure" -> LAPIS
        "sign" -> CARNELIAN
        else -> FAIENCE
    }

    fun kindName(kind: String) = when (kind) {
        "cartouche" -> "Royal name"
        "figure" -> "Figure"
        "sign" -> "Sign"
        else -> "Text"
    }

    fun Context.dp(v: Float) = TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v, resources.displayMetrics)
    fun Context.dpi(v: Int) = dp(v.toFloat()).toInt()

    fun rounded(color: Int, radius: Float, stroke: Int = 0, strokeColor: Int = 0) = GradientDrawable().apply {
        setColor(color)
        cornerRadius = radius
        if (stroke > 0) setStroke(stroke, strokeColor)
    }

    fun Context.text(s: CharSequence, size: Float = 15f, color: Int = SAND, bold: Boolean = false, italic: Boolean = false) =
        TextView(this).apply {
            text = s
            setTextColor(color)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, size)
            setLineSpacing(0f, 1.15f)
            typeface = Typeface.create(Typeface.DEFAULT, when {
                bold && italic -> Typeface.BOLD_ITALIC
                bold -> Typeface.BOLD
                italic -> Typeface.ITALIC
                else -> Typeface.NORMAL
            })
            setTextIsSelectable(false)
        }

    /** A rounded pill button. */
    fun Context.chip(label: String, filled: Boolean = false, onClick: (View) -> Unit) = TextView(this).apply {
        text = label
        gravity = Gravity.CENTER
        setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
        setTextColor(if (filled) BG else SAND)
        typeface = Typeface.DEFAULT_BOLD
        val padH = dpi(14)
        val padV = dpi(9)
        setPadding(padH, padV, padH, padV)
        background = if (filled) rounded(GOLD, dp(20f))
        else rounded(Color.argb(170, 16, 26, 44), dp(20f), dpi(1), Color.argb(120, 217, 178, 106))
        isClickable = true
        setOnClickListener(onClick)
    }

    fun Context.card(vararg children: View, color: Int = CARD) = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        background = rounded(color, dp(14f))
        val p = dpi(14)
        setPadding(p, p, p, p)
        children.forEach { addView(it) }
    }

    fun lp(w: Int = ViewGroup.LayoutParams.MATCH_PARENT, h: Int = ViewGroup.LayoutParams.WRAP_CONTENT) =
        LinearLayout.LayoutParams(w, h)

    fun View.margins(ctx: Context, l: Int = 0, t: Int = 0, r: Int = 0, b: Int = 0): View {
        val p = (layoutParams as? ViewGroup.MarginLayoutParams)
            ?: lp(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT)
        with(ctx) { p.setMargins(dpi(l), dpi(t), dpi(r), dpi(b)) }
        layoutParams = p
        return this
    }

    /** Title bar with a back arrow, used by the secondary screens. */
    fun Context.topBar(title: String, onBack: () -> Unit, vararg actions: View) = LinearLayout(this).apply {
        orientation = LinearLayout.HORIZONTAL
        gravity = Gravity.CENTER_VERTICAL
        setPadding(dpi(6), dpi(8), dpi(10), dpi(8))
        addView(text("←", 24f, GOLD).apply {
            setPadding(dpi(12), dpi(4), dpi(12), dpi(4))
            setOnClickListener { onBack() }
            contentDescription = "Back"
        })
        addView(text(title, 19f, SAND, bold = true).apply {
            maxLines = 1
            ellipsize = android.text.TextUtils.TruncateAt.END
        }, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))
        actions.forEach { addView(it.apply { margins(this@topBar, l = 6) }) }
    }
}
