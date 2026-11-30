using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using StoneRift.Core;
using Whisper;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace StoneRift.App
{
    /// <summary>
    /// Push-to-talk voice commands recognised on the phone itself with Whisper (whisper.cpp, MIT licence).
    /// No Google services, no internet, and no audio ever leaves the device.
    /// Tap once to start talking, tap again when done (it also stops by itself after a few seconds).
    /// </summary>
    public sealed class VoiceInput : MonoBehaviour
    {
        /// <summary>Model file under StreamingAssets. The build downloads it; it is not kept in git.</summary>
        public const string ModelFile = "Whisper/ggml-base-q5_1.bin";
        const int SampleRate = 16000;
        const int MaxSeconds = 5;

        public bool Listening { get; private set; }
        public bool Thinking { get; private set; }
        public string Status { get; private set; } = "";
        public bool Ready => _whisper != null && _whisper.IsLoaded;
        public event Action<List<string>> Heard;

        static string Preparing => Loc.Pick("جارٍ تجهيز التعرّف على الصوت…", "Preparing speech recognition…");
        WhisperManager _whisper;
        AudioClip _clip;
        string _device;
        float _startedAt;

        /// <summary>
        /// Loads the model. The prompt lists the words players will say (construct names and commands),
        /// which steers Whisper towards them.
        /// </summary>
        public void Init(IEnumerable<string> vocabulary)
        {
            var go = new GameObject("Whisper");
            go.SetActive(false); // Configure before the manager's Awake starts loading.
            go.transform.SetParent(transform, false);
            _whisper = go.AddComponent<WhisperManager>();
            _whisper.ModelPath = ModelFile;
            _whisper.IsModelPathInStreamingAssets = true;
            _whisper.translateToEnglish = false;
            _whisper.noContext = true;
            _whisper.singleSegment = true;
            _vocabulary = vocabulary.Distinct().Take(60).ToList();
            ApplyLanguage();
            go.SetActive(true);
            Status = Preparing;
        }

        List<string> _vocabulary = new List<string>();

        /// <summary>
        /// Listens in the interface language. The prompt lists the commands and card names in that language,
        /// which steers Whisper towards them. Call again after the player switches language.
        /// </summary>
        public void ApplyLanguage()
        {
            if (_whisper == null) return;
            bool ar = Loc.IsArabic;
            _whisper.language = ar ? "ar" : "en";
            var names = _vocabulary.Where(v => ar == v.Any(ch => ch >= 0x0600 && ch <= 0x06FF));
            _whisper.initialPrompt = ar
                ? "أوامر لعبة: استدعِ، استخدم، ضع الفخ، فعّل الحلبة، اهجم، هاجم، يهاجم، اضرب، ضد، دافع، وضع الهجوم، وضع الدفاع، أنهِ الدور. "
                  + string.Join("، ", names) + "."
                : "Game commands: summon, use, set trap, play field, attack, hit, against, defend, attack stance, guard, end turn. "
                  + string.Join(", ", names) + ".";
        }

        void Update()
        {
            if (!Listening && !Thinking && _whisper != null && !_whisper.IsLoading && Status == Preparing)
                Status = Ready ? "" : Loc.Pick("ملف التعرّف على الصوت غير موجود في هذه النسخة.", "The speech model is missing from this build.");
            if (Listening && Time.time - _startedAt >= MaxSeconds) StopListening();
        }

        /// <summary>Starts recording, or stops and recognises if already recording.</summary>
        public void Toggle()
        {
            if (Listening) StopListening();
            else StartListening();
        }

        public void StartListening()
        {
            if (Thinking) return;
            if (!Ready)
            {
                Status = _whisper != null && _whisper.IsLoading ? Loc.Pick("ما زلت أجهّز التعرّف على الصوت، لحظة…", "Still preparing speech recognition, one moment…") : Loc.Pick("التعرّف على الصوت غير جاهز؛ استخدم «اكتب».", "Speech recognition isn't ready; use “Type”.");
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => Status = Loc.Pick("حسنًا، اضغط «تحدّث» مرة أخرى.", "OK, press “Speak” again.");
                callbacks.PermissionDenied += _ => Status = Loc.Pick("الأوامر الصوتية تحتاج إلى إذن الميكروفون.", "Voice commands need microphone permission.");
                Permission.RequestUserPermission(Permission.Microphone, callbacks);
                return;
            }
#endif
            if (Microphone.devices.Length == 0) { Status = Loc.Pick("لا يوجد ميكروفون.", "No microphone found."); return; }
            _device = Microphone.devices[0];
            _clip = Microphone.Start(_device, false, MaxSeconds + 1, SampleRate);
            _startedAt = Time.time;
            Listening = true;
            Status = Loc.Pick("أستمع… اضغط مرة أخرى عندما تنتهي.", "Listening… press again when you're done.");
        }

        public async void StopListening()
        {
            if (!Listening) return;
            int samples = Microphone.GetPosition(_device);
            Microphone.End(_device);
            Listening = false;

            if (_clip == null || samples < SampleRate / 3)
            {
                Status = Loc.Pick("لم أسمع شيئًا؛ اضغط وتحدّث.", "I heard nothing; press and speak.");
                return;
            }

            var data = new float[samples * _clip.channels];
            _clip.GetData(data, 0);
            Thinking = true;
            Status = Loc.Pick("أفكّر…", "Thinking…");
            try
            {
                var result = await _whisper.GetTextAsync(data, _clip.frequency, _clip.channels);
                string text = result?.Result?.Trim() ?? "";
                // Whisper writes non-speech as bracketed tags like [music]; drop them.
                text = System.Text.RegularExpressions.Regex.Replace(text, @"\[[^\]]*\]|\([^)]*\)", "").Trim();
                Status = text.Length > 0 ? Loc.Pick("سمعت: ", "Heard: ") + text : Loc.Pick("لم أسمع أمرًا واضحًا؛ حاول مرة أخرى.", "No clear command heard; try again.");
                if (text.Length > 0) Heard?.Invoke(new List<string> { text });
            }
            catch (Exception e)
            {
                Status = Loc.Pick("حدثت مشكلة في التعرّف على الصوت.", "Speech recognition failed.");
                Debug.LogException(e);
            }
            finally
            {
                Thinking = false;
            }
        }
    }
}
