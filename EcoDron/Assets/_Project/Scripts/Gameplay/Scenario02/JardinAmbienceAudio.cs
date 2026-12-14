using EcoDron.Core;
using UnityEngine;

namespace EcoDron.Gameplay.Scenario02
{
    /// <summary>
    /// Ambient audio for Chapter 2 (Jardín), based on Audio/SFX/jardin/documentación_de_audio_y_licencias.md:
    /// - Level 2.1: "Hyperfun" music, plus 3D swing and carousel loops on the props.
    /// - Level 2.2: "The Forest and the Trees"; night crickets rise and the music drops as ParkDarkeningController darkens.
    /// - Level 2.3: "That Zen Moment"; strong wind follows ParkWindGustController gusts.
    /// Installed into the scenes by EcoDron/Audio/Instalar audio del Jardín.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class JardinAmbienceAudio : MonoBehaviour
    {
        [Header("Música / ambiente")]
        public AudioClip music;
        [Range(0f, 1f)] public float musicVolume = 0.35f;

        [Header("2.1 · Juegos del parque (3D)")]
        public AudioClip swingLoop;
        public AudioClip carouselLoop;
        [Range(0f, 1f)] public float propVolume = 0.7f;

        [Header("2.2 · Anochecer")]
        public AudioClip nightLoop;
        [Range(0f, 1f)] public float nightVolume = 0.55f;
        [Tooltip("Music volume multiplier at full darkness.")]
        [Range(0f, 1f)] public float musicAtNight = 0.35f;

        [Header("2.3 · Viento")]
        public AudioClip windClip;
        [Range(0f, 1f)] public float windVolume = 0.85f;

        private AudioSource _music;
        private AudioSource _night;
        private AudioSource _wind;
        private ParkDarkeningController _darkening;
        private ParkWindGustController _gusts;
        private float _endFade = 1f;

        private void Start()
        {
            if (music != null) _music = Source2D("Musica", music, true);
            if (nightLoop != null)
            {
                _night = Source2D("Noche_Grillos", nightLoop, true);
                _night.volume = 0f;
                _darkening = FindAnyObjectByType<ParkDarkeningController>();
            }
            if (windClip != null)
            {
                _wind = Source2D("Viento_Fuerte", windClip, true);
                _wind.volume = 0f;
                _gusts = FindAnyObjectByType<ParkWindGustController>();
            }

            if (swingLoop != null || carouselLoop != null) AttachPropSounds();
        }

        private void Update()
        {
            // Streamed clips load in the background: a Play() issued before the clip is ready is lost.
            EnsurePlaying(_music);
            EnsurePlaying(_night);
            EnsurePlaying(_wind);

            LevelRunManager run = LevelRunManager.Instance;
            bool ended = run != null && run.State != LevelRunState.Playing;
            _endFade = Mathf.MoveTowards(_endFade, ended ? 0.25f : 1f, Time.unscaledDeltaTime * 0.8f);

            float music01 = GameSettings.MusicVolume * _endFade;
            float sfx01 = GameSettings.SfxVolume * _endFade;

            float darkness = _darkening != null ? _darkening.NormalizedDarkness : 0f;
            if (_music != null)
                _music.volume = musicVolume * music01 * Mathf.Lerp(1f, musicAtNight, darkness);
            if (_night != null)
                _night.volume = nightVolume * sfx01 * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.8f, darkness));

            if (_wind != null)
            {
                float gust = _gusts != null ? _gusts.NormalizedGust : 0f;
                float warn = _gusts != null && _gusts.IsGustWarning ? 0.25f : 0f;
                float target = Mathf.Max(gust, warn) * windVolume * sfx01;
                _wind.volume = Mathf.MoveTowards(_wind.volume, target, Time.deltaTime * 1.5f);
                _wind.pitch = Mathf.Lerp(0.85f, 1.1f, gust);
            }
        }

        private void AttachPropSounds()
        {
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string n = t.name;
                if (carouselLoop != null && n.StartsWith("Prop_Carrusel"))
                    Source3D(t, "SFX_Carrusel", carouselLoop, 14f);
                else if (swingLoop != null && n.StartsWith("Prop_Columpios"))
                    Source3D(t, "SFX_Columpio", swingLoop, 11f);
            }
        }

        private readonly System.Collections.Generic.HashSet<AudioSource> _started = new System.Collections.Generic.HashSet<AudioSource>();

        private void EnsurePlaying(AudioSource source)
        {
            if (source == null || source.clip == null || _started.Contains(source)) return;
            if (source.isPlaying) { _started.Add(source); return; }
            if (source.clip.loadState == AudioDataLoadState.Unloaded) source.clip.LoadAudioData();
            if (source.clip.loadState == AudioDataLoadState.Loaded) source.Play();
        }

        private AudioSource Source2D(string sourceName, AudioClip clip, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.Play();
            return s;
        }

        private void Source3D(Transform parent, string sourceName, AudioClip clip, float range)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * 1.5f;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f;
            s.maxDistance = range;
            s.dopplerLevel = 0f;
            s.volume = propVolume * GameSettings.SfxVolume;
            s.time = Random.Range(0f, clip.length * 0.9f);
            s.Play();
        }
    }
}
