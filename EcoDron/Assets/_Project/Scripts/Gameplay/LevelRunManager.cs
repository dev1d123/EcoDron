using System;
using EcoDron.Core;
using EcoDron.Data;
using EcoDron.Drone;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    public enum LevelRunState { Playing, Won, Lost }

    public enum LevelLoseReason { None, OutOfFuel, TooManyCollisions }

    /// <summary>
    /// Course rules shared by every level:
    /// - Score starts at 100% and loses an equal share on each obstacle collision (max 5 collisions = 0% = defeat).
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

        [Header("Choques")]
        [Tooltip("Minimum relative impact speed (m/s) for a contact to count as a crash.")]
        [SerializeField] private float minImpactSpeed = 2.2f;
        [Tooltip("Seconds during which further contacts are ignored after a crash.")]
        [SerializeField] private float collisionCooldown = 1.2f;

        private string _levelId;
        private float _secondsPerUnit;
        private float _nextCollisionTime;

        public static LevelRunManager Instance { get; private set; }

        public LevelRunState State { get; private set; } = LevelRunState.Playing;
        public LevelLoseReason LoseReason { get; private set; } = LevelLoseReason.None;
        public float Fuel { get; private set; } = BaseFuel;
        public float StartFuel { get; private set; } = BaseFuel;
        public float CarriedFuel { get; private set; }
        public int Collisions { get; private set; }
        public int Score => Mathf.RoundToInt(100f * (1f - Collisions / (float)MaxCollisions));
        public int StarsEarned { get; private set; }
        public float ElapsedSeconds { get; private set; }

        /// <summary>Fuel (current, start).</summary>
        public event Action<float, float> OnFuelChanged;
        /// <summary>Collisions so far, world contact point.</summary>
        public event Action<int, Vector3> OnCollision;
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
                      $"(10 + {CarriedFuel:0.0} heredado), 1 unidad cada {_secondsPerUnit:0.0}s, máximo {MaxCollisions} choques.");
        }

        private void Start()
        {
            if (_secondsPerUnit <= 0f) Initialize(null, null);

            DroneController drone = FindFirstObjectByType<DroneController>();
            if (drone != null && drone.GetComponent<DroneCrashSensor>() == null)
            {
                drone.gameObject.AddComponent<DroneCrashSensor>();
            }
            else if (drone == null)
            {
                Debug.LogWarning("[LevelRun] No se encontró DroneController: los choques no se contarán en este nivel.");
            }

            OnFuelChanged?.Invoke(Fuel, StartFuel);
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

        /// <summary>Called by <see cref="DroneCrashSensor"/> for every physical contact of the drone.</summary>
        public void ReportContact(Collision collision)
        {
            if (State != LevelRunState.Playing || Time.time < _nextCollisionTime) return;
            if (collision.collider == null || collision.collider.isTrigger) return;
            if (collision.collider.GetComponentInParent<GrabbableObject>() != null) return;
            if (collision.collider.GetComponentInParent<DroneController>() != null) return;
            if (collision.relativeVelocity.magnitude < minImpactSpeed) return;

            _nextCollisionTime = Time.time + collisionCooldown;
            Collisions = Mathf.Min(MaxCollisions, Collisions + 1);

            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : collision.transform.position;
            Debug.Log($"<b><color=#FF5359>[LevelRun]</color></b> Choque con '{collision.collider.name}' " +
                      $"({collision.relativeVelocity.magnitude:0.0} m/s). Choques {Collisions}/{MaxCollisions}, puntaje {Score}%.");
            OnCollision?.Invoke(Collisions, point);

            if (Collisions >= MaxCollisions)
            {
                Lose(LevelLoseReason.TooManyCollisions);
            }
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
            Time.timeScale = 0f;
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
            if (LevelRunManager.Instance != null)
            {
                LevelRunManager.Instance.ReportContact(collision);
            }
        }
    }
}
