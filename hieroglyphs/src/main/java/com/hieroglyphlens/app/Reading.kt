package com.hieroglyphlens.app

import org.json.JSONObject

/** One box drawn over the photo. Coordinates are pixels of the saved (resized) image. */
data class Group(
    val kind: String,
    val label: String,
    val x0: Int,
    val y0: Int,
    val x1: Int,
    val y1: Int,
    val hieroglyphs: String,
    val gardiner: String,
    val transliteration: String,
    val translation: String,
    val note: String,
    val confidence: String,
)

data class Reading(
    val hasHieroglyphs: Boolean,
    val summary: String,
    val scene: String,
    val readingDirection: String,
    val fullTransliteration: String,
    val fullTranslation: String,
    val confidence: String,
    val notes: String,
    val groups: List<Group>,
) {
    companion object {
        /**
         * Parses Claude's JSON. Boxes are clamped to the image and put in corner order, so a
         * slightly-off coordinate still draws; boxes with no area are dropped.
         */
        fun parse(json: String, width: Int, height: Int): Reading {
            val o = JSONObject(json)
            val arr = o.optJSONArray("groups")
            val groups = ArrayList<Group>()
            if (arr != null) {
                for (i in 0 until arr.length()) {
                    val g = arr.optJSONObject(i) ?: continue
                    val ax = g.optInt("x0").coerceIn(0, width)
                    val bx = g.optInt("x1").coerceIn(0, width)
                    val ay = g.optInt("y0").coerceIn(0, height)
                    val by = g.optInt("y1").coerceIn(0, height)
                    if (ax == bx || ay == by) continue
                    groups += Group(
                        kind = g.optString("kind", "text"),
                        label = g.optString("label"),
                        x0 = minOf(ax, bx), y0 = minOf(ay, by), x1 = maxOf(ax, bx), y1 = maxOf(ay, by),
                        hieroglyphs = g.optString("hieroglyphs"),
                        gardiner = g.optString("gardiner"),
                        transliteration = g.optString("transliteration"),
                        translation = g.optString("translation"),
                        note = g.optString("note"),
                        confidence = g.optString("confidence", "medium"),
                    )
                }
            }
            return Reading(
                hasHieroglyphs = o.optBoolean("has_hieroglyphs", true),
                summary = o.optString("summary"),
                scene = o.optString("scene"),
                readingDirection = o.optString("reading_direction"),
                fullTransliteration = o.optString("full_transliteration"),
                fullTranslation = o.optString("full_translation"),
                confidence = o.optString("confidence", "medium"),
                notes = o.optString("notes"),
                groups = groups,
            )
        }
    }
}
