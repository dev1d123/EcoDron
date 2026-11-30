using System.Collections.Generic;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Controls frequent river trash waves in fast-current levels.
    /// Releases floating GrabbableObjects from upstream lanes on a cadence and
    /// automatically recirculates missed items back upstream if they cross the
    /// downstream exit line without being deposited, preventing level softlocks.
    /// </summary>
    public class RiverTrashFlowController : MonoBehaviour
    {
        [Header("Managed Floating Trash Pool")]
        [SerializeField] private List<GrabbableObject> floatingTrashPool = new List<GrabbableObject>();

        [Header("Upstream Release Lanes")]
        [SerializeField] private List<Transform> upstreamSpawnPoints = new List<Transform>();
        [SerializeField, Min(0.5f)] private float releaseIntervalSeconds = 4.0f;
        [SerializeField, Min(1)] private int maxSimultaneousInRiver = 3;
        [SerializeField] private Vector3 initialReleaseVelocity = new Vector3(3.4f, 0f, 0f);

        [Header("Downstream Recirculation")]
        [Tooltip("World X threshold past which un-grabbed river trash is recycled back upstream.")]
        [SerializeField] private float downstreamRecycleX = 36f;
        [SerializeField] private float recycleHoldDelay = 1.0f;

        private readonly HashSet<GrabbableObject> _depositedItems = new HashSet<GrabbableObject>();
        private readonly HashSet<GrabbableObject> _waitingToRelease = new HashSet<GrabbableObject>();
        private readonly List<TrashBinZone> _bins = new List<TrashBinZone>();

        private float _releaseTimer;
        private int _nextLaneIndex;
        private int _recirculatedCount;

        public int RecirculatedCount => _recirculatedCount;
        public int ActiveInRiverCount => CountActiveInRiver();
        public int WaitingCount => _waitingToRelease.Count;

        public void Configure(
            List<GrabbableObject> pool,
            List<Transform> spawnLanes,
            float intervalSeconds = 4.0f,
            int maxSimultaneous = 3,
            float recycleX = 36f,
            Vector3? initialVelocity = null)
        {
            floatingTrashPool = pool ?? new List<GrabbableObject>();
            upstreamSpawnPoints = spawnLanes ?? new List<Transform>();
            releaseIntervalSeconds = Mathf.Max(0.5f, intervalSeconds);
            maxSimultaneousInRiver = Mathf.Max(1, maxSimultaneous);
            downstreamRecycleX = recycleX;
            if (initialVelocity.HasValue) initialReleaseVelocity = initialVelocity.Value;
        }

        private void Awake()
        {
            _bins.Clear();
            TrashBinZone[] foundBins = FindObjectsByType<TrashBinZone>(FindObjectsSortMode.None);
            for (int i = 0; i < foundBins.Length; i++)
            {
                if (foundBins[i] != null) _bins.Add(foundBins[i]);
            }
        }

        private void OnEnable()
        {
            for (int i = 0; i < _bins.Count; i++)
            {
                if (_bins[i] != null)
                {
                    _bins[i].OnTrashDeposited -= HandleTrashDeposited;
                    _bins[i].OnTrashDeposited += HandleTrashDeposited;
                }
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < _bins.Count; i++)
            {
                if (_bins[i] != null)
                {
                    _bins[i].OnTrashDeposited -= HandleTrashDeposited;
                }
            }
        }

        private void Start()
        {
            InitializePoolForFlow();
        }

        public void InitializePoolForFlow()
        {
            _waitingToRelease.Clear();
            _releaseTimer = 0.25f;
            _nextLaneIndex = 0;

            // Keep first item active immediately, hold the rest in upstream staging
            for (int i = 0; i < floatingTrashPool.Count; i++)
            {
                GrabbableObject item = floatingTrashPool[i];
                if (item == null || _depositedItems.Contains(item)) continue;

                if (i == 0)
                {
                    ReleaseItemAtNextLane(item);
                }
                else
                {
                    StageItemForLaterRelease(item);
                }
            }
        }

        private void Update()
        {
            StepFlow(Time.deltaTime);
        }

        /// <summary>
        /// Advances release cadence and downstream recirculation by deltaTime.
        /// </summary>
        public void StepFlow(float deltaTime)
        {
            // 1. Check for missed items crossing the downstream exit line
            for (int i = 0; i < floatingTrashPool.Count; i++)
            {
                GrabbableObject item = floatingTrashPool[i];
                if (item == null || _depositedItems.Contains(item) || _waitingToRelease.Contains(item)) continue;
                if (item.IsGrabbed) continue;

                if (item.transform.position.x >= downstreamRecycleX)
                {
                    _recirculatedCount++;
                    StageItemForLaterRelease(item);
                    _releaseTimer = Mathf.Min(_releaseTimer, recycleHoldDelay);
                    Debug.Log($"<b><color=#FFD166>[RiverTrashFlow]</color></b> Residuo <b>{item.name}</b> cruzó el final del río y vuelve a entrar río arriba.");
                }
            }

            // 2. Release next waiting item when cadence allows and active count < maxSimultaneousInRiver
            if (_waitingToRelease.Count > 0 && CountActiveInRiver() < maxSimultaneousInRiver)
            {
                _releaseTimer -= deltaTime;
                if (_releaseTimer <= 0f)
                {
                    GrabbableObject next = PopNextWaitingItem();
                    if (next != null)
                    {
                        ReleaseItemAtNextLane(next);
                        _releaseTimer = releaseIntervalSeconds;
                    }
                }
            }
        }

        public void MarkItemDeposited(GrabbableObject item)
        {
            if (item == null) return;
            _depositedItems.Add(item);
            _waitingToRelease.Remove(item);
        }

        private void HandleTrashDeposited(GrabbableObject item, int count)
        {
            MarkItemDeposited(item);
        }

        private void StageItemForLaterRelease(GrabbableObject item)
        {
            if (item == null) return;
            _waitingToRelease.Add(item);
            item.gameObject.SetActive(false);
        }

        private void ReleaseItemAtNextLane(GrabbableObject item)
        {
            if (item == null) return;
            _waitingToRelease.Remove(item);

            Vector3 spawnPos = transform.position;
            if (upstreamSpawnPoints != null && upstreamSpawnPoints.Count > 0)
            {
                Transform lane = upstreamSpawnPoints[_nextLaneIndex % upstreamSpawnPoints.Count];
                _nextLaneIndex++;
                if (lane != null) spawnPos = lane.position;
            }

            item.gameObject.SetActive(true);
            item.transform.position = spawnPos;
            item.transform.rotation = Quaternion.identity;

            Rigidbody rb = item.Rigidbody != null ? item.Rigidbody : item.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = true;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = initialReleaseVelocity;
#else
                rb.velocity = initialReleaseVelocity;
#endif
                rb.angularVelocity = Vector3.zero;
            }
        }

        private GrabbableObject PopNextWaitingItem()
        {
            for (int i = 0; i < floatingTrashPool.Count; i++)
            {
                GrabbableObject item = floatingTrashPool[i];
                if (item != null && _waitingToRelease.Contains(item) && !_depositedItems.Contains(item))
                {
                    return item;
                }
            }
            return null;
        }

        private int CountActiveInRiver()
        {
            int count = 0;
            for (int i = 0; i < floatingTrashPool.Count; i++)
            {
                GrabbableObject item = floatingTrashPool[i];
                if (item != null && item.gameObject.activeSelf && !_depositedItems.Contains(item) && !_waitingToRelease.Contains(item))
                {
                    count++;
                }
            }
            return count;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1.0f, 0.35f, 0.35f, 0.7f);
            Vector3 lineCenter = new Vector3(downstreamRecycleX, 0.5f, 0f);
            Gizmos.DrawLine(lineCenter + new Vector3(0f, 0f, -14f), lineCenter + new Vector3(0f, 0f, 14f));
        }
    }
}
