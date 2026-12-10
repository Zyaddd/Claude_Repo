package com.hieroglyphlens.app

import android.content.Context
import android.os.Handler
import android.os.Looper
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch

/**
 * Runs readings outside any screen, so leaving the reading screen (or locking the phone)
 * doesn't lose a reading that is already paid for. Results are written to the [Store].
 */
object Jobs {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val main = Handler(Looper.getMainLooper())
    private val running = HashMap<String, Long>() // id -> start time
    private val listeners = HashMap<String, MutableList<() -> Unit>>()

    fun startedAt(id: String): Long? = synchronized(this) { running[id] }

    fun listen(id: String, l: () -> Unit) {
        synchronized(this) { listeners.getOrPut(id) { mutableListOf() }.add(l) }
    }

    fun unlisten(id: String, l: () -> Unit) {
        synchronized(this) { listeners[id]?.remove(l) }
    }

    private fun notify(id: String) {
        val ls = synchronized(this) { listeners[id]?.toList().orEmpty() }
        main.post { ls.forEach { it() } }
    }

    fun start(ctx: Context, entry: Entry, question: String? = null) {
        val app = ctx.applicationContext
        synchronized(this) {
            if (running.containsKey(entry.id)) return
            running[entry.id] = System.currentTimeMillis()
        }
        notify(entry.id)
        scope.launch {
            val prefs = Prefs(app)
            try {
                if (prefs.apiKey.isBlank()) throw ReadingException("Add your Claude API key in Settings first.", false)
                val json = GlyphReader(prefs.apiKey).read(
                    jpeg = entry.photo.readBytes(),
                    width = entry.width,
                    height = entry.height,
                    site = entry.site,
                    language = prefs.language,
                    effort = prefs.effort,
                    question = question,
                )
                Reading.parse(json, entry.width, entry.height) // fail here, not later, on bad JSON
                entry.readingFile.writeText(json)
                entry.errorFile.delete()
            } catch (e: ReadingException) {
                entry.errorFile.writeText(e.message ?: "Reading failed.")
            } catch (e: Exception) {
                entry.errorFile.writeText("Reading failed: ${e.message ?: e.javaClass.simpleName}")
            } finally {
                synchronized(this@Jobs) { running.remove(entry.id) }
                notify(entry.id)
            }
        }
    }
}
