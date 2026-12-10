package com.hieroglyphlens.app

import android.animation.ValueAnimator
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.Path
import android.graphics.RectF
import android.graphics.Shader
import android.graphics.Typeface
import android.view.GestureDetector
import android.view.MotionEvent
import android.view.ScaleGestureDetector
import android.view.View
import com.hieroglyphlens.app.Ui.dp

/**
 * The photo with the reading drawn on top of it: a box and label for every group Claude found,
 * pinch-zoom and pan, tap a box to select it. While a reading runs it shows a scanning sweep.
 */
class OverlayView(context: Context) : View(context) {

    var bitmap: Bitmap? = null
        set(v) { field = v; fitted = false; invalidate() }

    var groups: List<Group> = emptyList()
        set(v) { field = v; selected = -1; invalidate() }

    var selected: Int = -1
        private set

    var showLabels = true
        set(v) { field = v; invalidate() }

    var scanning = false
        set(v) {
            if (field == v) return
            field = v
            if (v) sweep.start() else sweep.cancel()
            invalidate()
        }

    /** Called when the user taps a box (index) or empty space (-1). */
    var onSelect: (Int) -> Unit = {}

    private val m = Matrix()
    private val fitM = Matrix()
    private var fitted = false

    private val bmpPaint = Paint(Paint.FILTER_BITMAP_FLAG or Paint.ANTI_ALIAS_FLAG)
    private val box = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE }
    private val fill = Paint(Paint.ANTI_ALIAS_FLAG)
    private val shade = Paint().apply { color = Color.argb(140, 0, 0, 0) }
    private val labelBg = Paint(Paint.ANTI_ALIAS_FLAG)
    private val labelText = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        typeface = Typeface.DEFAULT_BOLD
        textSize = context.dp(12f)
    }
    private val scanPaint = Paint(Paint.ANTI_ALIAS_FLAG)

    private var sweepPos = 0f
    private val sweep = ValueAnimator.ofFloat(0f, 1f).apply {
        duration = 2200
        repeatCount = ValueAnimator.INFINITE
        repeatMode = ValueAnimator.REVERSE
        addUpdateListener { sweepPos = it.animatedValue as Float; invalidate() }
    }

    private val scaleDetector = ScaleGestureDetector(context, object : ScaleGestureDetector.SimpleOnScaleGestureListener() {
        override fun onScale(d: ScaleGestureDetector): Boolean {
            val f = d.scaleFactor
            val now = currentScale()
            val target = (now * f).coerceIn(fitScale(), fitScale() * 12f)
            m.postScale(target / now, target / now, d.focusX, d.focusY)
            clampPan()
            invalidate()
            return true
        }
    })

    private val gestures = GestureDetector(context, object : GestureDetector.SimpleOnGestureListener() {
        override fun onDown(e: MotionEvent) = true

        override fun onScroll(e1: MotionEvent?, e2: MotionEvent, dx: Float, dy: Float): Boolean {
            m.postTranslate(-dx, -dy)
            clampPan()
            invalidate()
            return true
        }

        override fun onSingleTapConfirmed(e: MotionEvent): Boolean {
            val i = hit(e.x, e.y)
            select(i)
            onSelect(i)
            return true
        }

        override fun onDoubleTap(e: MotionEvent): Boolean {
            if (currentScale() > fitScale() * 1.2f) animateTo(Matrix(fitM))
            else {
                val t = Matrix(m)
                t.postScale(3f, 3f, e.x, e.y)
                animateTo(t)
            }
            return true
        }
    })

    override fun onTouchEvent(e: MotionEvent): Boolean {
        parent?.requestDisallowInterceptTouchEvent(true)
        scaleDetector.onTouchEvent(e)
        gestures.onTouchEvent(e)
        return true
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        fitted = false
    }

    private fun fit() {
        val b = bitmap ?: return
        if (width == 0 || height == 0) return
        val s = minOf(width / b.width.toFloat(), height / b.height.toFloat())
        fitM.reset()
        fitM.postScale(s, s)
        fitM.postTranslate((width - b.width * s) / 2f, (height - b.height * s) / 2f)
        m.set(fitM)
        fitted = true
    }

    private fun scaleOf(mx: Matrix): Float {
        val v = FloatArray(9)
        mx.getValues(v)
        return v[Matrix.MSCALE_X]
    }

    private fun currentScale() = scaleOf(m)
    private fun fitScale() = scaleOf(fitM)

    /** Keeps the photo on screen: centred when smaller than the view, edges inside when larger. */
    private fun clampPan() {
        val b = bitmap ?: return
        val r = RectF(0f, 0f, b.width.toFloat(), b.height.toFloat())
        m.mapRect(r)
        var dx = 0f
        var dy = 0f
        if (r.width() <= width) dx = (width - r.width()) / 2f - r.left
        else if (r.left > 0) dx = -r.left
        else if (r.right < width) dx = width - r.right
        if (r.height() <= height) dy = (height - r.height()) / 2f - r.top
        else if (r.top > 0) dy = -r.top
        else if (r.bottom < height) dy = height - r.bottom
        m.postTranslate(dx, dy)
    }

    private fun animateTo(target: Matrix) {
        val from = FloatArray(9).also { m.getValues(it) }
        val to = FloatArray(9).also { target.getValues(it) }
        val cur = FloatArray(9)
        ValueAnimator.ofFloat(0f, 1f).apply {
            duration = 280
            addUpdateListener {
                val t = it.animatedValue as Float
                for (i in 0 until 9) cur[i] = from[i] + (to[i] - from[i]) * t
                m.setValues(cur)
                invalidate()
            }
            start()
        }
    }

    fun select(i: Int) {
        selected = i
        invalidate()
    }

    /** Selects a group and zooms so it fills most of the view. */
    fun focus(i: Int) {
        select(i)
        val g = groups.getOrNull(i) ?: return
        if (!fitted) fit()
        val gw = (g.x1 - g.x0).toFloat()
        val gh = (g.y1 - g.y0).toFloat()
        val s = minOf(width * 0.7f / gw, height * 0.7f / gh).coerceIn(fitScale(), fitScale() * 8f)
        val t = Matrix()
        t.postScale(s, s)
        t.postTranslate(width / 2f - (g.x0 + gw / 2f) * s, height / 2f - (g.y0 + gh / 2f) * s)
        animateTo(t)
    }

    fun resetZoom() = animateTo(Matrix(fitM))

    private fun screenRect(g: Group): RectF {
        val r = RectF(g.x0.toFloat(), g.y0.toFloat(), g.x1.toFloat(), g.y1.toFloat())
        m.mapRect(r)
        return r
    }

    /** The smallest box under the finger, so a cartouche inside a column can be tapped. */
    private fun hit(x: Float, y: Float): Int {
        var best = -1
        var bestArea = Float.MAX_VALUE
        val slop = context.dp(8f)
        groups.forEachIndexed { i, g ->
            val r = screenRect(g)
            r.inset(-slop, -slop)
            if (r.contains(x, y)) {
                val a = r.width() * r.height()
                if (a < bestArea) { bestArea = a; best = i }
            }
        }
        return best
    }

    override fun onDraw(c: Canvas) {
        val b = bitmap ?: return
        if (!fitted) fit()
        c.drawBitmap(b, m, bmpPaint)

        val d = context.resources.displayMetrics.density
        val sel = groups.getOrNull(selected)

        if (sel != null) {
            // Spotlight: darken everything but the selected group.
            val r = screenRect(sel)
            val p = Path().apply {
                fillType = Path.FillType.EVEN_ODD
                addRect(0f, 0f, width.toFloat(), height.toFloat(), Path.Direction.CW)
                addRoundRect(r, 6 * d, 6 * d, Path.Direction.CW)
            }
            c.drawPath(p, shade)
        }

        // Large boxes first so small ones (and their labels) stay on top.
        val order = groups.indices.sortedByDescending { (groups[it].x1 - groups[it].x0) * (groups[it].y1 - groups[it].y0) }
        for (i in order) {
            val g = groups[i]
            val r = screenRect(g)
            val color = Ui.kindColor(g.kind)
            val isSel = i == selected
            val dim = sel != null && !isSel
            box.color = color
            box.alpha = if (dim) 90 else 255
            box.strokeWidth = (if (isSel) 3f else 2f) * d
            box.pathEffect = if (g.confidence == "low") android.graphics.DashPathEffect(floatArrayOf(6 * d, 4 * d), 0f) else null
            fill.color = color
            fill.alpha = if (isSel) 40 else 18
            c.drawRoundRect(r, 5 * d, 5 * d, fill)
            c.drawRoundRect(r, 5 * d, 5 * d, box)
            if ((showLabels && !dim) || isSel) drawLabel(c, g, r, color, d)
        }

        if (scanning) {
            val y = height * sweepPos
            scanPaint.shader = LinearGradient(0f, y - 60 * d, 0f, y, Color.TRANSPARENT, Color.argb(120, 217, 178, 106), Shader.TileMode.CLAMP)
            c.drawRect(0f, y - 60 * d, width.toFloat(), y, scanPaint)
            scanPaint.shader = null
            scanPaint.color = Ui.GOLD
            c.drawRect(0f, y - 1.5f * d, width.toFloat(), y + 1.5f * d, scanPaint)
        }
    }

    private fun drawLabel(c: Canvas, g: Group, r: RectF, color: Int, d: Float) {
        val label = g.label.ifBlank { g.translation }.take(40)
        if (label.isBlank()) return
        val padH = 6 * d
        val h = labelText.textSize + 8 * d
        val w = labelText.measureText(label) + padH * 2
        var left = r.left
        var top = r.top - h - 2 * d
        if (top < 0) top = r.bottom + 2 * d // no room above: put it under the box
        if (top + h > height) top = r.top + 2 * d // nor below: inside the top edge
        if (left + w > width) left = width - w
        if (left < 0) left = 0f
        labelBg.color = color
        c.drawRoundRect(left, top, left + w, top + h, h / 2, h / 2, labelBg)
        labelText.color = Ui.BG
        c.drawText(label, left + padH, top + h / 2 - (labelText.descent() + labelText.ascent()) / 2, labelText)
    }

    override fun onDetachedFromWindow() {
        sweep.cancel()
        super.onDetachedFromWindow()
    }
}
