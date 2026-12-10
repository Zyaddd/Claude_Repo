# ويدجت إسلامية — Islamic Widgets

Android home-screen widgets with glass styling and Arabic calligraphy:

- **أوقات الصلاة** — next prayer, live countdown and today's five times (Adhan library; Umm al-Qura by default).
- **التاريخ الهجري** — weekday, Umm al-Qura Hijri date and Gregorian date.
- **آية اليوم** — a verse each day (tap for another). Uthmani text from QuranEnc via the `quran-json` package, cross-checked with Tanzil.
- **التسبيح** — tap to count 33 × سبحان الله, 33 × الحمد لله, 34 × الله أكبر.

Settings: location (automatic or city list), calculation method, Asr method, Hijri adjustment,
glass opacity and colour, heading font (Ruqaa, Naskh, Kufi, or an imported TTF such as Thuluth), Arabic or Western digits.

## Install

Every push builds a signed APK with GitHub Actions and publishes it as a release:
<https://github.com/Zyaddd/Claude_Repo/releases/latest/download/IslamicWidgets.apk>

## Signing

The workflow signs with a permanent key when the repository secrets `SIGNING_KEYSTORE_BASE64`
(the keystore file, base64-encoded) and `SIGNING_PASSWORD` are set; the key alias must be `widgets`.
Without them each build gets a temporary key, so uninstall the old version before installing a new one.

## Fonts

Bundled fonts are under the SIL Open Font License: Amiri, Amiri Quran, Aref Ruqaa, Noto Kufi Arabic, Reem Kufi.
Other fonts (e.g. DecoType Thuluth) are not bundled; import them in Settings.

---

# Hieroglyph Lens

A second app in this repository (`hieroglyphs/`): point the camera at a temple wall in Luxor and it
reads the hieroglyphs for you.

- **Camera → reading over the photo.** Take a photo; Claude (`claude-opus-5-5`, through the Anthropic API) finds the
  cartouches, words, phrases and figures and draws a labelled box over each one. Tap a box to jump to its
  explanation; tap an explanation to zoom to its signs. Pinch to zoom, double-tap to zoom in or out.
- **For each group:** Unicode hieroglyphs, Gardiner codes, transliteration, translation and how it was recognised.
  For the whole photo: a plain summary, the full translation, the reading direction, the scene (who is offering
  what to which god) and background notes.
- **Ask a follow-up** about the same photo ("what does the cartouche on the left say?").
- **Works with poor signal:** photos are kept in History and can be read later, all at once.
- **Pocket guide, offline:** how to read a wall, the alphabet, common words and formulas, the cartouches of
  Hatshepsut, Thutmose III, Amenhotep III, Tutankhamun, Seti I, Ramesses II and III and Alexander, and how to
  recognise the gods.
- Readings in English or Arabic; quick, balanced or thorough depth.

Install: <https://github.com/Zyaddd/Claude_Repo/releases/latest/download/HieroglyphLens.apk>

Needs a Claude API key from <https://console.anthropic.com> (Settings → API keys), entered in the app's Settings.
It is billed to that account: about US$0.05–0.25 a photo. The key is stored only on the phone.
