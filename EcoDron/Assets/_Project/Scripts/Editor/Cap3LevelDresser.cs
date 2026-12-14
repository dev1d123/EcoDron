using System.Collections.Generic;
using System.Linq;
using EcoDron.Gameplay;
using EcoDron.Gameplay.Scenario02;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UScene = UnityEngine.SceneManagement.Scene;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Viste los niveles 3.1, 3.2 y 3.3 con los modelos Cap3_*.
    /// Igual que en el capítulo 2, no toca los prefabs compartidos (LP_*, LP3_*, Trash_*): cada instancia recibe
    /// un hijo Visual_Cap3_* y se apaga su visual anterior. Colliders y scripts del juego no cambian.
    /// Los árboles actuales están estirados (escala Y hasta 4,6): la especie se elige por la altura real de cada
    /// instancia y el modelo se escala de forma uniforme. Re-ejecutable.
    /// </summary>
    public static class Cap3LevelDresser
    {
        private const string ScenesDir = "Assets/_Project/Scenes/Scenarios/Scenario_03_Rio/";
        private const string VisualPrefix = "Visual_Cap3_";
        private const string ScatterRoot = "[Cap3_Vegetacion_Orilla]";
        public const string PrefabRoot = "Assets/_Project/Prefabs/Scenario_03/Cap3";

        private static bool _rebuild;
        private static readonly HashSet<string> Built = new HashSet<string>();
        private static readonly Dictionary<GameObject, Bounds> BoundsCache = new Dictionary<GameObject, Bounds>();

        private static GameObject P(string group, string name)
        {
            bool rb = _rebuild && Built.Add(group + "/" + name);
            return Cap2PrefabFactory.Build(Cap3ArtPipeline.ModelsRoot, PrefabRoot, group, name, rb);
        }

        private static GameObject Part(string group, string pack, string part)
        {
            bool rb = _rebuild && Built.Add(group + "/" + part);
            return Cap2PrefabFactory.BuildPart(Cap3ArtPipeline.ModelsRoot, PrefabRoot, group, pack, part, rb);
        }

        // ------------------------------------------------------------------
        // Menús
        // ------------------------------------------------------------------
        [MenuItem("EcoDron/Capitulo 3/2. Vestir Nivel 3.1 (Ribera)")]
        public static void DressLevel31() => DressLevel("3_1");

        [MenuItem("EcoDron/Capitulo 3/3. Vestir Nivel 3.2 (Muyuna)")]
        public static void DressLevel32() => DressLevel("3_2");

        [MenuItem("EcoDron/Capitulo 3/4. Vestir Nivel 3.3 (Cocha)")]
        public static void DressLevel33() => DressLevel("3_3");

        [MenuItem("EcoDron/Capitulo 3/5. Vestir los tres niveles")]
        public static void DressAll()
        {
            Cap3ArtPipeline.PrepareAll();
            _rebuild = true; Built.Clear(); BoundsCache.Clear();
            try { DressLevel("3_1"); DressLevel("3_2"); DressLevel("3_3"); }
            finally { _rebuild = false; }
        }

        private static void DressLevel(string lv)
        {
            var scene = EditorSceneManager.OpenScene($"{ScenesDir}Level_{lv}.unity", OpenSceneMode.Single);
            ClearPrevious(scene);
            var inst = PrefabInstances(scene);

            DressTrees(inst);
            DressRocks(inst, lv);
            DressUnderstory(inst);
            DressLogs(inst);
            DressBoughs(inst);
            DressBins(scene, lv);
            DressTrash(scene);
            DressTangles(scene);
            SwapSurfaces(scene, lv);
            if (lv == "3_1") SetupRuntimePrefabs31(scene);
            ScatterShore(scene, lv);
            SetupCameraFade();
            Debug.Log($"[Cap3LevelDresser] Colisiones: {CollisionFitter.FitScene(scene)}");
            Save(scene);
        }

        // ------------------------------------------------------------------
        // Árboles: especie por altura real, escala uniforme
        // ------------------------------------------------------------------
        private static readonly Dictionary<string, float> BaseHeight = new Dictionary<string, float>
        {
            { "LP3_Arbol_Verde", 9.91f }, { "LP_Arbol_Esbelto_A", 11.17f }, { "LP_Arbol_Frondoso_B", 10.58f },
        };

        private static void DressTrees(List<Transform> inst)
        {
            foreach (var t in inst)
            {
                string src = Cap2LevelDresser.Src(t);
                if (!BaseHeight.TryGetValue(src, out float baseH)) continue;
                var ls = t.lossyScale;
                float h = baseH * ls.y;
                float sxz = (Mathf.Abs(ls.x) + Mathf.Abs(ls.z)) * 0.5f;
                float slender = ls.y / Mathf.Max(0.01f, sxz);
                bool ab = Hash(t.position) % 2 == 0;
                string model;
                if (src == "LP_Arbol_Frondoso_B") model = "Cap3_Lupuna";
                else if (h <= 17f) model = ab ? "Cap3_Renaco_A" : "Cap3_Renaco_B";
                else if (h > 34f) model = slender >= 1.6f ? "Cap3_Capirona" : "Cap3_Lupuna";
                else if (slender >= 1.8f && h >= 24f) model = "Cap3_Capirona";
                else if (src == "LP_Arbol_Esbelto_A") model = ab ? "Cap3_Cetico_A" : "Cap3_Cetico_B";
                else model = ab ? "Cap3_Arbol_Selva_A" : "Cap3_Arbol_Selva_B";

                var prefab = P("Vegetacion", model);
                float s = h / ModelBounds(prefab).size.y;
                var v = AddVisual(t, prefab, Vector3.zero, 0f, Div(Vector3.one * s, ls));
                Disable(v.GetComponentsInChildren<Collider>(true));
                HidePlaceholder(t);
                SetupCanopyFade(t, v);
            }
        }

        /// <summary>
        /// La copa se vuelve "solo sombra" cuando tapa al dron. El trigger compensa la escala no uniforme de la
        /// instancia para que la esfera tenga el tamaño de la copa nueva en el mundo.
        /// </summary>
        private static void SetupCanopyFade(Transform inst, Transform v)
        {
            var copa = v.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Copa")).ToArray();
            if (copa.Length == 0) return;
            var fade = inst.GetComponent<TreeCanopyFadeTarget>();
            if (fade == null) fade = inst.gameObject.AddComponent<TreeCanopyFadeTarget>();
            fade.SetCanopyRenderers(copa);
            if (PrefabUtility.IsPartOfPrefabInstance(inst)) PrefabUtility.RecordPrefabInstancePropertyModifications(fade);

            var lod = v.GetComponent<LODGroup>();
            var lod0 = lod != null ? lod.GetLODs()[0].renderers.Where(r => r != null && r.name.StartsWith("Copa")) : copa;
            var wb = Cap2LevelDresser.WorldBounds(lod0.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null));
            var trig = inst.Find("Copa_CameraFadeTrigger");
            if (trig == null) { trig = new GameObject("Copa_CameraFadeTrigger").transform; trig.SetParent(inst, false); }
            var sph = trig.GetComponent<SphereCollider>();
            if (sph == null) sph = trig.gameObject.AddComponent<SphereCollider>();
            sph.isTrigger = true;
            trig.localRotation = Quaternion.identity;
            trig.localScale = Div(Vector3.one, inst.lossyScale);
            trig.position = wb.center;
            sph.center = Vector3.zero;
            sph.radius = 0.40f * (wb.size.x + wb.size.z) * 0.5f;
        }

        // ------------------------------------------------------------------
        // Rocas y sotobosque
        // ------------------------------------------------------------------
        private static void DressRocks(List<Transform> inst, string lv)
        {
            var abc = new[] { P("Comun", "Cap3_Roca_Ribera_A"), P("Comun", "Cap3_Roca_Ribera_B"), P("Comun", "Cap3_Roca_Ribera_C") };
            var d = P("Comun", "Cap3_Roca_Ribera_D");
            foreach (var t in inst.Where(i => Cap2LevelDresser.Src(i) == "LP3_Roca_Musgo"))
            {
                int h = Hash(t.position);
                bool cachuela = lv == "3_3" && t.parent != null && t.parent.name.Contains("Cachuela");
                var prefab = cachuela ? d : abc[h % 3];
                float k = 2.58f / Mathf.Max(ModelBounds(prefab).size.x, ModelBounds(prefab).size.z);
                DressUniform(t, prefab, k, h);
            }
        }

        private static void DressUnderstory(List<Transform> inst)
        {
            var bushes = new[] { P("Comun", "Cap3_Sotobosque_A"), P("Comun", "Cap3_Sotobosque_B"), P("Comun", "Cap3_Sotobosque_C") };
            foreach (var t in inst.Where(i => Cap2LevelDresser.Src(i) == "LP3_Arbusto"))
            {
                int h = Hash(t.position);
                var prefab = bushes[h % 3];
                float k = 2.0f / Mathf.Max(ModelBounds(prefab).size.x, ModelBounds(prefab).size.z);
                DressUniform(t, prefab, k, h);
            }
        }

        /// <summary>Instancia de escala uniforme: modelo a medida con giro aleatorio (no deforma).</summary>
        private static void DressUniform(Transform t, GameObject prefab, float k, int h)
        {
            var ls = t.lossyScale;
            bool uniform = Mathf.Abs(ls.x - ls.y) < 0.03f * ls.x && Mathf.Abs(ls.x - ls.z) < 0.03f * ls.x;
            float yaw = uniform ? (h % 360) : 0f;
            var v = AddVisual(t, prefab, Vector3.zero, yaw, uniform ? Vector3.one * k : Div(Vector3.one * k * ls.x, ls));
            Disable(v.GetComponentsInChildren<Collider>(true));
            HidePlaceholder(t);
        }

        // ------------------------------------------------------------------
        // Troncos: de ribera (3.2), palizada gigante (3.3) y plantilla del tronco flotante (3.3)
        // ------------------------------------------------------------------
        private static void DressLogs(List<Transform> inst)
        {
            foreach (var t in inst.Where(i => Cap2LevelDresser.Src(i) == "LP_Tronco_Caido"))
            {
                var ph = t.Find("Visual_Placeholder");
                var oldMF = ph != null ? ph.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
                if (t.parent != null && t.parent.name == "La_Gran_Palizada")
                {
                    var ls = t.lossyScale;
                    bool largo = ls.x > 6f;
                    var prefab = P("Cocha_3_3", largo ? "Cap3_Tronco_Gigante_Largo" : "Cap3_Tronco_Gigante_Corto");
                    var ob = Cap2LevelDresser.LocalBounds(t, oldMF);
                    float lenWorld = 3.70f * ls.x;
                    float sLen = lenWorld / ModelBounds(prefab).size.x;
                    float cross = ls.y * 0.88f / 1.05f;
                    var v = AddVisual(t, prefab, new Vector3(ob.center.x, ob.min.y, ob.center.z), Hash(t.position) % 2 == 0 ? 0f : 180f,
                        new Vector3(sLen / ls.x, cross / ls.y, cross / ls.z));
                    Disable(v.GetComponentsInChildren<Collider>(true));
                    HidePlaceholder(t);
                }
                else if ((t.name == "Plantilla_Tronco_Flotante" || (t.parent != null && t.parent.name == "Plantilla_Tronco_Flotante")) && ph != null)
                {
                    // Level33CochaFlow clona esta plantilla y baja su Visual_Placeholder: el modelo va dentro.
                    ph.gameObject.SetActive(true);
                    DressFloatingLog(ph);
                }
                else
                {
                    var v = AddVisual(t, P("Muyuna_3_2", "Cap3_Tronco_Ribera"), Vector3.zero, Hash(t.position) % 2 == 0 ? 0f : 180f, Vector3.one);
                    Disable(v.GetComponentsInChildren<Collider>(true));
                    HidePlaceholder(t);
                }
            }
        }

        private static void DressFloatingLog(Transform placeholder)
        {
            foreach (var c in placeholder.Cast<Transform>().Where(c => c.name.StartsWith(VisualPrefix)).ToList()) Object.DestroyImmediate(c.gameObject);
            var oldMR = placeholder.GetComponentsInChildren<MeshRenderer>(true);
            var ob = Cap2LevelDresser.LocalBounds(placeholder, oldMR.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null));
            var v = AddVisual(placeholder, P("Ribera_3_1", "Cap3_Tronco_Flotante"), new Vector3(ob.center.x, ob.min.y + 0.08f, ob.center.z), 0f, Vector3.one);
            Disable(v.GetComponentsInChildren<Collider>(true));
            foreach (var r in oldMR) r.enabled = false;
        }

        // ------------------------------------------------------------------
        // Ramas bajas de la orilla (PF_Muyuna_LowBough): cuelgan 1 m en el prefab, escaladas en Y en la escena
        // ------------------------------------------------------------------
        private static void DressBoughs(List<Transform> inst)
        {
            var ramas = new[] { P("Muyuna_3_2", "Cap3_Rama_Baja_A"), P("Muyuna_3_2", "Cap3_Rama_Baja_B") };
            foreach (var t in inst.Where(i => Cap2LevelDresser.Src(i) == "PF_Muyuna_LowBough"))
            {
                var ls = t.lossyScale;
                var prefab = ramas[Hash(t.position) % 2];
                float len = ModelBounds(prefab).size.y;
                var v = AddVisual(t, prefab, Vector3.zero, 0f, new Vector3(1f / ls.x, 1f / len, 1f / ls.z));
                Disable(v.GetComponentsInChildren<Collider>(true));
                HidePlaceholder(t);
            }
        }

        // ------------------------------------------------------------------
        // Puntos de acopio: estación ribereña en 3.1 y 3.2, tacho del parque en 3.3
        // ------------------------------------------------------------------
        private static void DressBins(UScene scene, string lv)
        {
            foreach (var zone in Object.FindObjectsByType<TrashBinZone>(FindObjectsInactive.Include))
            {
                if (zone.gameObject.scene != scene) continue;
                var root = zone.transform.parent;
                if (root == null) continue;
                var ph = root.Find("Visual_Placeholder");
                Transform v;
                if (lv == "3_3" && ph != null)
                {
                    var oldMR = ph.GetComponentsInChildren<MeshRenderer>(true).Where(r => !IsOurs(r.transform)).ToArray();
                    var oldMF = oldMR.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null).ToArray();
                    var tacho = Cap2PrefabFactory.Get("Parque_2_1", "Cap2_Tacho_Parque");
                    float yaw = Cap2LevelDresser.AutoYaw(ph, oldMF, tacho, Vector3.one);
                    v = AddVisual(ph, tacho, Vector3.zero, yaw, Vector3.one);
                    foreach (var r in oldMR) r.enabled = false;
                }
                else
                {
                    var oldMR = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => !IsOurs(r.transform)).ToArray();
                    v = AddVisual(root, P("Comun", "Cap3_Estacion_Acopio"), Vector3.zero, 0f, Vector3.one);
                    foreach (var r in oldMR) r.enabled = false;
                }
                Disable(v.GetComponentsInChildren<Collider>(true));
                var ind = Cap2LevelDresser.Find(v, "Bin_Indicator");
                if (ind == null) continue;
                var so = new SerializedObject(zone);
                var p = so.FindProperty("indicatorRenderer");
                var cur = p.objectReferenceValue as Renderer;
                if (cur == null || !cur.enabled) { p.objectReferenceValue = ind.GetComponent<Renderer>(); so.ApplyModifiedProperties(); }
            }
        }

        // ------------------------------------------------------------------
        // Basura: los cuerpos Lata/Botella/Caja/Bolsa (prefabs Trash_* y basuras sueltas del 3.2) → modelos sucios
        // del capítulo 2, al tamaño de cada cuerpo (en el 3.2 están agrandados a propósito)
        // ------------------------------------------------------------------
        private static readonly Dictionary<string, string> TrashModels = new Dictionary<string, string>
        {
            { "Lata_Cuerpo", "Cap2_Lata_Sucia" }, { "Botella_Cuerpo", "Cap2_Botella_Sucia" },
            { "CajaCarton_Cuerpo", "Cap2_Caja_Mojada" }, { "BolsaBasura_Cuerpo", "Cap2_Bolsa_Rota" },
        };

        private static void DressTrash(UScene scene)
        {
            var bodies = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true))
                .Where(f => f.sharedMesh != null && TrashModels.ContainsKey(f.sharedMesh.name) && !IsOurs(f.transform)).ToList();
            foreach (var f in bodies) DressTrashBody(f);
        }

        private static Transform DressTrashBody(MeshFilter f)
        {
            var prefab = Cap2PrefabFactory.Get("Comun", TrashModels[f.sharedMesh.name]);
            var parent = f.transform.parent != null ? f.transform.parent : f.transform;
            var wb = Cap2LevelDresser.WorldBounds(new[] { f });
            var pb = ModelBounds(prefab);
            float s = wb.size.y / Mathf.Max(0.01f, pb.size.y);
            var v = AddVisual(parent, prefab, Vector3.zero, 0f, Vector3.one * (s / parent.lossyScale.x));
            v.rotation = parent.rotation;
            v.position = wb.center - v.rotation * (pb.center * s);
            Disable(v.GetComponentsInChildren<Collider>(true));
            var r = f.GetComponent<MeshRenderer>();
            if (r != null) r.enabled = false;
            return v;
        }

        /// <summary>Anillo de lianas y red alrededor de la basura enredada; se apaga con las lianas al liberarla.</summary>
        private static void DressTangles(UScene scene)
        {
            var enredo = P("Muyuna_3_2", "Cap3_Enredo_Rama");
            var eb = ModelBounds(enredo);
            foreach (var g in Object.FindObjectsByType<EcoDron.Interaction.EntangledGrabbable>(FindObjectsInactive.Include))
            {
                if (g.gameObject.scene != scene) continue;
                var so = new SerializedObject(g);
                var vineProp = so.FindProperty("vineVisualRoot");
                var vine = vineProp.objectReferenceValue as GameObject;
                if (vine == null)
                {
                    // Sin lianas propias (3.3): se crea la raíz para que el enredo desaparezca al liberar la basura.
                    var vt = g.transform.Find("Cap3_Enredo_Visual");
                    vine = vt != null ? vt.gameObject : new GameObject("Cap3_Enredo_Visual");
                    vine.transform.SetParent(g.transform, false);
                    vineProp.objectReferenceValue = vine;
                    so.ApplyModifiedProperties();
                }
                var body = g.GetComponentsInChildren<MeshFilter>(true).Where(f => IsOurs(f.transform)).ToArray();
                if (body.Length == 0) continue;
                var bb = Cap2LevelDresser.WorldBounds(body);
                float s = 1.15f * Mathf.Max(bb.size.x, bb.size.z) / Mathf.Max(eb.size.x, eb.size.z);
                var v = AddVisual(vine.transform, enredo, Vector3.zero, Hash(g.transform.position) % 360, Vector3.one * (s / vine.transform.lossyScale.x));
                v.position = new Vector3(bb.center.x, bb.center.y - 0.5f * eb.size.y * s, bb.center.z);
                Disable(v.GetComponentsInChildren<Collider>(true));
            }
        }

        // ------------------------------------------------------------------
        // 3.1: lo que el río genera en juego (troncos y basura) sale de prefabs → variantes vestidas
        // ------------------------------------------------------------------
        private static void SetupRuntimePrefabs31(UScene scene)
        {
            var flow = Object.FindObjectsByType<Level31RiverFlow>(FindObjectsInactive.Include).FirstOrDefault(f => f.gameObject.scene == scene);
            if (flow == null) return;
            const string dir = PrefabRoot + "/Logica";
            System.IO.Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            var so = new SerializedObject(flow);

            var log = so.FindProperty("logPrefab");
            var baseLog = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Objects/Scenery_2_LowPoly/LP_Tronco_Caido.prefab");
            if (baseLog != null)
            {
                var tmp = (GameObject)PrefabUtility.InstantiatePrefab(baseLog);
                try
                {
                    var ph = tmp.transform.Find("Visual_Placeholder");
                    if (ph != null) DressFloatingLog(ph);
                    log.objectReferenceValue = PrefabUtility.SaveAsPrefabAsset(tmp, $"{dir}/PF_Cap3_Tronco_Flotante.prefab");
                }
                finally { Object.DestroyImmediate(tmp); }
            }

            var waste = so.FindProperty("waste");
            for (int i = 0; i < waste.arraySize; i++)
            {
                var el = waste.GetArrayElementAtIndex(i);
                var cur = el.objectReferenceValue as GameObject;
                if (cur == null) continue;
                var basePrefab = cur.name.EndsWith("_Rio") ? PrefabUtility.GetCorrespondingObjectFromSource(cur) : cur;
                if (basePrefab == null) basePrefab = cur;
                var tmp = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
                try
                {
                    foreach (var f in tmp.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && TrashModels.ContainsKey(f.sharedMesh.name)).ToList())
                        DressTrashBody(f);
                    el.objectReferenceValue = PrefabUtility.SaveAsPrefabAsset(tmp, $"{dir}/{basePrefab.name}_Rio.prefab");
                }
                finally { Object.DestroyImmediate(tmp); }
            }
            so.ApplyModifiedProperties();
        }

        // ------------------------------------------------------------------
        // Superficies: orillas, lecho y palizada con texturas nuevas (EnvPBR en proyección de mundo)
        // ------------------------------------------------------------------
        private static void SwapSurfaces(UScene scene, string lv)
        {
            var byMaterial = new Dictionary<string, string>();
            if (lv == "3_1") { byMaterial["Ribera"] = "Rio_Ribera"; byMaterial["Arcilla_Ocre"] = "Rio_Arcilla"; byMaterial["Arena"] = "Rio_Arena"; byMaterial["Lecho"] = "Rio_Lecho"; }
            if (lv == "3_2") { byMaterial["Mat_Muyuna_BankSilt"] = "Muyuna_Orilla"; }
            if (lv == "3_3")
            {
                byMaterial["Riverbank_Wet_Mat"] = "Cocha_Talud"; byMaterial["Cocha_Arcilla_Escena"] = "Cocha_Lecho";
                byMaterial["M_River_Grass"] = "Cocha_Isla"; byMaterial["EnvWetProps_Mat"] = "Cocha_Palizada"; byMaterial["L33_Moss_Mat"] = "Cocha_Musgo";
            }
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (IsOurs(r.transform)) continue;
                string key = null;
                if (lv == "3_2" && r.transform.parent != null)
                {
                    string pn = r.transform.parent.name;
                    if (pn == "Horizon_Ground_Backdrop") key = "Muyuna_Horizonte";
                    else if (pn == "Poza_Terrain_Base") key = "Muyuna_Fondo";
                    else if (pn.StartsWith("Promontorio_Sumergido") || r.GetComponentInParent<Transform>().name.StartsWith("Promontorio_Sumergido")) key = "Muyuna_Orilla";
                }
                var m = r.sharedMaterial;
                if (key == null && m != null && byMaterial.TryGetValue(m.name, out var k)) key = k;
                if (key == null) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(Cap3ArtPipeline.SurfacePath(key));
                if (mat == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                if (PrefabUtility.IsPartOfPrefabInstance(r)) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        // ------------------------------------------------------------------
        // Plantas nuevas: gramalote en la línea de agua, huama en agua quieta, aguajes tierra adentro
        // ------------------------------------------------------------------
        private static void ScatterShore(UScene scene, string lv)
        {
            var root = new GameObject(ScatterRoot);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);

            var waterRenderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
                .Where(r => r.sharedMaterial != null && r.gameObject.activeInHierarchy &&
                            (r.sharedMaterial.name == "Agua" || r.sharedMaterial.name.Contains("Water")) && !r.sharedMaterial.name.Contains("Bruma"))
                .ToList();
            if (waterRenderers.Count == 0) { Debug.LogWarning($"[Cap3LevelDresser] {scene.name}: sin agua, no se reparte vegetación"); return; }
            var temp = new List<MeshCollider>();
            foreach (var r in waterRenderers)
            {
                var mc = r.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                temp.Add(mc);
            }
            Physics.SyncTransforms();
            try
            {
                var wb = waterRenderers.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                var gram = Enumerable.Range(1, 6).Select(i => Part("Vegetacion", "Cap3_Gramalote", $"Cap3_Gramalote_0{i}")).ToArray();
                var huama = new[] { P("Vegetacion", "Cap3_Huama_A"), P("Vegetacion", "Cap3_Huama_B"), P("Vegetacion", "Cap3_Huama_C") };
                var aguaje = new[] { P("Vegetacion", "Cap3_Aguaje_A"), P("Vegetacion", "Cap3_Aguaje_B"), P("Vegetacion", "Cap3_Aguaje_C") };
                var rnd = new System.Random(lv.GetHashCode() & 0x7fffffff);
                var eddies = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == "Muyuna_Center" || t.name == "Muyuna_Oeste" || t.name == "Muyuna_Este").Select(t => t.position).ToList();
                var palms = new List<Vector3>();
                int nG = 0, nH = 0;

                for (float z = wb.min.z + 3f; z < wb.max.z - 3f; z += 3.2f)
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (!FindShore(temp, z, side, wb, out var shore, out float waterY)) continue;

                        if (rnd.NextDouble() < 0.75)
                        {
                            var p = shore + new Vector3(side * (float)rnd.NextDouble() * 0.9f, 0f, (float)(rnd.NextDouble() - 0.5) * 1.6f);
                            if (Ground(p, temp, out float g) && g <= waterY + 1.0f && g >= waterY - 0.25f)
                            {
                                var go = Place(gram[rnd.Next(6)], root.transform, new Vector3(p.x, g - 0.05f, p.z), rnd, 0.8f, 1.3f);
                                go.name = "Gramalote_" + (++nG).ToString("000");
                            }
                        }

                        if (lv != "3_1" && nH < 14 && rnd.NextDouble() < 0.16)
                        {
                            var p = shore - new Vector3(side * (1.5f + (float)rnd.NextDouble() * 2.5f), 0f, 0f);
                            bool calm = WaterAt(temp, p + Vector3.forward * 3f, out float w1) && WaterAt(temp, p - Vector3.forward * 3f, out float w2) && Mathf.Abs(w1 - w2) < 0.12f;
                            bool deep = WaterAt(temp, p, out float w) && (!Ground(p, temp, out float g) || g < w - 0.25f);
                            if (calm && deep && eddies.All(e => Vector2.Distance(new Vector2(e.x, e.z), new Vector2(p.x, p.z)) > (lv == "3_2" ? 16f : 9f)))
                            {
                                var go = Place(huama[rnd.Next(3)], root.transform, new Vector3(p.x, w, p.z), rnd, 0.85f, 1.2f);
                                go.name = "Huama_" + (++nH).ToString("00");
                            }
                        }

                        if (palms.Count < 15 && rnd.NextDouble() < 0.7)
                        {
                            var p = shore + new Vector3(side * (6f + (float)rnd.NextDouble() * 6f), 0f, (float)(rnd.NextDouble() - 0.5) * 4f);
                            if (Ground(p, temp, out float g) && g >= waterY + 0.4f && palms.All(o => Vector3.Distance(o, p) > 9f) && Clear(new Vector3(p.x, g, p.z), temp))
                            {
                                var prefab = aguaje[rnd.Next(3)];
                                var go = Place(prefab, root.transform, new Vector3(p.x, g - 0.1f, p.z), rnd, 0.85f, 1.1f);
                                go.name = "Aguaje_" + (palms.Count + 1).ToString("00");
                                var cap = go.AddComponent<CapsuleCollider>();
                                float trunk = 0.72f * ModelBounds(prefab).size.y;
                                cap.radius = 0.32f; cap.height = trunk; cap.center = new Vector3(0f, trunk * 0.5f, 0f);
                                SetupCanopyFade(go.transform, go.transform);
                                palms.Add(p);
                            }
                        }
                    }
                Debug.Log($"[Cap3LevelDresser] {scene.name}: {nG} gramalotes, {nH} huamas, {palms.Count} aguajes");
            }
            finally { foreach (var mc in temp) Object.DestroyImmediate(mc); }
        }

        /// <summary>Recorre desde el centro del cauce hacia un lado y devuelve el primer punto donde el suelo sale del agua.</summary>
        private static bool FindShore(List<MeshCollider> water, float z, int side, Bounds wb, out Vector3 shore, out float waterY)
        {
            shore = default; waterY = 0f;
            bool inWater = false; float lastW = 0f;
            float reach = Mathf.Max(Mathf.Abs(wb.min.x), Mathf.Abs(wb.max.x)) + 25f;
            for (float d = 0f; d < reach; d += 0.5f)
            {
                var p = new Vector3(side * d, 0f, z);
                bool w = WaterAt(water, p, out float wy);
                bool gnd = Ground(p, water, out float g);
                bool isWater = w && (!gnd || g < wy - 0.1f);
                if (isWater) { inWater = true; lastW = wy; continue; }
                if (!inWater) continue;
                if (!gnd) return false;
                shore = new Vector3(p.x, g, z); waterY = lastW;
                return true;
            }
            return false;
        }

        private static bool WaterAt(List<MeshCollider> water, Vector3 p, out float y)
        {
            var ray = new Ray(new Vector3(p.x, 80f, p.z), Vector3.down);
            y = float.MinValue; bool hit = false;
            foreach (var mc in water)
                if (mc.Raycast(ray, out var h, 200f) && h.point.y > y) { y = h.point.y; hit = true; }
            return hit;
        }

        /// <summary>Suelo = la malla grande de orilla o lecho más alta bajo el punto (no rocas, troncos ni copas).</summary>
        private static bool Ground(Vector3 p, List<MeshCollider> water, out float y)
        {
            y = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 80f, p.z), Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (water.Contains(h.collider as MeshCollider)) continue;
                bool big = (h.collider is MeshCollider || h.collider is TerrainCollider) && Mathf.Max(h.collider.bounds.size.x, h.collider.bounds.size.z) > 15f;
                if (big && h.point.y > y) y = h.point.y;
            }
            return y > float.MinValue;
        }

        /// <summary>Sin árboles, rocas ni troncos donde va a crecer la palmera.</summary>
        private static bool Clear(Vector3 basePos, List<MeshCollider> water)
        {
            foreach (var c in Physics.OverlapCapsule(basePos + Vector3.up * 1.5f, basePos + Vector3.up * 16f, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (water.Contains(c as MeshCollider)) continue;
                // Suelo grande y límites de vuelo (cajas enormes) no cuentan como obstáculo.
                bool big = Mathf.Max(c.bounds.size.x, c.bounds.size.z) > 15f || c.name == "Limit";
                if (!big) return false;
            }
            return true;
        }

        private static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, System.Random rnd, float sMin, float sMax)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
            go.transform.localScale = Vector3.one * (sMin + (float)rnd.NextDouble() * (sMax - sMin));
            return go;
        }

        private static void SetupCameraFade()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var occ = cam.GetComponent<TreeCameraOcclusionFade>();
            if (occ == null) occ = cam.gameObject.AddComponent<TreeCameraOcclusionFade>();
            var so = new SerializedObject(occ);
            so.FindProperty("probeRadius").floatValue = 0.8f;
            so.ApplyModifiedProperties();
        }

        // ------------------------------------------------------------------
        // Utilidades
        // ------------------------------------------------------------------
        private static void ClearPrevious(UScene scene)
        {
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ScatterRoot);
            if (old != null) Object.DestroyImmediate(old);
            foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                         .Where(t => t != null && t.name.StartsWith(VisualPrefix)).ToList())
                if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        private static List<Transform> PrefabInstances(UScene scene) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && !IsOurs(t))
                .Where(t => { var s = Cap2LevelDresser.Src(t); return !string.IsNullOrEmpty(s) && !s.StartsWith("Cap"); })
                .ToList();

        private static bool IsOurs(Transform t) =>
            t.GetComponentsInParent<Transform>(true).Any(p => p.name.StartsWith(VisualPrefix) || p.name == ScatterRoot);

        private static void HidePlaceholder(Transform t)
        {
            var ph = t.Find("Visual_Placeholder");
            if (ph != null) ph.gameObject.SetActive(false);
        }

        private static Transform AddVisual(Transform holder, GameObject prefab, Vector3 localPos, float yaw, Vector3 localScale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            go.name = VisualPrefix + prefab.name.Substring(5);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = localScale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            return go.transform;
        }

        private static Bounds ModelBounds(GameObject prefab)
        {
            if (!BoundsCache.TryGetValue(prefab, out var b)) BoundsCache[prefab] = b = Cap2LevelDresser.PrefabBounds(prefab);
            return b;
        }

        private static void Disable(IEnumerable<Collider> cs) { foreach (var c in cs) c.enabled = false; }

        private static Vector3 Div(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

        private static int Hash(Vector3 p)
        {
            unchecked
            {
                int h = Mathf.RoundToInt(p.x * 10f) * 73856093 ^ Mathf.RoundToInt(p.z * 10f) * 19349663 ^ Mathf.RoundToInt(p.y * 10f) * 83492791;
                return h & 0x7fffffff;
            }
        }

        private static void Save(UScene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (scene.isDirty) EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Cap3LevelDresser] {scene.name} vestido.");
        }
    }
}
