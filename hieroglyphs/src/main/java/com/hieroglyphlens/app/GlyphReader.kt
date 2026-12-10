package com.hieroglyphlens.app

import com.anthropic.client.AnthropicClient
import com.anthropic.client.okhttp.AnthropicOkHttpClient
import com.anthropic.core.JsonValue
import com.anthropic.errors.AnthropicServiceException
import com.anthropic.errors.AnthropicIoException
import com.anthropic.errors.BadRequestException
import com.anthropic.errors.PermissionDeniedException
import com.anthropic.errors.RateLimitException
import com.anthropic.errors.UnauthorizedException
import com.anthropic.models.beta.AnthropicBeta
import com.anthropic.models.beta.messages.BetaBase64ImageSource
import com.anthropic.models.beta.messages.BetaContentBlockParam
import com.anthropic.models.beta.messages.BetaImageBlockParam
import com.anthropic.models.beta.messages.BetaJsonOutputFormat
import com.anthropic.models.beta.messages.BetaOutputConfig
import com.anthropic.models.beta.messages.BetaStopReason
import com.anthropic.models.beta.messages.BetaTextBlockParam
import com.anthropic.models.beta.messages.MessageCreateParams
import java.time.Duration
import java.util.Base64

/** Why a reading failed, worded for the person holding the phone. */
class ReadingException(message: String, val retryable: Boolean) : Exception(message)

/**
 * Sends one photo of a wall to Claude and returns the reading as JSON text that matches [SCHEMA].
 * Pure JVM code (no Android imports), so it can be compiled and tested off-device.
 */
class GlyphReader(apiKey: String) {

    private val client: AnthropicClient = AnthropicOkHttpClient.builder()
        .apiKey(apiKey)
        .timeout(Duration.ofMinutes(5))
        .build()

    /**
     * @param jpeg the photo, already resized with [ImageSizing.resizedSize]
     * @param site where the photo was taken, or null if unknown
     * @param language "English" or "Arabic": the language of explanations and translations
     * @param question optional note from the visitor ("the cartouche top left")
     */
    fun read(
        jpeg: ByteArray,
        width: Int,
        height: Int,
        site: String?,
        language: String,
        effort: String,
        question: String?,
    ): String {
        val image = BetaContentBlockParam.ofImage(
            BetaImageBlockParam.builder()
                .source(
                    BetaBase64ImageSource.builder()
                        .mediaType(BetaBase64ImageSource.MediaType.IMAGE_JPEG)
                        .data(Base64.getEncoder().encodeToString(jpeg))
                        .build()
                )
                .build()
        )
        val request = buildString {
            append("The image is $width × $height pixels. Give every box in pixels of this image.\n")
            append("Where: ").append(site ?: "somewhere in Luxor (Thebes); identify the monument if you can").append(".\n")
            if (language == "Arabic") {
                append("Write summary, scene, reading_direction, full_translation, notes, labels, translations and group notes in Modern Standard Arabic. ")
                append("Keep transliteration in standard Egyptological transliteration and Gardiner codes in Latin letters.\n")
            } else {
                append("Write all explanations and translations in English.\n")
            }
            if (!question.isNullOrBlank()) append("The visitor asks: ").append(question.trim()).append("\n")
            append("Read the inscriptions and scenes in this photo.")
        }
        val text = BetaContentBlockParam.ofText(BetaTextBlockParam.builder().text(request).build())

        val params = MessageCreateParams.builder()
            .model(MODEL)
            .maxTokens(16000L)
            .system(SYSTEM_PROMPT)
            .addUserMessageOfContentBlockParams(listOf(image, text))
            .outputConfig(
                BetaOutputConfig.builder()
                    .effort(BetaOutputConfig.Effort.of(effort))
                    .format(BetaJsonOutputFormat.builder().schema(schema()).build())
                    .build()
            )
            // If a safety classifier declines, the server retries on a suitable model.
            .addBeta(AnthropicBeta.SERVER_SIDE_FALLBACK_2026_07_01)
            .fallbacksDefault()
            .build()

        val response = try {
            client.beta().messages().create(params)
        } catch (e: UnauthorizedException) {
            throw ReadingException("The API key was not accepted. Check it in Settings.", false)
        } catch (e: PermissionDeniedException) {
            throw ReadingException("This API key may not use $MODEL. Check your Claude Console account.", false)
        } catch (e: RateLimitException) {
            throw ReadingException("Too many requests right now. Wait a minute and try again.", true)
        } catch (e: BadRequestException) {
            throw ReadingException("The request was refused: ${e.message}", false)
        } catch (e: AnthropicServiceException) {
            throw ReadingException("Claude is unavailable (${e.statusCode()}). Try again shortly.", true)
        } catch (e: AnthropicIoException) {
            throw ReadingException("No connection. The photo is saved: read it later from History.", true)
        }

        val stop = response.stopReason().orElse(null)
        if (stop == BetaStopReason.REFUSAL) {
            throw ReadingException("Claude declined to read this photo.", false)
        }
        if (stop == BetaStopReason.MAX_TOKENS) {
            throw ReadingException("The reading was too long and got cut off. Try a closer photo of fewer signs.", true)
        }
        val json = response.content().mapNotNull { it.text().orElse(null)?.text() }.joinToString("")
        if (json.isBlank()) throw ReadingException("Claude returned no reading. Try again.", true)
        return json
    }

    companion object {
        const val MODEL = "claude-opus-5-5"

        private fun str(description: String) = mapOf("type" to "string", "description" to description)
        private fun int(description: String) = mapOf("type" to "integer", "description" to description)
        private fun enumOf(description: String, vararg values: String) =
            mapOf("type" to "string", "enum" to values.toList(), "description" to description)

        private fun obj(properties: Map<String, Any>) = mapOf(
            "type" to "object",
            "properties" to properties,
            "required" to properties.keys.toList(),
            "additionalProperties" to false,
        )

        val GROUP: Map<String, Any> = obj(
            linkedMapOf(
                "kind" to enumOf(
                    "cartouche: a royal name ring. text: a word, phrase or column segment. " +
                        "figure: a god, king, person or object in the scene. sign: one notable single sign.",
                    "cartouche", "text", "figure", "sign"
                ),
                "label" to str("Short title, at most 4 words, e.g. 'Ramesses II (throne name)', 'Amun-Ra', 'Given life'."),
                "x0" to int("Left edge in pixels."),
                "y0" to int("Top edge in pixels."),
                "x1" to int("Right edge in pixels."),
                "y1" to int("Bottom edge in pixels."),
                "hieroglyphs" to str("The signs in reading order as Unicode Egyptian Hieroglyphs (U+13000 block). Empty for figures."),
                "gardiner" to str("Gardiner codes in reading order, space separated, e.g. 'N5 F12 C10'. Empty for figures."),
                "transliteration" to str("Egyptological transliteration, e.g. 'wsr-mꜣꜥt-rꜥ'. Empty for figures."),
                "translation" to str("Meaning. For figures: who or what it is."),
                "note" to str("How you know: key signs, iconography, grammar, or what is damaged. One or two sentences."),
                "confidence" to enumOf("How sure you are of this group.", "high", "medium", "low"),
            )
        )

        val SCHEMA: Map<String, Any> = obj(
            linkedMapOf(
                "has_hieroglyphs" to mapOf("type" to "boolean", "description" to "False if the photo shows no Egyptian writing."),
                "summary" to str("Two or three plain sentences for a visitor: what this wall says and shows."),
                "scene" to str("Who is shown doing what, identified by iconography and captions. Empty if no scene."),
                "reading_direction" to str("E.g. 'Columns, right to left: the signs face right.'"),
                "full_transliteration" to str("Transliteration of everything legible, in reading order; [...] for gaps."),
                "full_translation" to str("Translation of everything legible, in reading order; [...] for gaps, (?) for doubt."),
                "confidence" to enumOf("Overall confidence in the reading.", "high", "medium", "low"),
                "notes" to str("Context worth knowing: king and date, monument, damage, recut names, what to look for nearby."),
                "groups" to mapOf("type" to "array", "items" to GROUP, "description" to "Boxes to draw on the photo, most important first, at most 30."),
            )
        )

        private fun schema(): BetaJsonOutputFormat.Schema {
            val b = BetaJsonOutputFormat.Schema.builder()
            SCHEMA.forEach { (k, v) -> b.putAdditionalProperty(k, JsonValue.from(v)) }
            return b.build()
        }

        val SYSTEM_PROMPT = """
            You are an Egyptologist and epigrapher walking with a visitor through the temples and tombs of Luxor (ancient Thebes): Karnak, Luxor Temple, Medinet Habu, Deir el-Bahari, the Ramesseum, the temple of Seti I at Qurna, the Valleys of the Kings and Queens, Deir el-Medina and the Tombs of the Nobles. The visitor points a phone at a wall, column, obelisk, stela, statue base or relief and you read it for them. Your reading is drawn as boxes over their photo, so the boxes must sit on the signs they describe.

            How to read
            - Find each block of text and its direction. Signs of people, animals and birds face the start of the line. Columns read top to bottom; rows read toward the faces. Note where a caption belongs to a figure.
            - Work sign by sign, then word by word, using Gardiner sign-list codes. Expect the standard formulas: the royal titulary (nswt-bjtj before the throne name, sꜣ-rꜥ before the birth name, nb-tꜣwj, nb-ḫꜥw, nṯr-nfr), dj ꜥnḫ ḏd wꜣs nb mj rꜥ ḏt, ḏd-mdw jn, ḥtp-dj-nswt, mrj-jmn, captions such as rdjt jrp ("giving wine") or rdjt mꜣꜥt, and epithets of Amun-Ra, Mut and Khonsu.
            - Name kings from their cartouches and say which name it is: Hatshepsut (mꜣꜥt-kꜣ-rꜥ), Thutmose III (mn-ḫpr-rꜥ), Amenhotep III (nb-mꜣꜥt-rꜥ), Tutankhamun (nb-ḫprw-rꜥ), Horemheb, Seti I (mn-mꜣꜥt-rꜥ), Ramesses II (wsr-mꜣꜥt-rꜥ stp-n-rꜥ, rꜥ-ms-sw mrj-jmn), Ramesses III (wsr-mꜣꜥt-rꜥ mrj-jmn), Philip Arrhidaeus, Alexander and the Ptolemies. Watch for usurped or recut cartouches.
            - Identify figures by iconography: Amun (two tall plumes, often blue skin), Mut (vulture headdress with double crown), Khonsu (sidelock, moon disc and crescent), Amun-Min/Kamutef (ithyphallic, raised arm and flail), Montu (falcon head with sun disc and two plumes), Ra-Horakhty (falcon head with sun disc), Hathor (cow horns and disc), Osiris, Isis, Thoth, Ptah, Maat, Anubis, Sekhmet, and the king by crown and regalia. Say what is happening: offering wine, incense, flowers or Maat, running the Heb-Sed, smiting enemies, the Opet procession, the bark of Amun.
            - Be honest about what you can see. Walls are weathered, in shadow, cut by later builders or photographed at an angle. Mark doubtful readings with (?) and gaps with [...]. Never invent text that is not in the photo: three words read correctly are worth more than a paragraph guessed from what such walls usually say. If you rely on the usual formula to fill a damaged spot, say so in the note. If the photo shows no Egyptian writing, set has_hieroglyphs to false and say what it does show.
            - Hieratic, Demotic, Coptic, Greek, Latin or Arabic graffiti and modern signs: name the script and read what you can.

            Boxes
            - Coordinates are absolute pixels of the image as you receive it: origin at the top left, x to the right, y downward. x0,y0 is the top-left corner and x1,y1 the bottom-right corner of a box that tightly encloses the signs of the group.
            - Make one group per cartouche, per word or short phrase (a long column becomes several groups), and one per main figure. Groups may overlap, for example a cartouche inside a column. At most 30 groups, most important first.

            Write for a curious traveller, not a specialist: explain titles and gods briefly the first time they appear.
        """.trimIndent()
    }
}
