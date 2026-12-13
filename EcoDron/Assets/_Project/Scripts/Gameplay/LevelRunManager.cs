using System;
using EcoDron.Core;
using EcoDron.Data;
using EcoDron.Drone;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    public enum LevelRunState { Playing, Won, Lost }

    public enum LevelLoseReason { None, OutOfFuel, Destroyed, TooManyCollisions }

    /// <summary>
    /// Course rules shared by every level:
    /// - Score = drone integrity. It starts at 100% and drops with the force of every impact
    ///   (scraping along walls wears it down too). 0% or 5 hard crashes = defeat.
    /// - Fuel starts at 10 units plus whatever was left over from the previous level, and burns with time.
    /// Created at runtime by <see cref="LevelSessionController"/>, so every level scene gets it automatically.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelRunManager : MonoBehaviour
    {
        public const float BaseFuel = 10f;
        public const int MaxCollisions = 5;

        [Header("Combustible")]
        [Tooltip("10 units of fuel last LevelDataSO.timeLimitSeconds multiplied by this factor.")]
        [SerializeField] private float fuelDurationMultiplier = 1.5f;
        [Tooltip("Seconds per fuel unit when the level has no LevelDataSO.")]
        [SerializeField] private float fallbackSecondsPerUnit = 15f;

        [Header("Impactos (según fuerza)")]
        [Tooltip("Approach speed (m/s) below which a contact is only a harmless tap (sparks, no damage).")]
        [SerializeField] private float minDamageSpeed = 1.2f;
        [Tooltip("Approach speed (m/s) that deals the maximum damage.")]
        [SerializeField] private float maxDamageSpeed = 10f;
        [SerializeField] private float minImpactDamage = 4f;
        [SerializeField] private float maxImpactDamage = 38f;
        [Tooltip("Approach speed (m/s) from which an impact counts as a hard crash (max 5).")]
        [SerializeField] private float hardCrashSpeed = 3f;
        [Tooltip("Seconds during which another damaging impact is ignored.")]
        [SerializeField] private float impactCooldown = 0.35f;

        [Header("Roce (scraping)")]
        [Tooltip("Sliding speed (m/s) along a surface from which the drone scrapes and wears.")]
        [SerializeField] private float minScrapeSpeed = 0.8f;
        [Tooltip("Integrity lost per second per m/s of sliding speed.")]
        [SerializeField] private float scrapeDamagePerSpeed = 1.2f;
        [SerializeField] private float maxScrapeDamagePerSecond = 8f;

        private string _levelId;
        private float _secondsPerUnit;
        private float _nextImpactTime;
        private DroneIntegrityController _integrityVisuals;
        private Transform _drone;

        public static LevelRunManager Instance { get; private set; }

        public LevelRunState State { get; private set; } = LevelRunState.Playing;
        public LevelLoseReason LoseReason { get; private set; } = LevelLoseReason.None;
        public float Fuel { get; private set; } = BaseFuel;
        public float StartFuel { get; private set; } = BaseFuel;
        public float CarriedFuel { get; private set; }
        public float Integrity { get; private set; } = 100f;
        public int Collisions { get; private set; }
        public int Score => Mathf.CeilToInt(Integrity);
        public int StarsEarned { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float LastImpactForce { get; private set; }

        /// <summary>Fuel (current, start).</summary>
        public event Action<float, float> OnFuelChanged;
        /// <summary>Integrity 0..1, any time it changes.</summary>
        public event Action<float> OnIntegrityChanged;
        /// <summary>Impact: point, surface normal, severity 0..1, damage taken, counted as hard crash.</summary>
        public event Action<Vector3, Vector3, float, float, bool> OnImpact;
        /// <summary>Scrape (every physics step while sliding): point, normal, sliding direction, intensity 0..1.</summary>
        public event Action<Vector3, Vector3, Vector3, float> OnScrape;
        public event Action<LevelRunState> OnStateChanged;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        public void Initialize(LevelDataSO level, LevelDataSO previousLevel)
        {
            _levelId = level != null ? level.levelId : CampaignProgress.SelectedLevelId;
            CarriedFuel = previousLevel != null ? SaveManager.GetLevelFuelLeft(previousLevel.levelId) : 0f;
            StartFuel = BaseFuel + CarriedFuel;
            Fuel = StartFuel;

            _secondsPerUnit = level != null && level.timeLimitSeconds > 0
                ? level.timeLimitSeconds * fuelDurationMultiplier / BaseFuel
                : fallbackSecondsPerUnit;

            Debug.Log($"<b><color=#00E5FF>[LevelRun]</color></b> Nivel {_levelId}: combustible inicial {StartFuel:0.0} " +
                      $"(10 + {CarriedFuel:0.0} heredado), 1 unidad cada {_secondsPerUnit:0.0}s, integridad 100%, máximo {MaxCollisions} choques fuertes.");
        }

        private void Start()
        {
            if (_secondsPerUnit <= 0f) Initialize(null, null);

            DroneController drone = FindAnyObjectByType<DroneController>();
            if (drone != null)
            {
                _drone = drone.transform;
                if (drone.GetComponent<DroneCrashSensor>() == null) drone.gameObject.AddComponent<DroneCrashSensor>();

                // Rust/wear visuals follow this manager's integrity instead of computing their own damage.
                _integrityVisuals = drone.GetComponent<DroneIntegrityController>();
                if (_integrityVisuals != null) _integrityVisuals.UseExternalDamage(true);
            }
            else
            {
                Debug.LogWarning("[LevelRun] No se encontró DroneController: los choques no se contarán en este nivel.");
            }

            OnFuelChanged?.Invoke(Fuel, StartFuel);
            OnIntegrityChanged?.Invoke(Integrity / 100f);
        }

        private void Update()
        {
            if (State != LevelRunState.Playing) return;

            ElapsedSeconds += Time.deltaTime;
            Fuel = Mathf.Max(0f, Fuel - Time.deltaTime / _secondsPerUnit);
            OnFuelChanged?.Invoke(Fuel, StartFuel);

            if (Fuel <= 0f)
            {
                Lose(LevelLoseReason.OutOfFuel);
            }
        }

        private static bool Ignored(Collision collision)
        {
            Collider other = collision.collider;
            return other == null
                   || other.isTrigger
                   || other.GetComponentInParent<GrabbableObject>() != null
                   || other.GetComponentInParent<DroneController>() != null;
        }

        private void ContactFrame(Collision collision, out Vector3 point, out Vector3 normal)
        {
            if (collision.contactCount > 0)
            {
                ContactPoint contact = collision.GetContact(0);
                point = contact.point;
                normal = contact.normal;
            }
            else
            {
                point = collision.collider.ClosestPoint(_drone != null ? _drone.position : collision.transform.position);
                normal = Vector3.zero;
            }

            if (normal == Vector3.zero && _drone != null)
            {
                normal = (_drone.position - point).normalized;
            }
        }

        /// <summary>Called by <see cref="DroneCrashSensor"/> when the drone hits something.</summary>
        public void ReportImpact(Collision collision)
        {
            if (State != LevelRunState.Playing || Ignored(collision)) return;

            ContactFrame(collision, out Vector3 point, out Vector3 normal);
            Vector3 relative = collision.relativeVelocity;
            // Force of the hit = speed into the surface, not the speed of sliding past it.
            float approach = normal != Vector3.zero ? Mathf.Abs(Vector3.Dot(relative, normal)) : relative.magnitude;
            float severity = Mathf.InverseLerp(minDamageSpeed, maxDamageSpeed, approach);
            LastImpactForce = collision.impulse.magnitude / Time.fixedDeltaTime;

            if (approach < minDamageSpeed || Time.time < _nextImpactTime)
            {
                // Harmless tap: small sparks only.
                if (approach > minDamageSpeed * 0.5f)
                {
                    OnImpact?.Invoke(point, normal, Mathf.Clamp01(approach / maxDamageSpeed) * 0.5f, 0f, false);
                }
                return;
            }

            _nextImpactTime = Time.time + impactCooldown;
            float damage = Mathf.Lerp(minImpactDamage, maxImpactDamage, Mathf.Pow(severity, 1.2f));
            bool hardCrash = approach >= hardCrashSpeed;
            if (hardCrash) Collisions = Mathf.Min(MaxCollisions, Collisions + 1);

            ApplyDamage(damage);
            Debug.Log($"<b><color=#FF5359>[LevelRun]</color></b> Impacto con '{collision.collider.name}' a {approach:0.0} m/s " +
                      $"(~{LastImpactForce:0} N): -{damage:0.0}% integridad → {Integrity:0}%" +
                      (hardCrash ? $" | choque fuerte {Collisions}/{MaxCollisions}" : string.Empty));
            OnImpact?.Invoke(point, normal, Mathf.Max(severity, 0.08f), damage, hardCrash);

            CheckDefeat();
        }

        /// <summary>Called by <see cref="DroneCrashSensor"/> every physics step while the drone stays in contact.</summary>
        public void ReportContactStay(Collision collision)
        {
            if (State != LevelRunState.Playing || Ignored(collision)) return;

            ContactFrame(collision, out Vector3 point, out Vector3 normal);
            Vector3 sliding = normal != Vector3.zero
                ? Vector3.ProjectOnPlane(collision.relativeVelocity, normal)
                : collision.relativeVelocity;
            float speed = sliding.magnitude;
            if (speed < minScrapeSpeed) return;

            float damage = Mathf.Min(speed * scrapeDamagePerSpeed, maxScrapeDamagePerSecond) * Time.fixedDeltaTime;
            ApplyDamage(damage);
            OnScrape?.Invoke(point, normal, sliding / speed, Mathf.InverseLerp(minScrapeSpeed, 6f, speed));

            CheckDefeat();
        }

        private void ApplyDamage(float damage)
        {
            if (damage <= 0f) return;

            Integrity = Mathf.Max(0f, Integrity - damage);
            float normalized = Integrity / 100f;
            if (_integrityVisuals != null) _integrityVisuals.SetExternalIntegrity(normalized);
            OnIntegrityChanged?.Invoke(normalized);
        }

        private void CheckDefeat()
        {
            if (Integrity <= 0f) Lose(LevelLoseReason.Destroyed);
            else if (Collisions >= MaxCollisions) Lose(LevelLoseReason.TooManyCollisions);
        }

        /// <summary>Ends the level as a win, computes stars and stores score and leftover fuel.</summary>
        public void CompleteLevel()
        {
            if (State != LevelRunState.Playing) return;

            State = LevelRunState.Won;
            StarsEarned = Score >= 80 ? 3 : Score >= 40 ? 2 : 1;
            SaveManager.SetLevelResult(_levelId, StarsEarned, Score, Fuel);
            OnStateChanged?.Invoke(State);
        }

        private void Lose(LevelLoseReason reason)
        {
            if (State != LevelRunState.Playing) return;

            State = LevelRunState.Lost;
            LoseReason = reason;
            Debug.Log($"<b><color=#FF5359>[LevelRun]</color></b> Derrota en el nivel {_levelId}: {reason}.");
            OnStateChanged?.Invoke(State);
        }
    }

    /// <summary>Forwards the drone's collisions to the active <see cref="LevelRunManager"/>.</summary>
    [DisallowMultipleComponent]
    public sealed class DroneCrashSensor : MonoBehaviour
    {
        private void OnCollisionEnter(Collision collision)
        {
            if (LevelRunManager.Instance != null) LevelRunManager.Instance.ReportImpact(collision);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (LevelRunManager.Instance != null) LevelRunManager.Instance.ReportContactStay(collision);
        }
    }
}
