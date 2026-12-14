using System.Collections.Generic;
using System.IO;
using System.Linq;
using EcoDron.Gameplay;
using EcoDron.Gameplay.Scenario02;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Viste los niveles 2.1, 2.2 y 2.3 con los modelos Cap2_*.
    /// No modifica los prefabs compartidos (LP_*, LP3_*, Prop_*, Trash_*), que también usa el capítulo 3:
    /// cada instancia recibe un hijo Visual_Cap2_* y se apaga su visual anterior. Colliders y scripts no cambian.
    /// Re-ejecutable.
    /// </summary>
    public static class Cap2LevelDresser
    {
        private const string ScenesDir = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/";
        private const string VisualPrefix = "Visual_Cap2_";

        private static GameObject P(string group, string name) => Cap2PrefabFactory.Get(group, name);
        private static GameObject Part(string group, string pack, string part) => Cap2PrefabFactory.GetPart(group, pack, part);

        [MenuItem("EcoDron/Capitulo 2/2. Vestir Nivel 2.1 (Parque)")]
        public static void DressLevel21()
        {
            var scene = EditorSceneManager.OpenScene(ScenesDir + "Level_2_1.unity", OpenSceneMode.Single);
            var inst = PrefabInstances(scene);

            foreach (var t in inst.Where(i => Src(i) == "Prop_BancaParque")) DressProp(t, P("Parque_2_1", "Cap2_Banca_Parque"), false);
            foreach (var t in inst.Where(i => Src(i) == "Prop_Resbalin")) DressProp(t, P("Parque_2_1", "Cap2_Resbalin"), false);
            foreach (var t in inst.Where(i => Src(i) == "Prop_Carrusel")) DressProp(t, P("Parque_2_1", "Cap2_Carrusel"), false, "Carrusel_Base");
            foreach (var t in inst.Where(i => Src(i) == "Prop_Columpios")) DressProp(t, P("Parque_2_1", "Cap2_Columpios"), false, "*");
            foreach (var t in inst.Where(i => Src(i) == "Prop_Subibaja")) DressProp(t, P("Parque_2_1", "Cap2_Subibaja"), false, "Subibaja_Base");
            foreach (var t in inst.Where(i => Src(i) == "Prop_Arenero")) DressProp(t, P("Parque_2_1", "Cap2_Arenero"), false, "Arenero_Marco");
            foreach (var t in inst.Where(i => Src(i) == "Prop_TachoParque")) DressBin(t);
            DressAllTrash(inst);

            var decor = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            var parqueTrees = new[] { P("Vegetacion", "Cap2_Arbol_Parque_A"), P("Vegetacion", "Cap2_Arbol_Parque_B") };
            var bushes = new[] { P("Vegetacion", "Cap2_Arbusto_A"), P("Vegetacion", "Cap2_Arbusto_B"), P("Vegetacion", "Cap2_Arbusto_C") };
            var rocks = new[] { P("Parque_2_1", "Cap2_Roca_Parque_A"), P("Parque_2_1", "Cap2_Roca_Parque_B"), P("Parque_2_1", "Cap2_Roca_Parque_C") };
            var matas = Enumerable.Range(1, 6).Select(i => Part("Vegetacion", "Cap2_Matas_Pasto", $"Cap2_Mata_Pasto_0{i}")).ToArray();
            int k = 0;
            foreach (var t in decor.Where(t => IsDecor(t, "Arbol_Parque_"))) DressDecor(t, parqueTrees[k++ % 2], Fit.Height, DecorCollider.Tree);
            k = 0;
            foreach (var t in decor.Where(t => IsDecor(t, "Arbol_Colina_"))) DressDecor(t, P("Vegetacion", "Cap2_Arbol_Colina"), Fit.Height, DecorCollider.Trunk);
            foreach (var t in decor.Where(t => IsDecor(t, "Arbusto_Parque_"))) DressDecor(t, bushes[k++ % 3], Fit.Height, DecorCollider.Bush);
            k = 0;
            foreach (var t in decor.Where(t => IsDecor(t, "Roca_Decor_") || IsDecor(t, "Roca_Colina_"))) DressDecor(t, rocks[k++ % 3], Fit.Width, DecorCollider.Rock);
            k = 0;
            foreach (var t in decor.Where(t => IsDecor(t, "Mata_Pasto_"))) DressDecor(t, matas[k++ % 6], Fit.Height, DecorCollider.None);
            foreach (var t in decor.Where(t => IsDecor(t, "Farol_Parque_"))) DressDecor(t, P("Parque_2_1", "Cap2_Farol_Parque"), Fit.None, DecorCollider.Post);

            Save(scene);
        }

        [MenuItem("EcoDron/Capitulo 2/3. Vestir Nivel 2.2 (Arboleda)")]
        public static void DressLevel22()
        {
            var scene = EditorSceneManager.OpenScene(ScenesDir + "Level_2_2.unity", OpenSceneMode.Single);
            var inst = PrefabInstances(scene);
            foreach (var t in inst.Where(i => Src(i) == "LP_Arbol_Esbelto_A")) DressLP(t, P("Vegetacion", "Cap2_Arbol_Esbelto"), false);
            foreach (var t in inst.Where(i => Src(i) == "LP_Arbol_Frondoso_B")) DressLP(t, P("Vegetacion", "Cap2_Arbol_Roble"), false);
            foreach (var t in inst.Where(i => Src(i) == "LP_Arbol_Joven_C")) DressLP(t, P("Vegetacion", "Cap2_Arbol_Joven"), false);
            foreach (var t in inst.Where(i => Src(i) == "LP_Arbusto_Bosque")) DressLP(t, P("Arboleda_2_2", "Cap2_Arbusto_Bosque"), true);
            foreach (var t in inst.Where(i => Src(i) == "LP_Roca_Bosque")) DressLP(t, P("Arboleda_2_2", "Cap2_Roca_Bosque"), true);
            foreach (var t in inst.Where(i => Src(i) == "LP_Tronco_Caido")) DressLP(t, P("Arboleda_2_2", "Cap2_Tronco_Caido"), true);
            foreach (var t in inst.Where(i => Src(i) == "LP_Farol_Bosque"))
            {
                var v = DressLP(t, P("Arboleda_2_2", "Cap2_Farol_Bosque"), false);
                var luz = t.Find("Luz_Farol"); var marca = Find(v, "Luz_Farol");
                if (luz != null && marca != null) { luz.position = marca.position; PrefabUtility.RecordPrefabInstancePropertyModifications(luz); }
            }
            foreach (var t in inst.Where(i => Src(i) == "Prop_TachoParque")) DressBin(t);
            DressAllTrash(inst);
            ScatterFerns(scene, inst.Where(i => Src(i).StartsWith("LP_Arbol_")).ToList(), 18, 22);
            SwapTerrainLayers(scene, ("TL_S2_Grass", "Grass001"), ("TL_S2_DirtSlope", "Ground037"));
            Save(scene);
        }

        [MenuItem("EcoDron/Capitulo 2/4. Vestir Nivel 2.3 (Santuario)")]
        public static void DressLevel23()
        {
            var scene = EditorSceneManager.OpenScene(ScenesDir + "Level_2_3.unity", OpenSceneMode.Single);
            var inst = PrefabInstances(scene);
            var map = new Dictionary<string, (string g, string n, bool yaw)>
            {
                { "LP3_Arbol_Verde", ("Vegetacion", "Cap2_Arbol_Verde", false) },
                { "LP3_Arbol_Naranja", ("Vegetacion", "Cap2_Arbol_Otono", false) },
                { "LP3_Pino", ("Vegetacion", "Cap2_Pino", false) },
                { "LP3_Arco_Piedra_Musgo", ("Santuario_2_3", "Cap2_Arco_Piedra", true) },
                { "LP3_Muro_Esquina_L", ("Santuario_2_3", "Cap2_Muro_Esquina_L", true) },
                { "LP3_Muro_Ruina_Bajo", ("Santuario_2_3", "Cap2_Muro_Ruina_Bajo", true) },
                { "LP3_Columna_Rota", ("Santuario_2_3", "Cap2_Columna_Rota", false) },
                { "LP3_Tronco_Hueco", ("Santuario_2_3", "Cap2_Tronco_Hueco", true) },
                { "LP3_Puente_Cerca", ("Santuario_2_3", "Cap2_Cerca_Puente", true) },
                { "LP3_Cristal_Cian", ("Santuario_2_3", "Cap2_Cristal_Cian", false) },
                { "LP3_Cristal_Ambar", ("Santuario_2_3", "Cap2_Cristal_Ambar", false) },
                { "LP3_Cristal_Violeta", ("Santuario_2_3", "Cap2_Cristal_Violeta", false) },
                { "LP3_Roca_Musgo", ("Santuario_2_3", "Cap2_Roca_Musgo", false) },
                { "LP3_Campanas_Viento", ("Santuario_2_3", "Cap2_Campanas_Viento", true) },
            };
            foreach (var t in inst)
                if (map.TryGetValue(Src(t), out var m)) DressLP(t, P(m.g, m.n), m.yaw);
            var bushes = new[] { P("Vegetacion", "Cap2_Arbusto_A"), P("Vegetacion", "Cap2_Arbusto_B"), P("Vegetacion", "Cap2_Arbusto_C") };
            int k = 0;
            foreach (var t in inst.Where(i => Src(i) == "LP3_Arbusto")) DressLP(t, bushes[k++ % 3], true);
            foreach (var t in inst.Where(i => Src(i) == "Prop_TachoParque")) DressBin(t);
            DressAllTrash(inst);

            // Las campanas que balancea ParkWindGustController pasan a ser el pivote del modelo nuevo.
            foreach (var wind in Object.FindObjectsByType<ParkWindGustController>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(wind);
                var arr = so.FindProperty("swayChimeVisuals");
                for (int i = 0; i < arr.arraySize; i++)
                {
                    var el = arr.GetArrayElementAtIndex(i);
                    var old = el.objectReferenceValue as Transform;
                    if (old == null) continue;
                    var holder = old.GetComponentsInParent<Transform>(true).FirstOrDefault(p => Src(p) == "LP3_Campanas_Viento");
                    var v = holder != null ? holder.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith(VisualPrefix)) : null;
                    var piv = v != null ? Find(v, "Pivot_Campana") : null;
                    if (piv != null) el.objectReferenceValue = piv;
                }
                so.ApplyModifiedProperties();
            }

            var cam = Camera.main;
            if (cam != null)
            {
                var occ = cam.GetComponent<TreeCameraOcclusionFade>();
                if (occ == null) occ = cam.gameObject.AddComponent<TreeCameraOcclusionFade>();
                // copas anchas a los lados del pasillo de vista: sonda gruesa
                var so = new SerializedObject(occ);
                so.FindProperty("probeRadius").floatValue = 2.6f;
                so.ApplyModifiedProperties();
            }

            ScatterFerns(scene, inst.Where(i => Src(i).StartsWith("LP3_Arbol_") || Src(i) == "LP3_Pino").ToList(), 14, 23);
            SwapTerrainLayers(scene, ("TL_S2_Grass", "Grass001"), ("TL_S2_DirtSlope", "Ground077"));
            Save(scene);
        }

        [MenuItem("EcoDron/Capitulo 2/5. Vestir los tres niveles")]
        public static void DressAll()
        {
            Cap2ArtPipeline.PrepareAll();
            DressLevel21(); DressLevel22(); DressLevel23();
        }

        // ------------------------------------------------------------------
        // Instancias de prefab (LP_*, LP3_*): Visual_Placeholder → Visual_Cap2_*
        // ------------------------------------------------------------------
        private static Transform DressLP(Transform inst, GameObject prefab, bool autoYaw)
        {
            RemoveOldVisuals(inst);
            var ph = inst.Find("Visual_Placeholder");
            var old = ph != null ? ph.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
            float yaw = autoYaw ? AutoYaw(inst, old, prefab, Vector3.one) : 0f;
            var v = AddVisual(inst, prefab, Vector3.zero, yaw, Vector3.one);
            foreach (var c in v.GetComponentsInChildren<Collider>(true)) c.enabled = false; // el prefab ya trae los colliders del juego
            if (ph != null) ph.gameObject.SetActive(false);

            if (prefab.GetComponent<LODGroup>() != null) SetupCanopyFade(inst, v);
            return v;
        }

        /// <summary>
        /// Árbol: la copa se vuelve "solo sombra" cuando tapa al dron (TreeCameraOcclusionFade). El trigger se
        /// ajusta a la copa nueva, mucho más ancha que la esfera de la copa low-poly.
        /// </summary>
        private static void SetupCanopyFade(Transform inst, Transform v)
        {
            var copa = v.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Copa")).ToArray();
            var fade = inst.GetComponent<TreeCanopyFadeTarget>();
            if (fade == null) fade = inst.gameObject.AddComponent<TreeCanopyFadeTarget>();
            fade.SetCanopyRenderers(copa);
            PrefabUtility.RecordPrefabInstancePropertyModifications(fade);

            var lod0 = v.GetComponent<LODGroup>().GetLODs()[0].renderers.Where(r => r != null && r.name.StartsWith("Copa"));
            var cb = LocalBounds(inst, lod0.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null));
            var trig = inst.Find("Copa_CameraFadeTrigger");
            if (trig == null) { trig = new GameObject("Copa_CameraFadeTrigger").transform; trig.SetParent(inst, false); }
            var sph = trig.GetComponent<SphereCollider>();
            if (sph == null) sph = trig.gameObject.AddComponent<SphereCollider>();
            sph.isTrigger = true;
            trig.localPosition = Vector3.zero; trig.localRotation = Quaternion.identity; trig.localScale = Vector3.one;
            sph.center = cb.center;
            sph.radius = 0.40f * (cb.size.x + cb.size.z) * 0.5f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(sph);
            PrefabUtility.RecordPrefabInstancePropertyModifications(trig);
        }

        // ------------------------------------------------------------------
        // Juegos del parque (Prop_*, escalados 2–2,5 en la escena): modelo a tamaño final con escala inversa
        // ------------------------------------------------------------------
        private static Transform DressProp(Transform inst, GameObject prefab, bool keepOldColliders, params string[] meshColliders)
        {
            RemoveOldVisuals(inst);
            float g = Ground(inst.position);
            if (inst.position.y - g > 0.05f && inst.position.y - g < 2f) // algunos juegos estaban colgados sobre el césped
                inst.position = new Vector3(inst.position.x, g, inst.position.z);
            var oldMR = inst.GetComponentsInChildren<MeshRenderer>(true).ToArray();
            var old = oldMR.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null).ToArray();
            var s = Vector3.one / inst.lossyScale.x;
            float yaw = AutoYaw(inst, old, prefab, s);
            var v = AddVisual(inst, prefab, Vector3.zero, yaw, s);
            foreach (var r in oldMR) r.enabled = false;
            if (!keepOldColliders)
                foreach (var c in inst.GetComponentsInChildren<MeshCollider>(true).Where(c => !c.transform.IsChildOf(v))) c.enabled = false;
            foreach (var n in meshColliders)
            {
                var t = n == "*" ? v : Find(v, n);
                var mf = t != null ? t.GetComponent<MeshFilter>() : null;
                if (mf == null) { Debug.LogWarning($"[Cap2LevelDresser] {prefab.name} sin malla {n}"); continue; }
                var mc = t.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            return v;
        }

        /// <summary>Tacho: se conserva el collider y la zona de depósito; solo cambia la imagen.</summary>
        private static void DressBin(Transform inst)
        {
            var v = DressProp(inst, P("Parque_2_1", "Cap2_Tacho_Parque"), true);
            foreach (var c in v.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var zone = inst.GetComponentInChildren<TrashBinZone>(true);
            var ind = Find(v, "Bin_Indicator");
            if (zone != null && ind != null)
            {
                var so = new SerializedObject(zone);
                var p = so.FindProperty("indicatorRenderer");
                if (p.objectReferenceValue == null) { p.objectReferenceValue = ind.GetComponent<Renderer>(); so.ApplyModifiedProperties(); }
            }
        }

        // ------------------------------------------------------------------
        // Basura (Trash_*, compartida con el capítulo 3): visual de intemperie
        // ------------------------------------------------------------------
        private static void DressAllTrash(List<Transform> inst)
        {
            var map = new Dictionary<string, string>
            {
                { "Trash_Lata", "Cap2_Lata_Sucia" }, { "Trash_Botella", "Cap2_Botella_Sucia" },
                { "Trash_CajaCarton", "Cap2_Caja_Mojada" }, { "Trash_BolsaBasura", "Cap2_Bolsa_Rota" },
            };
            foreach (var t in inst)
            {
                if (!map.TryGetValue(Src(t), out var model)) continue;
                RemoveOldVisuals(t);
                var oldMR = t.GetComponentsInChildren<MeshRenderer>(true).ToArray();
                var b = WorldBounds(oldMR.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null));
                var v = AddVisual(t, P("Comun", model), t.InverseTransformPoint(b.center), 0f, Vector3.one / t.lossyScale.x);
                foreach (var c in v.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var r in oldMR) r.enabled = false;
                Settle(t, v);
            }
        }

        /// <summary>Baja la basura hasta la superficie que tiene debajo (venía colgada 0,3–0,5 m en el 2.2 y el 2.3).</summary>
        private static void Settle(Transform holder, Transform visual)
        {
            Physics.SyncTransforms();
            var vb = WorldBounds(visual.GetComponentsInChildren<MeshFilter>(true));
            var own = holder.GetComponentsInChildren<Collider>(true);
            var state = own.Select(c => c.enabled).ToArray();
            foreach (var c in own) c.enabled = false;
            try
            {
                var hits = Physics.RaycastAll(new Vector3(vb.center.x, vb.min.y + 0.3f, vb.center.z), Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
                if (hits.Length == 0) return;
                float top = hits.Max(h => h.point.y);
                float gap = vb.min.y - top;
                if (gap > 0.005f && gap < 0.8f) holder.position -= new Vector3(0f, gap - 0.002f, 0f);
            }
            finally { for (int i = 0; i < own.Length; i++) own[i].enabled = state[i]; }
        }

        // ------------------------------------------------------------------
        // Decoración suelta del 2.1 (primitivos): se rehace el objeto con el modelo nuevo
        // ------------------------------------------------------------------
        private enum Fit { None, Height, Width }
        private enum DecorCollider { None, Tree, Trunk, Bush, Rock, Post }

        private static bool IsDecor(Transform t, string prefix) =>
            t != null && t.name.StartsWith(prefix) && t.parent != null && !t.parent.name.StartsWith(prefix) && !PrefabUtility.IsPartOfPrefabInstance(t);

        private static void DressDecor(Transform t, GameObject prefab, Fit fit, DecorCollider col)
        {
            var oldMF = t.GetComponentsInChildren<MeshFilter>(true).Where(f => !f.transform.GetComponentsInParent<Transform>(true).Any(p => p.name.StartsWith(VisualPrefix))).ToArray();
            Bounds ob = oldMF.Length > 0 ? WorldBounds(oldMF) : new Bounds(t.position, Vector3.zero);
            const string Medida = "_Cap2_Medida_Original";
            var medida = t.Find(Medida);
            foreach (var c in t.Cast<Transform>().Where(c => c.name.StartsWith(VisualPrefix)).ToList()) Object.DestroyImmediate(c.gameObject);
            if (medida == null)
            {   // primera vez: se borra el primitivo y se guarda su medida en un hijo vacío
                foreach (var c in t.Cast<Transform>().ToList()) Object.DestroyImmediate(c.gameObject);
                foreach (var c in t.GetComponents<Component>().Where(c => !(c is Transform)).OrderBy(c => c is MeshFilter ? 1 : 0).ToList()) Object.DestroyImmediate(c);
                var e = t.eulerAngles;
                t.rotation = Quaternion.Euler(0f, e.y, 0f);
                t.localScale = Vector3.one;
                medida = new GameObject(Medida).transform;
                medida.SetParent(t, false);
                medida.localScale = ob.size;
                medida.gameObject.SetActive(false);
            }
            Vector3 want = medida.localScale;
            float gr = col == DecorCollider.Tree || col == DecorCollider.Trunk ? 0.9f : col == DecorCollider.Rock ? 0.3f * Mathf.Max(want.x, want.z) : 0.35f;
            t.position = new Vector3(t.position.x, GroundMin(t.position, gr), t.position.z);

            var pb = PrefabBounds(prefab);
            float s = 1f;
            if (fit == Fit.Height && pb.size.y > 0.01f) s = want.y / pb.size.y;
            if (fit == Fit.Width) s = Mathf.Max(want.x, want.z) / Mathf.Max(pb.size.x, pb.size.z);
            s = Mathf.Clamp(s, 0.55f, 1.8f);
            var v = AddVisual(t, prefab, Vector3.zero, 0f, Vector3.one * s);
            foreach (var c in v.GetComponentsInChildren<Collider>(true)) c.enabled = false;

            foreach (var c in t.GetComponents<Collider>()) Object.DestroyImmediate(c);
            switch (col)
            {
                case DecorCollider.Tree:
                case DecorCollider.Trunk:
                {
                    var cap = t.gameObject.AddComponent<CapsuleCollider>();
                    cap.radius = 0.36f * s; cap.height = 4.2f * s; cap.center = new Vector3(0f, 2.1f * s, 0f);
                    if (col == DecorCollider.Tree)
                    {
                        var copa = v.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Copa")).ToArray();
                        var cb = LocalBounds(t, copa.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null));
                        var sph = t.gameObject.AddComponent<SphereCollider>();
                        sph.center = cb.center; sph.radius = 0.32f * Mathf.Min(cb.size.x, cb.size.z);
                    }
                    break;
                }
                case DecorCollider.Bush:
                {
                    var bb = LocalBounds(t, v.GetComponentsInChildren<MeshFilter>(true));
                    var sph = t.gameObject.AddComponent<SphereCollider>();
                    sph.center = new Vector3(bb.center.x, bb.size.y * 0.42f, bb.center.z); sph.radius = 0.36f * Mathf.Min(bb.size.x, bb.size.z);
                    break;
                }
                case DecorCollider.Rock:
                    foreach (var mf in v.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mc = mf.GetComponent<MeshCollider>();
                        if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh; mc.convex = true; mc.enabled = true;
                    }
                    break;
                case DecorCollider.Post:
                {
                    var cap = t.gameObject.AddComponent<CapsuleCollider>();
                    cap.radius = 0.18f; cap.height = 3.4f; cap.center = new Vector3(0f, 1.7f, 0f);
                    break;
                }
            }
        }

        private static void ScatterFerns(UnityEngine.SceneManagement.Scene scene, List<Transform> trees, int count, int seed)
        {
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[Cap2_Helechos]");
            if (old != null) Object.DestroyImmediate(old);
            if (trees.Count == 0) return;
            var root = new GameObject("[Cap2_Helechos]");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var ferns = Enumerable.Range(1, 3).Select(i => Part("Vegetacion", "Cap2_Helechos", $"Cap2_Helecho_0{i}")).ToArray();
            var rnd = new System.Random(seed);
            var picks = trees.OrderBy(_ => rnd.Next()).Take(count).ToList();
            for (int i = 0; i < picks.Count; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 1.2f + (float)rnd.NextDouble() * 0.9f;
                var p = picks[i].position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                p.y = Ground(p) - 0.03f;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(ferns[i % 3], root.transform);
                go.transform.position = p;
                go.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                go.transform.localScale = Vector3.one * (0.9f + (float)rnd.NextDouble() * 0.6f);
            }
        }

        private static void SwapTerrainLayers(UnityEngine.SceneManagement.Scene scene, params (string layer, string id)[] swaps)
        {
            const string layerDir = "Assets/_Project/Textures/Scenario_02/TerrainLayers_Cap2";
            Directory.CreateDirectory(layerDir);
            foreach (var terrain in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>(true)))
            {
                var layers = terrain.terrainData.terrainLayers;
                bool changed = false;
                for (int i = 0; i < layers.Length; i++)
                {
                    var sw = swaps.FirstOrDefault(x => layers[i] != null && layers[i].name == x.layer);
                    if (sw.id == null) continue;
                    string path = $"{layerDir}/TL_Cap2_{sw.id}.terrainlayer";
                    var tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                    if (tl == null) { tl = new TerrainLayer(); AssetDatabase.CreateAsset(tl, path); }
                    string d = $"{Cap2ArtPipeline.TileRoot}/{sw.id}/{sw.id}_1K-PNG_";
                    tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(d + "Color.png");
                    tl.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(d + "NormalGL.png");
                    tl.maskMapTexture = null;
                    tl.tileSize = layers[i].tileSize;
                    tl.smoothness = 0.08f; tl.metallic = 0f; tl.normalScale = 1f;
                    EditorUtility.SetDirty(tl);
                    layers[i] = tl; changed = true;
                }
                if (changed) { terrain.terrainData.terrainLayers = layers; EditorUtility.SetDirty(terrain.terrainData); }
            }
        }

        // ------------------------------------------------------------------
        // Utilidades
        // ------------------------------------------------------------------
        private static List<Transform> PrefabInstances(UnityEngine.SceneManagement.Scene scene) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && !t.name.StartsWith(VisualPrefix) && Src(t) != null && !Src(t).StartsWith("Cap2_"))
                .ToList();

        internal static string Src(Transform t)
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) return "";
            var s = PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject);
            return s != null ? s.name : "";
        }

        private static void RemoveOldVisuals(Transform holder)
        {
            foreach (var c in holder.Cast<Transform>().Where(c => c.name.StartsWith(VisualPrefix)).ToList())
                Object.DestroyImmediate(c.gameObject);
        }

        private static Transform AddVisual(Transform holder, GameObject prefab, Vector3 localPos, float yaw, Vector3 localScale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            go.name = VisualPrefix + prefab.name.Substring("Cap2_".Length);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = localScale;
            return go.transform;
        }

        internal static Transform Find(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static float Ground(Vector3 p)
        {
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude))
            {
                var tp = t.transform.position; var sz = t.terrainData.size;
                if (p.x >= tp.x && p.x <= tp.x + sz.x && p.z >= tp.z && p.z <= tp.z + sz.z)
                    return tp.y + t.SampleHeight(p);
            }
            return p.y;
        }

        /// <summary>Altura mínima del terreno en un círculo: en laderas, el tronco no queda colgando.</summary>
        private static float GroundMin(Vector3 p, float r)
        {
            float m = Ground(p);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                m = Mathf.Min(m, Ground(p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)));
            }
            return m;
        }

        internal static Bounds WorldBounds(IEnumerable<MeshFilter> mfs)
        {
            bool has = false; var b = new Bounds();
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                foreach (var c in Corners(mf.sharedMesh.bounds))
                {
                    var w = mf.transform.TransformPoint(c);
                    if (!has) { b = new Bounds(w, Vector3.zero); has = true; } else b.Encapsulate(w);
                }
            }
            return b;
        }

        internal static Bounds LocalBounds(Transform space, IEnumerable<MeshFilter> mfs)
        {
            bool has = false; var b = new Bounds();
            foreach (var mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                foreach (var c in Corners(mf.sharedMesh.bounds))
                {
                    var l = space.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!has) { b = new Bounds(l, Vector3.zero); has = true; } else b.Encapsulate(l);
                }
            }
            return b;
        }

        internal static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        internal static Bounds PrefabBounds(GameObject prefab)
        {
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var lod = tmp.GetComponent<LODGroup>();
                IEnumerable<MeshFilter> mfs = tmp.GetComponentsInChildren<MeshFilter>(true);
                if (lod != null && lod.GetLODs().Length > 0)
                    mfs = lod.GetLODs()[0].renderers.Where(r => r != null).Select(r => r.GetComponent<MeshFilter>());
                return LocalBounds(tmp.transform, mfs.Where(f => f != null && !f.name.StartsWith("COL_")));
            }
            finally { Object.DestroyImmediate(tmp); }
        }

        /// <summary>
        /// Elige el giro (0/90/180/270) del modelo nuevo que mejor coincide con la planta del visual viejo:
        /// solape de la huella XZ + dirección de la parte alta (respaldo de banca, torre del resbalín...).
        /// </summary>
        internal static float AutoYaw(Transform holder, MeshFilter[] old, GameObject prefab, Vector3 scale)
        {
            if (old.Length == 0) return 0f;
            var ob = LocalBounds(holder, old);
            var oDir = HighDir(holder, old, ob);
            float best = 0f, bestScore = float.MinValue;
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                var v = AddVisual(holder, prefab, Vector3.zero, yaw, scale);
                try
                {
                    var mfs = v.GetComponentsInChildren<MeshFilter>(true).Where(f => !f.name.StartsWith("COL_")).ToArray();
                    var nb = LocalBounds(holder, mfs);
                    float score = IoU(ob, nb);
                    var nDir = HighDir(holder, mfs, nb);
                    if (oDir.sqrMagnitude > 1e-4f && nDir.sqrMagnitude > 1e-4f) score += 0.6f * Vector2.Dot(oDir.normalized, nDir.normalized);
                    if (score > bestScore + 1e-3f) { bestScore = score; best = yaw; }
                }
                finally { Object.DestroyImmediate(v.gameObject); }
            }
            return best;
        }

        private static float IoU(Bounds a, Bounds b)
        {
            float ix = Mathf.Max(0f, Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x));
            float iz = Mathf.Max(0f, Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z));
            float inter = ix * iz, uni = a.size.x * a.size.z + b.size.x * b.size.z - inter;
            return uni > 1e-5f ? inter / uni : 0f;
        }

        private static Vector2 HighDir(Transform space, IEnumerable<MeshFilter> mfs, Bounds b)
        {
            float cut = b.min.y + b.size.y * 0.6f;
            Vector2 hi = Vector2.zero; int n = 0;
            foreach (var mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Vector3[] verts;
                try { verts = mf.sharedMesh.vertices; } catch { continue; }
                var m = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i += 3)
                {
                    var l = m.MultiplyPoint3x4(verts[i]);
                    if (l.y > cut) { hi += new Vector2(l.x, l.z); n++; }
                }
            }
            if (n == 0) return Vector2.zero;
            var d = hi / n - new Vector2(b.center.x, b.center.z);
            float diag = new Vector2(b.size.x, b.size.z).magnitude;
            return d.magnitude > 0.08f * diag ? d : Vector2.zero;
        }

        private static void Save(UnityEngine.SceneManagement.Scene scene)
        {
            Debug.Log($"[Cap2LevelDresser] Colisiones: {CollisionFitter.FitScene(scene)}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cap2LevelDresser] {scene.name} vestido.");
        }
    }
}
