package com.hieroglyphlens.app

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Matrix
import android.net.Uri
import androidx.exifinterface.media.ExifInterface
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.io.File

class Prefs(ctx: Context) {
    private val sp = ctx.getSharedPreferences("settings", Context.MODE_PRIVATE)

    var apiKey: String
        get() = sp.getString("api_key", "") ?: ""
        set(v) = sp.edit().putString("api_key", v.trim()).apply()

    /** "English" or "Arabic". */
    var language: String
        get() = sp.getString("language", "English") ?: "English"
        set(v) = sp.edit().putString("language", v).apply()

    /** Effort sent to Claude: "low", "medium" or "high". */
    var effort: String
        get() = sp.getString("effort", "high") ?: "high"
        set(v) = sp.edit().putString("effort", v).apply()

    /** Index into [Sites.ALL]; 0 means "let Claude work it out". */
    var site: Int
        get() = sp.getInt("site", 0).coerceIn(0, Sites.ALL.size - 1)
        set(v) = sp.edit().putInt("site", v).apply()
}

object Sites {
    val ALL = listOf(
        "Somewhere in Luxor",
        "Karnak Temple",
        "Luxor Temple",
        "Medinet Habu (Ramesses III)",
        "Deir el-Bahari (Hatshepsut)",
        "Ramesseum (Ramesses II)",
        "Temple of Seti I, Qurna",
        "Valley of the Kings",
        "Valley of the Queens",
        "Deir el-Medina",
        "Tombs of the Nobles",
        "Colossi of Memnon",
        "Luxor Museum",
        "Dendera (Hathor temple)",
        "Abydos (Seti I temple)",
        "Edfu (Horus temple)",
        "Kom Ombo",
        "Esna (Khnum temple)",
    )

    fun hint(index: Int): String? = if (index <= 0) null else ALL[index]
}

/** A photo and its reading, kept in app storage so it can be read later or reviewed offline. */
data class Entry(
    val id: String,
    val time: Long,
    val site: String?,
    val width: Int,
    val height: Int,
    val dir: File,
) {
    val photo get() = File(dir, "photo.jpg")
    val readingFile get() = File(dir, "reading.json")
    val errorFile get() = File(dir, "error.txt")

    fun reading(): Reading? = runCatching { Reading.parse(readingFile.readText(), width, height) }.getOrNull()
    fun error(): String? = if (errorFile.exists()) errorFile.readText() else null
}

class Store(ctx: Context) {
    private val root = File(ctx.filesDir, "readings").apply { mkdirs() }

    fun list(): List<Entry> =
        (root.listFiles() ?: emptyArray()).mapNotNull { load(it.name) }.sortedByDescending { it.time }

    fun load(id: String): Entry? {
        val dir = File(root, id)
        val meta = File(dir, "meta.json")
        if (!meta.exists()) return null
        return runCatching {
            val o = JSONObject(meta.readText())
            Entry(
                id = id,
                time = o.getLong("time"),
                site = o.optString("site").ifEmpty { null },
                width = o.getInt("width"),
                height = o.getInt("height"),
                dir = dir,
            )
        }.getOrNull()
    }

    fun delete(id: String) {
        File(root, id).deleteRecursively()
    }

    /** Scales the photo to the size Claude reads at and saves it. */
    fun create(bitmap: Bitmap, site: String?): Entry {
        val (w, h) = ImageSizing.resizedSize(bitmap.width, bitmap.height)
        val scaled = if (w == bitmap.width && h == bitmap.height) bitmap
        else Bitmap.createScaledBitmap(bitmap, w, h, true)
        val time = System.currentTimeMillis()
        val id = time.toString()
        val dir = File(root, id).apply { mkdirs() }
        File(dir, "photo.jpg").writeBytes(jpeg(scaled))
        JSONObject()
            .put("time", time)
            .put("site", site ?: "")
            .put("width", w)
            .put("height", h)
            .let { File(dir, "meta.json").writeText(it.toString()) }
        return load(id)!!
    }

    /** Decodes a gallery photo, upright and no larger than needed. */
    fun create(ctx: Context, uri: Uri, site: String?): Entry {
        val cr = ctx.contentResolver
        val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        cr.openInputStream(uri).use { BitmapFactory.decodeStream(it, null, bounds) }
        require(bounds.outWidth > 0) { "Could not open this image." }
        var sample = 1
        while (bounds.outWidth / (sample * 2) >= ImageSizing.MAX_EDGE || bounds.outHeight / (sample * 2) >= ImageSizing.MAX_EDGE) sample *= 2
        val raw = cr.openInputStream(uri).use {
            BitmapFactory.decodeStream(it, null, BitmapFactory.Options().apply { inSampleSize = sample })
        } ?: error("Could not open this image.")
        val degrees = runCatching {
            cr.openInputStream(uri).use { ExifInterface(it!!).rotationDegrees }
        }.getOrDefault(0)
        return create(rotate(raw, degrees), site)
    }

    companion object {
        /** JPEG under the API's 5 MB image limit (base64 adds a third). */
        fun jpeg(b: Bitmap): ByteArray {
            var q = 90
            while (true) {
                val out = ByteArrayOutputStream()
                b.compress(Bitmap.CompressFormat.JPEG, q, out)
                if (out.size() < 3_600_000 || q <= 50) return out.toByteArray()
                q -= 10
            }
        }

        fun rotate(b: Bitmap, degrees: Int): Bitmap {
            if (degrees % 360 == 0) return b
            val m = Matrix().apply { postRotate(degrees.toFloat()) }
            return Bitmap.createBitmap(b, 0, 0, b.width, b.height, m, true)
        }
    }
}
