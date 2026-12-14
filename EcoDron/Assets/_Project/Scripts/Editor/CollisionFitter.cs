using System.Collections.Generic;
using System.Linq;
using EcoDron.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UScene = UnityEngine.SceneManagement.Scene;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Ajusta las colisiones de la escenografía a los modelos nuevos.
    /// Al vestir los niveles, cada instancia (LP_*, LP3_*, …) recibió un hijo Visual_Cap2_* / Visual_Cap3_* pero
    /// conservó los colliders del placeholder (cápsula de tronco, esfera de copa, caja…), que ya no coinciden con lo
    /// que se ve: el dron chocaba contra el aire. Aquí se apagan esos colliders y se crean MeshColliders con las
    /// mallas sólidas del modelo (tronco y ramas, roca, tronco caído…). Hojas, pasto y musgo no chocan.
    /// No toca nada con Rigidbody (basura), tachos, plantillas de spawn ni modelos que ya traen colisión propia.
    /// </summary>
    public static class CollisionFitter
    {
        private static readonly string[] Levels =
        {
            "Scenario_01_Colegio/Level_1_1", "Scenario_01_Colegio/Level_1_2", "Scenario_01_Colegio/Level_1_3",
            "Scenario_02_Jardines/Level_2_1", "Scenario_02_Jardines/Level_2_2", "Scenario_02_Jardines/Level_2_3",
            "Scenario_03_Rio/Level_3_1", "Scenario_03_Rio/Level_3_2", "Scenario_03_Rio/Level_3_3",
        };

        private static readonly string[] FoliageMaterial = { "Cutout", "Ramillete", "Hoja", "Leaf", "Pasto", "Grass", "Flor" };
        private static readonly string[] FoliageRenderer = { "Copa", "Hojas", "Flores", "Musgo" };

        [MenuItem("EcoDron/Colisiones/Ajustar colisiones a los modelos (todos los niveles)")]
        public static void FitAllLevels()
        {
            var report = new List<string>();
            foreach (var lv in Levels)
            {
                var scene = EditorSceneManager.OpenScene($"Assets/_Project/Scenes/Scenarios/{lv}.unity", OpenSceneMode.Single);
                var r = FitScene(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.Add($"{scene.name}: {r}");
            }
            Debug.Log("[CollisionFitter]\n" + string.Join("\n", report));
        }

        /// <summary>Devuelve un resumen; no guarda la escena.</summary>
        public static string FitScene(UScene scene)
        {
            int objects = 0, disabled = 0, added = 0, skipped = 0;
            var visuals = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Where(t => (t.name.StartsWith("Visual_Cap2_") || t.name.StartsWith("Visual_Cap3_")) &&
                            PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                .ToList();

            foreach (var visual in visuals)
            {
                var holder = visual.parent;
                if (holder == null) continue;
                if (holder.name == "Visual_Placeholder" && holder.parent != null) holder = holder.parent;
                if (!IsStaticScenery(holder)) { skipped++; continue; }

                // Modelos con colisión hecha a mano (COL_* de los juegos del parque…): ya coinciden.
                if (visual.GetComponentsInChildren<Collider>(false).Any(c => c.enabled && !c.isTrigger)) { skipped++; continue; }

                objects++;
                foreach (var c in holder.GetComponentsInChildren<Collider>(true))
                {
                    if (!c.enabled || c.isTrigger || c.transform.IsChildOf(visual)) continue;
                    c.enabled = false;
                    Record(c);
                    disabled++;
                }

                foreach (var r in SolidRenderers(visual))
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var mc = r.GetComponent<MeshCollider>();
                    if (mc == null) mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    mc.convex = false;
                    mc.isTrigger = false;
                    mc.enabled = true;
                    added++;
                }
            }
            int boxes = FitGrabbableBoxes(visuals);
            return $"{objects} objetos ajustados, {disabled} colliders viejos apagados, {added} colliders de malla, {skipped} omitidos (basura/tachos/colisión propia), {boxes} cajas de basura ajustadas";
        }

        /// <summary>
        /// Basura que se agarra (Rigidbody + BoxCollider): si la caja es mucho más grande que el modelo nuevo, se ajusta
        /// a lo que se ve con un 10 % de margen para que siga siendo fácil de agarrar.
        /// </summary>
        private static int FitGrabbableBoxes(List<Transform> visuals)
        {
            int n = 0;
            foreach (var body in visuals.Select(v => v.GetComponentInParent<Rigidbody>(true)).Where(b => b != null).Distinct())
            {
                var mfs = body.GetComponentsInChildren<MeshRenderer>(false)
                    .Where(r => r.enabled).Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null).ToArray();
                if (mfs.Length == 0) continue;
                foreach (var box in body.GetComponents<BoxCollider>())
                {
                    if (!box.enabled || box.isTrigger) continue;
                    var fit = Cap2LevelDresser.LocalBounds(box.transform, mfs);
                    float boxVol = box.size.x * box.size.y * box.size.z, fitVol = fit.size.x * fit.size.y * fit.size.z;
                    if (fitVol <= 0f || boxVol < 1.8f * fitVol) continue;
                    box.center = fit.center;
                    box.size = fit.size * 1.1f;
                    Record(box);
                    n++;
                }
            }
            return n;
        }

        private static bool IsStaticScenery(Transform holder)
        {
            if (holder.GetComponentInParent<Rigidbody>(true) != null || holder.GetComponentInChildren<Rigidbody>(true) != null) return false;
            if (holder.GetComponentInParent<TrashBinZone>(true) != null || holder.GetComponentInChildren<TrashBinZone>(true) != null) return false;
            for (var p = holder; p != null; p = p.parent)
                if (p.name.Contains("Plantilla")) return false;
            return true;
        }

        /// <summary>Mallas del LOD0 que se ven sólidas: sin hojas, pasto, flores ni musgo.</summary>
        private static IEnumerable<MeshRenderer> SolidRenderers(Transform visual)
        {
            var lod = visual.GetComponent<LODGroup>();
            IEnumerable<Renderer> rs = lod != null && lod.lodCount > 0
                ? lod.GetLODs()[0].renderers.Where(r => r != null)
                : visual.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rs.OfType<MeshRenderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (FoliageRenderer.Any(n => r.name.StartsWith(n))) continue;
                if (r.sharedMaterials.Any(m => m != null && FoliageMaterial.Any(f => m.name.Contains(f)))) continue;
                var size = Vector3.Scale(mf.sharedMesh.bounds.size, r.transform.lossyScale);
                if (Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) < 0.25f) continue;
                yield return r;
            }
        }

        private static void Record(Object o)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }
}
