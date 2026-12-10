package com.hieroglyphlens.app

import android.app.Activity
import android.os.Bundle
import android.text.Editable
import android.text.InputType
import android.text.TextWatcher
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.RadioButton
import android.widget.RadioGroup
import android.widget.ScrollView
import com.hieroglyphlens.app.Ui.card
import com.hieroglyphlens.app.Ui.chip
import com.hieroglyphlens.app.Ui.dp
import com.hieroglyphlens.app.Ui.dpi
import com.hieroglyphlens.app.Ui.lp
import com.hieroglyphlens.app.Ui.margins
import com.hieroglyphlens.app.Ui.text
import com.hieroglyphlens.app.Ui.topBar

class SettingsActivity : Activity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val prefs = Prefs(this)
        val body = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dpi(14), 0, dpi(14), dpi(30))
        }

        // API key
        val key = EditText(this).apply {
            setText(prefs.apiKey)
            hint = "sk-ant-…"
            setHintTextColor(Ui.MUTED)
            setTextColor(Ui.SAND)
            isSingleLine = true
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD
            background = Ui.rounded(Ui.CARD_HI, dp(10f))
            setPadding(dpi(12), dpi(10), dpi(12), dpi(10))
            addTextChangedListener(object : TextWatcher {
                override fun beforeTextChanged(s: CharSequence?, a: Int, b: Int, c: Int) {}
                override fun onTextChanged(s: CharSequence?, a: Int, b: Int, c: Int) {}
                override fun afterTextChanged(s: Editable?) { prefs.apiKey = s?.toString() ?: "" }
            })
        }
        var shown = false
        val toggle = chip("Show") {
            shown = !shown
            key.inputType = InputType.TYPE_CLASS_TEXT or
                if (shown) InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD else InputType.TYPE_TEXT_VARIATION_PASSWORD
            key.setSelection(key.text.length)
            (it as android.widget.TextView).text = if (shown) "Hide" else "Show"
        }
        body.addView(section("Claude API key"))
        body.addView(card(
            text("Readings are made by Claude through the Anthropic API, billed to your own account. " +
                "Create a key at console.anthropic.com (Settings → API keys) and paste it here. " +
                "It is stored only on this phone.", 14f, Ui.MUTED),
            key.apply { layoutParams = lp(); margins(this@SettingsActivity, t = 12) },
            toggle.apply { margins(this@SettingsActivity, t = 10) },
        ))

        // Language
        body.addView(section("Language of the readings"))
        body.addView(card(radio(
            listOf("English" to "English", "Arabic" to "العربية"),
            prefs.language,
        ) { prefs.language = it }))

        // Depth
        body.addView(section("How hard Claude looks"))
        body.addView(card(
            radio(
                listOf(
                    "low" to "Quick: about 15–30 s, for clear, simple texts",
                    "medium" to "Balanced: about 30–60 s",
                    "high" to "Thorough: about 45–120 s, best for long or worn walls",
                ),
                prefs.effort,
            ) { prefs.effort = it },
            text("Each reading costs roughly US$0.05–0.25 depending on depth and how much is on the wall.", 13f, Ui.MUTED)
                .apply { margins(this@SettingsActivity, t = 8) },
        ))

        body.addView(section("Tips"))
        body.addView(card(text(
            "• Stand square to the wall and fill the frame with one block of text or one scene. Several closer photos read better than one wide one.\n" +
                "• Raking light (early morning, late afternoon) makes worn reliefs much clearer. A phone torch held to the side helps inside tombs where flash is not allowed.\n" +
                "• No signal in the temple? Take the photos anyway; they wait in History and you can read them all later.\n" +
                "• Tap a box on the photo to jump to its explanation, and tap an explanation to zoom to its signs.\n" +
                "• Photography rules differ by site: some tombs need a photo ticket, and flash is never allowed.",
            14f,
        )))

        setContentView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            addView(topBar("Settings", { finish() }))
            addView(ScrollView(this@SettingsActivity).apply { addView(body) }, LinearLayout.LayoutParams(-1, 0, 1f))
        })
    }

    private fun section(title: String) = text(title.uppercase(), 12f, Ui.GOLD, bold = true).apply {
        letterSpacing = 0.08f
        layoutParams = lp()
        margins(this@SettingsActivity, t = 18, b = 6)
    }

    private fun radio(options: List<Pair<String, String>>, current: String, onPick: (String) -> Unit) =
        RadioGroup(this).apply {
            options.forEachIndexed { i, (value, label) ->
                addView(RadioButton(this@SettingsActivity).apply {
                    id = 1000 + i
                    text = label
                    setTextColor(Ui.SAND)
                    buttonTintList = android.content.res.ColorStateList.valueOf(Ui.GOLD)
                    isChecked = value == current
                })
            }
            setOnCheckedChangeListener { _, id -> options.getOrNull(id - 1000)?.let { onPick(it.first) } }
        }
}
