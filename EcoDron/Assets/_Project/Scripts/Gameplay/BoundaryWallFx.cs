using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Muestra las paredes invisibles de los límites del nivel como un campo de fuerza de hexágonos que aparece solo
    /// cuando el dron se acerca (shader EcoDron/URP/BoundaryField). Busca las cajas de límite de la escena
    /// (Scene_Flight_Bounds, Limites_Mapa, Limit*/Limite*), les pone una malla con ese material y cada cuadro pasa la
    /// posición del dron al shader. DroneController lo añade solo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoundaryWallFx : MonoBehaviour
    {
        private const string VisualName = "Limite_CampoFuerza";
        private static readonly int DronePosId = Shader.PropertyToID("_EcoDronDronePos");
        private static readonly string[] BoundsGroups = { "Scene_Flight_Bounds", "Limites_Mapa" };

        private readonly List<GameObject> _visuals = new List<GameObject>();

        private void Start()
        {
            var mat = Resources.Load<Material>("FX/M_BoundaryField");
            if (mat == null)
            {
                var sh = Shader.Find("EcoDron/URP/BoundaryField");
                if (sh == null) { enabled = false; return; }
                mat = new Material(sh);
            }

            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (var box in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
            {
                if (!IsBoundary(box)) continue;
                var go = new GameObject(VisualName) { layer = 2 }; // Ignore Raycast
                go.transform.SetParent(box.transform, false);
                go.transform.localPosition = box.center;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = box.size;
                go.AddComponent<MeshFilter>().sharedMesh = cube;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _visuals.Add(go);
            }
        }

        private void LateUpdate()
        {
            var p = transform.position;
            Shader.SetGlobalVector(DronePosId, new Vector4(p.x, p.y, p.z, 1f));
        }

        private void OnDisable() => Shader.SetGlobalVector(DronePosId, Vector4.zero);

        private void OnDestroy()
        {
            foreach (var v in _visuals) if (v != null) Destroy(v);
        }

        /// <summary>Caja sólida, sin nada visible, que pertenece a los límites de vuelo del nivel.</summary>
        private static bool IsBoundary(BoxCollider box)
        {
            if (!box.enabled || box.isTrigger || box.attachedRigidbody != null) return false;
            var mr = box.GetComponent<MeshRenderer>();
            if (mr != null && mr.enabled) return false;
            string n = box.name;
            if (n.StartsWith("Limit")) return true; // Limit, Limite_*, Limite_Techo_Dron…
            var parent = box.transform.parent;
            if (parent == null) return false;
            foreach (var g in BoundsGroups) if (parent.name == g) return true;
            return false;
        }
    }
}
