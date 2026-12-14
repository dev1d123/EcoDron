using System.Collections.Generic;
using EcoDron.Core;
using EcoDron.Gameplay;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Drone
{
    /// <summary>
    /// Sonidos de juego del dron. Se agrega solo desde <see cref="DroneController"/>.
    /// - Motor en bucle: tono y volumen según velocidad y carga.
    /// - Garra: agarrar y soltar.
    /// - Depósito en el tacho, nivel completado y nivel fallido.
    /// - Alertas de combustible bajo o integridad crítica.
    /// Los clips se cargan desde Resources/Audio/SFX (todos CC0, Freesound).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DroneAudioFx : MonoBehaviour
    {
        private const string ClipFolder = "Audio/SFX/";

        private static readonly Dictionary<string, AudioClip> ClipCache = new Dictionary<string, AudioClip>();

        private DroneController _controller;
        private DroneHook _hook;
        private Rigidbody _rb;

        private AudioSource _motor;
        private AudioSource _oneShot;
        private AudioSource _ui;

        private bool _wasHolding;
        private LevelRunManager _run;
        private readonly HashSet<TrashBinZone> _bins = new HashSet<TrashBinZone>();

        private bool _fuelLowWarned;
        private bool _fuelCriticalWarned;
        private bool _integrityWarned;
        private float _motorFade = 1f;

        public static AudioClip Clip(string name)
        {
            if (ClipCache.TryGetValue(name, out AudioClip clip)) return clip;
            clip = Resources.Load<AudioClip>(ClipFolder + name);
            if (clip == null) Debug.LogWarning($"[DroneAudioFx] Falta el sonido Resources/{ClipFolder}{name}.");
            ClipCache[name] = clip;
            return clip;
        }

        /// <summary>Plays a 2D interface/feedback sound at the SFX volume (used by pickups and HUD).</summary>
        public static void PlayUi(string clipName, float volume = 1f)
        {
            AudioClip clip = Clip(clipName);
            if (clip == null) return;
            DroneAudioFx fx = FindAnyObjectByType<DroneAudioFx>();
            if (fx != null && fx._ui != null)
            {
                fx._ui.PlayOneShot(clip, volume * GameSettings.SfxVolume);
                return;
            }
            Camera cam = Camera.main;
            AudioSource.PlayClipAtPoint(clip, cam != null ? cam.transform.position : Vector3.zero, volume * GameSettings.SfxVolume);
        }

        private void Awake()
        {
            _controller = GetComponent<DroneController>();
            _hook = GetComponentInChildren<DroneHook>();
            _rb = GetComponent<Rigidbody>();

            _motor = CreateSource("SFX_Motor", true, 0.35f);
            _motor.clip = Clip("motor_dron_loop");
            _motor.volume = 0f;
            if (_motor.clip != null)
            {
                // Random start so several plays do not sound identical.
                _motor.time = Random.Range(0f, _motor.clip.length * 0.9f);
                _motor.Play();
            }

            _oneShot = CreateSource("SFX_OneShot", false, 0.3f);
            _ui = CreateSource("SFX_UI", false, 0f);
            _ui.ignoreListenerPause = true;
        }

        private void OnDestroy()
        {
            if (_run != null)
            {
                _run.OnStateChanged -= HandleStateChanged;
                _run.OnFuelChanged -= HandleFuel;
                _run.OnIntegrityChanged -= HandleIntegrity;
            }
            foreach (TrashBinZone bin in _bins)
            {
                if (bin != null) bin.OnTrashDeposited -= HandleDeposit;
            }
            _bins.Clear();
        }

        private void Update()
        {
            HookUpEvents();
            UpdateMotor();
            UpdateClaw();
        }

        private void HookUpEvents()
        {
            if (_run == null && LevelRunManager.Instance != null)
            {
                _run = LevelRunManager.Instance;
                _run.OnStateChanged += HandleStateChanged;
                _run.OnFuelChanged += HandleFuel;
                _run.OnIntegrityChanged += HandleIntegrity;
            }

            if (_bins.Count != TrashBinZone.All.Count)
            {
                foreach (TrashBinZone bin in TrashBinZone.All)
                {
                    if (bin != null && _bins.Add(bin)) bin.OnTrashDeposited += HandleDeposit;
                }
            }
        }

        private void UpdateMotor()
        {
            if (_motor == null || _motor.clip == null) return;

            Vector3 velocity = _controller != null ? _controller.CurrentVelocity : Vector3.zero;
            if (velocity.sqrMagnitude < 0.0001f && _rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                velocity = _rb.linearVelocity;
#else
                velocity = _rb.velocity;
#endif
            }

            float speed01 = Mathf.Clamp01(velocity.magnitude / 8f);
            float climb01 = Mathf.Clamp01(velocity.y / 4f);
            float load = _hook != null && _hook.IsHoldingCargo ? 0.12f : 0f;

            bool ended = _run != null && _run.State != LevelRunState.Playing;
            bool paused = Time.timeScale <= 0.001f;
            float fadeTarget = paused ? 0f : ended ? 0.35f : 1f;
            _motorFade = Mathf.MoveTowards(_motorFade, fadeTarget, Time.unscaledDeltaTime * 2f);

            float targetPitch = 0.9f + speed01 * 0.35f + climb01 * 0.15f + load;
            float targetVolume = (0.24f + speed01 * 0.19f + load * 0.75f) * GameSettings.SfxVolume * _motorFade;

            _motor.pitch = Mathf.Lerp(_motor.pitch, targetPitch, Time.unscaledDeltaTime * 4f);
            _motor.volume = Mathf.Lerp(_motor.volume, targetVolume, Time.unscaledDeltaTime * 6f);
        }

        private void UpdateClaw()
        {
            if (_hook == null) return;
            bool holding = _hook.IsHoldingCargo;
            if (holding == _wasHolding) return;
            _wasHolding = holding;
            PlayOneShot(holding ? "garra_agarrar" : "garra_soltar", holding ? 0.9f : 0.45f);
        }

        private void HandleDeposit(GrabbableObject item, int count)
        {
            PlayUiLocal("deposito_tacho", 0.85f);
        }

        private void HandleStateChanged(LevelRunState state)
        {
            if (state == LevelRunState.Won) PlayUiLocal("nivel_completado", 1f);
            else if (state == LevelRunState.Lost) PlayUiLocal("nivel_fallido", 0.9f);
        }

        private void HandleFuel(float fuel, float start)
        {
            if (fuel > 3f) _fuelLowWarned = false;
            if (fuel > 1f) _fuelCriticalWarned = false;

            if (!_fuelLowWarned && fuel <= 3f && fuel > 1f)
            {
                _fuelLowWarned = true;
                PlayUiLocal("alerta", 0.7f);
            }
            else if (!_fuelCriticalWarned && fuel <= 1f && fuel > 0f)
            {
                _fuelCriticalWarned = true;
                PlayUiLocal("alerta", 0.9f);
            }
        }

        private void HandleIntegrity(float normalized)
        {
            if (normalized > 0.35f) _integrityWarned = false;
            if (!_integrityWarned && normalized <= 0.3f && normalized > 0f)
            {
                _integrityWarned = true;
                PlayUiLocal("alerta", 0.8f);
            }
        }

        private void PlayOneShot(string clipName, float volume)
        {
            AudioClip clip = Clip(clipName);
            if (clip != null && _oneShot != null) _oneShot.PlayOneShot(clip, volume * GameSettings.SfxVolume);
        }

        private void PlayUiLocal(string clipName, float volume)
        {
            AudioClip clip = Clip(clipName);
            if (clip != null && _ui != null) _ui.PlayOneShot(clip, volume * GameSettings.SfxVolume);
        }

        private AudioSource CreateSource(string sourceName, bool loop, float spatial)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = spatial;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 4f;
            source.maxDistance = 60f;
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
