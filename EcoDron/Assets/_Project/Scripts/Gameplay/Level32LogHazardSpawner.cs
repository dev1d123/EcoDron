using System.Collections.Generic;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class Level32LogHazardSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject logPrefab;
        [SerializeField] private Level32RiverHydraulics hydraulics;
        [SerializeField] private Transform[] laneStarts;
        [SerializeField] private Vector2 interval = new Vector2(7f, 12f);
        [SerializeField, Min(1)] private int maxActive = 6;

        private readonly List<GameObject> spawned = new();
        private float nextRelease;
        private int nextLane;

        private void Start()
        {
            if (logPrefab == null || hydraulics == null || laneStarts == null || laneStarts.Length != 5 ||
                !logPrefab.CompareTag("Untagged") || logPrefab.layer != 0 ||
                logPrefab.GetComponentInChildren<GrabbableObject>(true) != null)
            {
                Debug.LogError("La Muyuna requiere cinco salidas y un tronco sin configuración de basura.", this);
                enabled = false;
                return;
            }
            nextRelease = Time.time + 2.5f;
        }

        private void Update()
        {
            if (Time.time < nextRelease) return;
            spawned.RemoveAll(log => log == null);
            if (spawned.Count >= maxActive)
            {
                nextRelease = Time.time + 1f;
                return;
            }

            var start = laneStarts[nextLane];
            if (start == null) return;
            if (Physics.CheckBox(start.position, new Vector3(.68f, .29f, 1.38f), Quaternion.identity, 1, QueryTriggerInteraction.Ignore))
            {
                nextRelease = Time.time + .8f;
                return;
            }

            GameObject log = Instantiate(logPrefab, start.position, Quaternion.Euler(0f, 90f, 0f), transform);
            log.name = "Tronco de corriente - carril " + (nextLane + 1);
            log.transform.localScale = Vector3.one * Random.Range(.56f, .72f);
            var visual = log.transform.Find("Visual_Placeholder");
            if (visual != null) visual.localPosition += Vector3.down * .38f;
            var capsule = log.GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                Vector3 center = capsule.center;
                center.y -= .38f;
                capsule.center = center;
            }
            var body = log.GetComponent<Rigidbody>();
            if (body == null) body = log.AddComponent<Rigidbody>();
            body.mass = 2.2f;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            hydraulics.RegisterSpawnedLog(body, nextLane);
            spawned.Add(log);
            nextLane = (nextLane + 1) % laneStarts.Length;
            nextRelease = Time.time + Random.Range(interval.x, interval.y);
        }
    }
}
