package com.hieroglyphlens.app

import kotlin.math.ceil
import kotlin.math.max
import kotlin.math.round

/**
 * The size Claude would resize an image to. Photos are scaled to exactly this size before they
 * are sent, so the pixel coordinates Claude returns land directly on the saved image.
 *
 * Limits are those of the high-resolution vision tier (Claude 4.7 and later models).
 */
object ImageSizing {
    const val MAX_EDGE = 2576
    const val MAX_TOKENS = 4784

    private fun tiles(v: Int) = ceil(v / 28.0).toInt()

    private fun fits(w: Int, h: Int, maxEdge: Int, maxTokens: Int): Boolean =
        tiles(w) * 28 <= maxEdge && tiles(h) * 28 <= maxEdge && tiles(w) * tiles(h) <= maxTokens

    fun resizedSize(width: Int, height: Int, maxEdge: Int = MAX_EDGE, maxTokens: Int = MAX_TOKENS): Pair<Int, Int> {
        if (fits(width, height, maxEdge, maxTokens)) return width to height
        if (height > width) {
            val (h, w) = resizedSize(height, width, maxEdge, maxTokens)
            return w to h
        }
        val aspect = width.toDouble() / height
        var lo = 1
        var hi = width // lo always fits; hi never fits
        while (lo + 1 < hi) {
            val mid = (lo + hi) / 2
            // kotlin.math.round sends exact halves to the even neighbour, as the API does.
            if (fits(mid, max(round(mid / aspect).toInt(), 1), maxEdge, maxTokens)) lo = mid else hi = mid
        }
        return lo to max(round(lo / aspect).toInt(), 1)
    }
}
