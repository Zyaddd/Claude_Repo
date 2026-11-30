using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// A creature's sounds, coming from where it stands on the table: its faction's background loop,
    /// an occasional call while idle (never two creatures calling at once), and its attack and guard sounds.
    /// </summary>
    public sealed class CreatureAudio : MonoBehaviour
    {
        /// <summary>Lets the menu mute every creature at once.</summary>
        public static bool Muted;
        static float _nextAnyCall;

        CardDefinition _def;
        AudioSource _loop, _voice;
        float _nextCall;

        public void Init(CardDefinition def)
        {
            _def = def;
            _loop = gameObject.AddComponent<AudioSource>();
            _voice = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { _loop, _voice })
            {
                s.playOnAwake = false;
                s.spatialBlend = 0.7f;               // Mostly from the creature's spot on the table.
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 0.3f;
                s.maxDistance = 4f;
                s.dopplerLevel = 0f;
            }
            _loop.loop = true;
            _loop.volume = 0.35f;
            _nextCall = Time.time + Random.Range(3f, 8f);
        }

        void Start()
        {
            if (_def == null) return;
            _loop.clip = SynthAudio.Ambience(_def.Faction);
            if (!Muted) _loop.Play();
            if (Time.time >= _nextAnyCall) PlayCall(); // A summoning cry, unless another creature just called.
        }

        void Update()
        {
            if (_def == null) return;
            _loop.mute = Muted;
            if (Muted || Time.time < _nextCall) return;
            _nextCall = Time.time + Random.Range(7f, 13f);
            if (Time.time < _nextAnyCall) return;
            PlayCall();
        }

        void Say(AudioClip clip, float volume)
        {
            if (Muted || clip == null) return;
            _voice.PlayOneShot(clip, volume);
            _nextAnyCall = Time.time + 3.5f;
        }

        public void PlayCall() => Say(SynthAudio.Call(_def.Id), 0.8f);
        public void PlayAttack() => Say(SynthAudio.AttackCry(_def.Id), 1f);

        public void PlayDefend()
        {
            Say(SynthAudio.Defend(_def.Id), 0.9f);
            Say(SynthAudio.FxShield(_def.Faction), 0.7f);
        }
    }
}
