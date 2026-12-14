using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Prefabs del capítulo 2 a partir de los FBX Cap2_*: colliders desde las mallas COL_*, LODGroup armado
    /// a mano (los nombres de LOD del pino/colina no siguen la convención de Unity) y piezas sueltas de los
    /// paquetes de variantes (matas de pasto, helechos).
    /// </summary>
    public static class Cap2PrefabFactory
    {
        public const string PrefabRoot = "Assets/_Project/Prefabs/Scenario_02/Cap2";

        public static GameObject Get(string group, string name, bool rebuild = false) =>
            Build(Cap2ArtPipeline.ModelsRoot, PrefabRoot, group, name, rebuild);

        internal static GameObject Build(string modelsRoot, string prefabRoot, string group, string name, bool rebuild)
        {
            string prefabPath = $"{prefabRoot}/{group}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null && !rebuild) return existing;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{modelsRoot}/{group}/{name}.fbx");
            if (model == null) { Debug.LogError($"[Cap2PrefabFactory] No existe el FBX {group}/{name}"); return null; }
            Directory.CreateDirectory($"{prefabRoot}/{group}");
            AssetDatabase.Refresh();

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Finish(inst, name);
                return PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            }
            finally { Object.DestroyImmediate(inst); }
        }

        /// <summary>Una variante de un FBX que trae varias (Cap2_Matas_Pasto → Cap2_Mata_Pasto_03).</summary>
        public static GameObject GetPart(string group, string pack, string part, bool rebuild = false) =>
            BuildPart(Cap2ArtPipeline.ModelsRoot, PrefabRoot, group, pack, part, rebuild);

        internal static GameObject BuildPart(string modelsRoot, string prefabRoot, string group, string pack, string part, bool rebuild)
        {
            string prefabPath = $"{prefabRoot}/{group}/{part}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null && !rebuild) return existing;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{modelsRoot}/{group}/{pack}.fbx");
            if (model == null) { Debug.LogError($"[Cap2PrefabFactory] No existe el FBX {group}/{pack}"); return null; }
            Directory.CreateDirectory($"{prefabRoot}/{group}");
            AssetDatabase.Refresh();

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var root = new GameObject(part);
            try
            {
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var child = inst.transform.Find(part);
                if (child == null) { Debug.LogError($"[Cap2PrefabFactory] {pack} no tiene {part}"); return null; }
                child.SetParent(root.transform, false);
                child.localPosition = Vector3.zero;
                Finish(root, part);
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { Object.DestroyImmediate(inst); Object.DestroyImmediate(root); }
        }

        public const string MeshRoot = "Assets/_Project/Meshes/Scenario_02/Cap2";

        // Parches de musgo que vinieron como placas planas: se proyectan sobre el cuerpo que tienen debajo.
        private static readonly Dictionary<string, string[]> MossPatches = new Dictionary<string, string[]>
        {
            { "Cap2_Roca_Musgo", new[] { "Roca_Musgo_Tapa" } },
            { "Cap2_Tronco_Caido", new[] { "Musgo_Superior" } },
            { "Cap2_Tronco_Hueco", new[] { "Musgo_Lomo" } },
            { "Cap2_Muro_Ruina_Bajo", new[] { "Musgo_Techo_1", "Musgo_Techo_2" } },
            { "Cap2_Arco_Piedra", new[] { "Arco_Musgo" } },
        };

        private static void Finish(GameObject inst, string name)
        {
            if (MossPatches.TryGetValue(name, out var patches))
                foreach (var p in patches) DrapeOnBody(inst, name, p, 0.015f);

            // COL_* → MeshCollider sin render
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true).Where(m => m.name.StartsWith("COL_")).ToArray())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                Object.DestroyImmediate(mf.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(mf);
            }

            // LODs
            var oldLod = inst.GetComponent<LODGroup>();
            if (oldLod != null) Object.DestroyImmediate(oldLod);
            var lodRoots = Enumerable.Range(0, 3).Select(i => inst.transform.Find($"{name}_LOD{i}")).ToArray();
            if (lodRoots.Any(t => t != null))
            {
                float[] heights = lodRoots[0] != null ? new[] { 0.32f, 0.11f, 0.012f } : new[] { 0f, 0.10f, 0.008f };
                var lods = Enumerable.Range(0, 3).Where(i => lodRoots[i] != null)
                    .Select(i => new LOD(heights[i], lodRoots[i].GetComponentsInChildren<Renderer>(true))).ToArray();
                // el último LOD presente aguanta hasta lejos (troncos con solo LOD0 y LOD1)
                lods[lods.Length - 1].screenRelativeTransitionHeight = Mathf.Min(lods[lods.Length - 1].screenRelativeTransitionHeight, 0.012f);
                var group = inst.AddComponent<LODGroup>();
                group.SetLODs(lods);
                group.fadeMode = LODFadeMode.None;
                group.RecalculateBounds();
            }

            ApplyRenderSettings(inst);
        }

        /// <summary>
        /// Baja cada vértice del parche hasta la superficie del cuerpo (rayo vertical contra sus triángulos),
        /// conservando el grosor del parche. Los vértices sin cuerpo debajo bajan lo mismo que la media.
        /// </summary>
        private static void DrapeOnBody(GameObject inst, string name, string patchName, float lift)
        {
            var patch = inst.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == patchName);
            if (patch == null) { Debug.LogWarning($"[Cap2PrefabFactory] {name} sin {patchName}"); return; }
            var bodies = inst.GetComponentsInChildren<MeshFilter>(true)
                .Where(m => m != patch && !m.name.StartsWith("COL_") && !m.name.Contains("Musgo") && !m.name.Contains("Pasto")).ToArray();
            var tris = new List<Vector3>();
            foreach (var b in bodies)
            {
                var v = b.sharedMesh.vertices; var t = b.sharedMesh.triangles;
                for (int i = 0; i < t.Length; i++) tris.Add(b.transform.TransformPoint(v[t[i]]));
            }

            var src = patch.sharedMesh;
            var verts = src.vertices;
            float minY = verts.Min(v => v.y);
            var newWorld = new Vector3?[verts.Length];
            float sumDrop = 0f; int hits = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                var w = patch.transform.TransformPoint(verts[i]);
                float? top = HighestHit(tris, w.x, w.z);
                if (top == null) continue;
                float wMin = patch.transform.TransformPoint(new Vector3(verts[i].x, minY, verts[i].z)).y;
                float y = top.Value + lift + (w.y - wMin);
                sumDrop += w.y - y; hits++;
                newWorld[i] = new Vector3(w.x, y, w.z);
            }
            if (hits == 0) return;
            float avgDrop = sumDrop / hits;
            for (int i = 0; i < verts.Length; i++)
            {
                var w = newWorld[i] ?? patch.transform.TransformPoint(verts[i]) - new Vector3(0f, avgDrop, 0f);
                verts[i] = patch.transform.InverseTransformPoint(w);
            }

            Directory.CreateDirectory(MeshRoot);
            string path = $"{MeshRoot}/{name}_{patchName}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            if (create) mesh = new Mesh(); else mesh.Clear();
            mesh.name = patchName;
            mesh.indexFormat = src.indexFormat;
            mesh.vertices = verts;
            mesh.uv = src.uv;
            mesh.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) mesh.SetTriangles(src.GetTriangles(s), s);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            patch.sharedMesh = mesh;
        }

        private static float? HighestHit(List<Vector3> tris, float x, float z)
        {
            float? best = null;
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                // baricéntricas en XZ
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                float l3 = 1f - l1 - l2;
                if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                float y = l1 * a.y + l2 * b.y + l3 * c.y;
                if (best == null || y > best.Value) best = y;
            }
            return best;
        }

        private static void ApplyRenderSettings(GameObject inst)
        {
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                bool special = r.sharedMaterials.Any(m => m != null && (m.name.StartsWith("MI_Cristal_") || m.name == "MI_Vidrio" || m.name == "MI_Emisivo_Farol" || m.name == "MI_Indicador"));
                if (special) r.shadowCastingMode = ShadowCastingMode.Off;
                bool smallPlant = r.sharedMaterials.Any(m => m != null && (m.name == "MI_Pasto_Cutout" || m.name == "MI_Helecho_Cutout" || m.name == "MI_LeafSet026_Cutout" || m.name == "MI_Foliage007_Cutout"
                    || m.name == "MI_Gramalote_Cutout" || m.name == "MI_Huama_Cutout" || m.name == "MI_Flor_Huama" || m.name == "MI_Red_Cutout"));
                if (smallPlant) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
