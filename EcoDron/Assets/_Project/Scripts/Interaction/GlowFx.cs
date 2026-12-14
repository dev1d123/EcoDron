using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.Interaction
{
    /// <summary>
    /// Piezas compartidas del resaltado: cáscaras brillantes (shader CargoGlow) sobre las mallas visibles de un objeto
    /// y un haz de luz vertical (shader DropMarker). Lo usan CargoHighlight (basura) y BinHighlight (tachos).
    /// </summary>
    public static class GlowFx
    {
        public const string ShellName = "CargoGlow_Shell";
        public const string BeaconName = "CargoGlow_Beacon";

        public static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        public static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        public static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
        public static readonly int InflateId = Shader.PropertyToID("_Inflate");
        public static readonly int ColorId = Shader.PropertyToID("_Color");

        private static Material s_glow, s_beacon;

        /// <summary>Mallas visibles del objeto (solo el LOD0 si tiene LODGroup), sin cáscaras previas.</summary>
        public static List<MeshRenderer> VisibleRenderers(Transform root, Func<Transform, bool> exclude = null)
        {
            var hiddenLods = new HashSet<Renderer>();
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = lod.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null) hiddenLods.Add(r);
            }

            var list = new List<MeshRenderer>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == ShellName || !r.enabled || !r.gameObject.activeInHierarchy || hiddenLods.Contains(r)) continue;
                if (exclude != null && exclude(r.transform)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                list.Add(r);
            }
            return list;
        }

        public static Bounds Bounds(List<MeshRenderer> renderers)
        {
            Bounds b = default; bool any = false;
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>Crea una cáscara brillante hija de cada renderer. Devuelve el grosor (m) usado.</summary>
        public static float BuildShells(List<MeshRenderer> sources, List<MeshRenderer> shells, float inflateFactor = 0.03f, float maxInflate = 0.04f)
        {
            var mat = GlowMaterial();
            if (mat == null || sources.Count == 0) return 0f;
            float inflate = Mathf.Clamp(Bounds(sources).size.magnitude * inflateFactor, 0.012f, maxInflate);
            foreach (var src in sources)
            {
                var mesh = src.GetComponent<MeshFilter>().sharedMesh;
                var go = new GameObject(ShellName) { layer = src.gameObject.layer };
                go.transform.SetParent(src.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var shell = go.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                shell.sharedMaterials = mats;
                Quiet(shell);
                shell.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                shell.allowOcclusionWhenDynamic = false;
                shells.Add(shell);
            }
            return inflate;
        }

        /// <summary>Haz vertical que se desvanece hacia arriba (capa Ignore Raycast).</summary>
        public static LineRenderer BuildBeacon(Transform parent, float width, float baseAlpha = 0.55f)
        {
            var mat = BeaconMaterial();
            if (mat == null) return null;
            var go = new GameObject(BeaconName) { layer = 2 };
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = mat;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.alignment = LineAlignment.View;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
            line.widthMultiplier = width;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(baseAlpha, 0f), new GradientAlphaKey(baseAlpha * 0.65f, 0.35f), new GradientAlphaKey(0f, 1f) });
            line.colorGradient = grad;
            Quiet(line);
            return line;
        }

        private static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Material GlowMaterial()
        {
            if (s_glow != null) return s_glow;
            s_glow = Resources.Load<Material>("FX/M_CargoGlow");
            if (s_glow == null)
            {
                var sh = Shader.Find("EcoDron/URP/CargoGlow");
                if (sh != null) s_glow = new Material(sh);
            }
            return s_glow;
        }

        private static Material BeaconMaterial()
        {
            if (s_beacon != null) return s_beacon;
            s_beacon = Resources.Load<Material>("FX/M_DropMarker_Ring");
            if (s_beacon == null)
            {
                var sh = Shader.Find("EcoDron/URP/DropMarker");
                if (sh != null) s_beacon = new Material(sh);
            }
            return s_beacon;
        }
    }
}
