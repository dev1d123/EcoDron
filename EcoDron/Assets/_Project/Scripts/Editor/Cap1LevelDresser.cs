using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Sustituye los cubos greybox del capítulo 1 por los modelos realistas,
    /// conservando colliders, posiciones de juego y referencias de los scripts.
    /// </summary>
    public static class Cap1LevelDresser
    {
        private const string Level11Path = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_1.unity";
        private const string VolumeRoot = "Assets/_Project/Settings/Volumes";
        private const string VisualPrefix = "Visual_";

        // ==================================================================
        // NIVEL 1.1 — AULA
        // ==================================================================
        [MenuItem("EcoDron/Capitulo 1/2. Vestir Nivel 1.1 (Aula)")]
        public static void DressLevel11()
        {
            var scene = EditorSceneManager.OpenScene(Level11Path, OpenSceneMode.Single);
            var refs = CollectReferencedObjects(scene);

            // ---------- Arquitectura: materiales tileables con UV en metros ----------
            var piso = SurfaceMat("MT_Cap1_Piso_Loseta", "Tiles043", "#F4F1EA");
            var pared = SurfaceMat("MT_Cap1_Pared_Marfil", "PaintedPlaster017", "#F0E9D8");
            pared.SetFloat("_BumpScale", 0.55f);
            var zocalo = SurfaceMat("MT_Cap1_Zocalo_Azul", "PaintedPlaster017", "#5A7E95");
            var techo = SurfaceMat("MT_Cap1_Techo", "Plaster001", "#F1F0EC");
            var concreto = SurfaceMat("MT_Cap1_Concreto_Pintado", "Concrete034", "#E6E2DA");
            var moldura = SurfaceMat("MT_Cap1_Moldura_Madera", "Wood051", "#FFFFFF");
            var metal = SurfaceMat("MT_Cap1_Metal_Grafito", "PaintedMetal012", "#4A525A");
            var patio = PatioMat();

            var arch = Find(scene, "[Aula_Peru_25D_Greybox]/Arquitectura_Aula");
            foreach (var r in arch.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("Loseta_Franja")) { Object.DestroyImmediate(r.gameObject); continue; }
                if (r.GetComponentInParent<Transform>() != null && r.transform.parent.name.StartsWith("Fluorescente")) continue;
                if (r.transform.parent.name.StartsWith("Ventana_Escolar")) continue;

                if (n == "Piso_Base") BoxUV(r, piso, 4.0f, scene.name);
                else if (n == "Techo_Losa") BoxUV(r, techo, 3.0f, scene.name);
                else if (n.StartsWith("Columna") || n.StartsWith("Viga")) BoxUV(r, concreto, 2.0f, scene.name);
                else if (n == "Zocalo_Moldura") BoxUV(r, moldura, 2.0f, scene.name);
                else if (n.Contains("Zocalo")) BoxUV(r, zocalo, 2.0f, scene.name);
                else if (n.StartsWith("Pared") || n.StartsWith("Muro") || n.StartsWith("Pilar")) BoxUV(r, pared, 2.5f, scene.name);
                else if (n == "Borde_Corte_Piso") BoxUV(r, metal, 1.0f, scene.name);
            }
            MarkStatic(arch);

            // ---------- Ventanas y luminarias ----------
            foreach (Transform t in Find(scene, "[Aula_Peru_25D_Greybox]/Arquitectura_Aula/Pared_Fondo"))
                if (t.name.StartsWith("Ventana_Escolar"))
                    Replace(t, refs, "Comun", "Cap1_Ventana_Escolar_2_5x4_2", Vector3.zero, 180f);

            foreach (Transform t in arch)
                if (t.name.StartsWith("Fluorescente_"))
                    Replace(t, refs, "Comun", "Cap1_Luminaria_Fluorescente", new Vector3(0f, -0.005f, 0f), 180f);

            // ---------- Decoración de la pared del fondo (cara de pared en Z = 5.45) ----------
            var deco = Find(scene, "[Aula_Peru_25D_Greybox]/Decoracion_Pared_Peru");
            const float wallZ = 5.45f;
            Replace(Child(deco, "Puerta_Aula"), refs, "Comun", "Cap1_Puerta_Aula", new Vector3(0f, 0f, wallZ - 5.42f), 180f);
            Replace(Child(deco, "Reloj_Pared"), refs, "Aula_1_1", "Cap1_Reloj_Pared", new Vector3(0f, 0f, wallZ - 5.42f), 180f);
            Replace(Child(deco, "Pizarra_Escolar"), refs, "Aula_1_1", "Cap1_Pizarra_Verde", new Vector3(0f, 0f, wallZ - 5.42f), 180f);
            Replace(Child(deco, "Simbolos_Patrios_Peru"), refs, "Aula_1_1", "Cap1_Simbolos_Patrios", new Vector3(0f, 0f, wallZ - 5.42f), 180f);
            Replace(Child(deco, "Periodico_Mural_Peru"), refs, "Comun", "Cap1_Periodico_Mural_Grande", new Vector3(0f, 0f, wallZ - 5.42f), 180f);

            var cartel = GetOrCreateChild(deco, "Cartel_Normas", new Vector3(-12.1f, 3.65f, wallZ));
            foreach (var n in new[] { "Cartel_Normas_Marco", "Cartel_Normas_Hoja", "Cartel_Normas_Cabecera" })
            {
                var c = deco.Find(n);
                if (c != null) Strip(c.gameObject, refs);
            }
            Replace(cartel, refs, "Aula_1_1", "Cap1_Cartel_Normas", Vector3.zero, 180f);
            MarkStatic(deco);

            // ---------- Mobiliario de fondo ----------
            var mob = Find(scene, "[Aula_Peru_25D_Greybox]/Mobiliario_Fondo");
            foreach (Transform t in mob)
            {
                if (t.name.StartsWith("Carpeta_Fila")) Replace(t, refs, "Comun", "Cap1_Carpeta_Bipersonal", Vector3.zero, 0f);
                else if (t.name == "Escritorio_Docente_Fondo") Replace(t, refs, "Aula_1_1", "Cap1_Escritorio_Docente", Vector3.zero, 180f);
            }
            MarkStatic(mob);

            // ---------- Exterior visto por las ventanas ----------
            var ext = Find(scene, "[Aula_Peru_25D_Greybox]/Exterior_Patio_Escolar");
            var pab = GetOrCreateChild(ext, "Pabellon_Opuesto", new Vector3(3.6f, 0.4f, 20.5f));
            foreach (var n in new[] { "Pabellon_Opuesto_Base", "Pabellon_Opuesto_Zocalo", "Pabellon_Techo" })
            { var c = ext.Find(n); if (c != null) Strip(c.gameObject, refs); }
            Replace(pab, refs, "Aula_1_1", "Cap1_Pabellon_Exterior_Aula", Vector3.zero, 180f);

            var treePos = new[] { new Vector3(-1.6f, 0.4f, 13.5f), new Vector3(3.5f, 0.4f, 14.7f), new Vector3(8.8f, 0.4f, 13.5f) };
            var treeRot = new[] { 35f, 160f, 280f };
            for (int i = 0; i < 3; i++)
            {
                var holder = GetOrCreateChild(ext, $"Arbol_{i + 1}", treePos[i]);
                foreach (var n in new[] { $"Arbol_{i + 1}_Tronco", $"Arbol_{i + 1}_Copa" })
                { var c = ext.Find(n); if (c != null) Strip(c.gameObject, refs); }
                Replace(holder, refs, "Vegetacion", "Cap1_Arbol_Ficus_Fondo", Vector3.zero, treeRot[i]);
            }
            var patioSuelo = ext.Find("Patio_Suelo");
            if (patioSuelo != null) BoxUV(patioSuelo.GetComponent<MeshRenderer>(), patio, 3.0f, scene.name);
            MarkStatic(ext);

            // ---------- Plano de juego Z = 0 ----------
            var play = Find(scene, "[Gameplay_Plane_Z0]");

            var tacho = Child(play, "Tacho_Basura_Aula");
            var tachoVisual = Replace(tacho, refs, "Comun", "Cap1_Tacho_Reciclaje_Aula", Vector3.zero, 180f, keep: new[] { "Pad_Tacho" });
            RewireIndicator(tacho, tachoVisual, "Bin_Indicator", refs);

            var mesa = Child(play, "Mesa_Escolar_Tutorial");
            var silla = mesa.Find("Silla_Escolar");
            Replace(mesa, refs, "Aula_1_1", "Cap1_Mesa_Escolar_Tutorial", Vector3.zero, 180f, keep: new[] { "Pad_Mesa", "Silla_Escolar" });
            Replace(silla, refs, "Aula_1_1", "Cap1_Silla_Escolar", Vector3.zero, 180f);

            var estante = Child(play, "Estante_Escolar_Tutorial");
            var est = Replace(estante, refs, "Aula_1_1", "Cap1_Estante_Escolar", Vector3.zero, 180f, keep: new[] { "Pad_Estante" });
            // Coordenadas locales del estante (que ya está girado 180°): +X local = -X mundo, +Z local = -Z mundo.
            // La fila de libros crece hacia -X local desde su pivote; rotación relativa 0 = lomo hacia la cámara.
            AddProp(est.transform, "Aula_1_1", "Cap1_Libros_Fila", "Libros_Repisa_1", new Vector3(1.20f, 1.03f, -0.12f), 0f, 1f);
            AddProp(est.transform, "Aula_1_1", "Cap1_Libros_Fila", "Libros_Repisa_2", new Vector3(1.20f, 1.95f, -0.12f), 0f, 1f);
            AddProp(est.transform, "Aula_1_1", "Cap1_Caja_Material", "Caja_Repisa_1", new Vector3(-0.80f, 1.03f, -0.06f), -7f, 0.64f);
            AddProp(est.transform, "Aula_1_1", "Cap1_Caja_Material", "Caja_Repisa_2", new Vector3(-0.82f, 1.95f, -0.06f), 6f, 0.64f);
            AddProp(est.transform, "Aula_1_1", "Cap1_Archivadores_Fila", "Archivadores_Repisa_3", new Vector3(0.05f, 2.87f, -0.08f), 0f, 1f);

            // ---------- Residuos del tutorial ----------
            var res = Find(scene, "[Residuos_Tutorial_2]");
            Replace(Child(res, "Basura_1_Mesa"), refs, "Basura", "Cap1_Botella_Grande", new Vector3(0f, 0.335f, 0f), 180f, keep: new[] { "AttachPoint" });
            Replace(Child(res, "Basura_2_Estante"), refs, "Basura", "Cap1_Caja_Carton_Grande", new Vector3(0f, 0.29f, 0f), 200f, keep: new[] { "AttachPoint" });

            // ---------- Iluminación y postprocesado ----------
            SetupCameraAndVolume(scene, "VP_Cap1_Interior_Aula", interior: true);
            AddReflectionProbe(scene, "Sonda_Reflejos_Aula", new Vector3(0f, 4.8f, 1.6f), new Vector3(36.4f, 9.6f, 8.8f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Cap1LevelDresser] Nivel 1.1 vestido con modelos realistas.");
        }

        // ==================================================================
        // Utilidades
        // ==================================================================
        public static Transform Find(UnityEngine.SceneManagement.Scene scene, string path)
        {
            var parts = path.Split('/');
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == parts[0]);
            if (root == null) throw new System.Exception($"No existe raíz '{parts[0]}'");
            var t = root.transform;
            for (int i = 1; i < parts.Length; i++)
            {
                t = t.Find(parts[i]);
                if (t == null) throw new System.Exception($"No existe '{path}'");
            }
            return t;
        }

        public static Transform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t == null) throw new System.Exception($"No existe '{parent.name}/{name}'");
            return t;
        }

        public static Transform GetOrCreateChild(Transform parent, string name, Vector3 worldPos)
        {
            var t = parent.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            return go.transform;
        }

        /// <summary>
        /// Quita los cubos visuales del contenedor (manteniendo colliders y objetos referenciados)
        /// e instancia el modelo como hijo "Visual_*".
        /// </summary>
        public static GameObject Replace(Transform holder, HashSet<GameObject> refs, string group, string model,
                                         Vector3 localPos, float yRot, string[] keep = null)
        {
            keep = keep ?? new string[0];
            foreach (Transform c in holder.Cast<Transform>().ToList())
            {
                if (keep.Contains(c.name) || refs.Contains(c.gameObject) && c.name.StartsWith(VisualPrefix)) continue;
                if (c.name.StartsWith(VisualPrefix) && PrefabUtility.IsAnyPrefabInstanceRoot(c.gameObject)) { Object.DestroyImmediate(c.gameObject); continue; }
                Strip(c.gameObject, refs);
            }
            var own = holder.GetComponent<MeshRenderer>();
            if (own != null) Strip(holder.gameObject, refs, selfOnly: true);

            var prefab = Cap1PrefabFactory.Get(group, model);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            inst.name = VisualPrefix + model.Replace("Cap1_", "");
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
            inst.transform.localScale = Vector3.one;
            foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            return inst;
        }

        public static GameObject AddProp(Transform parent, string group, string model, string name, Vector3 localPos, float yRot, float scale)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(Cap1PrefabFactory.Get(group, model), parent);
            inst.name = name;
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);
            inst.transform.localScale = Vector3.one * scale;
            return inst;
        }

        /// <summary>
        /// Cubo greybox: con collider se queda solo el collider; referenciado por un script se oculta;
        /// en cualquier otro caso se elimina.
        /// </summary>
        public static void Strip(GameObject go, HashSet<GameObject> refs, bool selfOnly = false)
        {
            if (!selfOnly)
                foreach (Transform c in go.transform.Cast<Transform>().ToList())
                    if (!c.name.StartsWith(VisualPrefix)) Strip(c.gameObject, refs);

            bool hasCollider = go.GetComponent<Collider>() != null;
            bool referenced = refs.Contains(go);
            bool hasLogic = go.GetComponents<MonoBehaviour>().Any(m => m != null);
            bool hasChildren = go.transform.childCount > 0;

            if (hasCollider || referenced || hasLogic || hasChildren || selfOnly)
            {
                var r = go.GetComponent<MeshRenderer>();
                if (r != null)
                {
                    if (referenced) r.enabled = false;
                    else { Object.DestroyImmediate(r); var f = go.GetComponent<MeshFilter>(); if (f != null) Object.DestroyImmediate(f); }
                }
            }
            else Object.DestroyImmediate(go);
        }

        public static HashSet<GameObject> CollectReferencedObjects(UnityEngine.SceneManagement.Scene scene)
        {
            var set = new HashSet<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    var so = new SerializedObject(mb);
                    var it = so.GetIterator();
                    while (it.Next(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var o = it.objectReferenceValue;
                        if (o is GameObject g) set.Add(g);
                        else if (o is Component c && c != null && c.gameObject != mb.gameObject) set.Add(c.gameObject);
                    }
                }
            return set;
        }

        /// <summary>Apunta las referencias a la tira indicadora vieja hacia la del modelo nuevo.</summary>
        public static void RewireIndicator(Transform holder, GameObject visual, string childName, HashSet<GameObject> refs)
        {
            var newR = visual.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == childName);
            if (newR == null) { Debug.LogWarning($"[Cap1LevelDresser] {visual.name} no tiene '{childName}'"); return; }
            var scene = holder.gameObject.scene;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    var so = new SerializedObject(mb);
                    var it = so.GetIterator();
                    bool dirty = false;
                    while (it.Next(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (it.objectReferenceValue is Renderer r && r != null && r.name == childName && r.transform.IsChildOf(holder) && r != newR)
                        {
                            var old = r.gameObject;
                            it.objectReferenceValue = newR; dirty = true;
                            refs.Remove(old);
                            Object.DestroyImmediate(old);
                        }
                    }
                    if (dirty) so.ApplyModifiedPropertiesWithoutUndo();
                }
        }

        /// <summary>
        /// Generaliza RewireIndicator: cualquier referencia serializada (Transform, Renderer o GameObject)
        /// a un hijo greybox llamado childName dentro de holder pasa al hijo homónimo del modelo.
        /// </summary>
        public static void RewireChild(Transform holder, GameObject visual, string childName, HashSet<GameObject> refs)
        {
            var target = visual.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == childName);
            if (target == null) { Debug.LogWarning($"[Cap1LevelDresser] {visual.name} no tiene '{childName}'"); return; }
            var toDestroy = new HashSet<GameObject>();
            foreach (var root in holder.gameObject.scene.GetRootGameObjects())
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    var so = new SerializedObject(mb);
                    var it = so.GetIterator();
                    bool dirty = false;
                    while (it.Next(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var o = it.objectReferenceValue;
                        GameObject og = o is GameObject g ? g : (o is Component c && c != null ? c.gameObject : null);
                        if (og == null || og.name != childName || !og.transform.IsChildOf(holder) || og.transform.IsChildOf(visual.transform)) continue;
                        Object nv = o is GameObject ? (Object)target.gameObject : target.GetComponent(o.GetType());
                        if (nv == null) continue;
                        it.objectReferenceValue = nv; dirty = true;
                        toDestroy.Add(og);
                    }
                    if (dirty) so.ApplyModifiedPropertiesWithoutUndo();
                }
            foreach (var g in toDestroy) { refs.Remove(g); Object.DestroyImmediate(g); }
        }

        /// <summary>Coloca el modelo de un residuo de modo que su base y su centro coincidan con los colliders del objeto agarrable.</summary>
        public static void AlignToColliders(Transform holder, GameObject visual)
        {
            var cols = holder.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && !c.transform.IsChildOf(visual.transform)).ToArray();
            var rs = visual.GetComponentsInChildren<Renderer>(true);
            if (cols.Length == 0 || rs.Length == 0) return;
            Physics.SyncTransforms();
            Bounds cb = cols[0].bounds; foreach (var c in cols) cb.Encapsulate(c.bounds);
            Bounds vb = rs[0].bounds; foreach (var r in rs) vb.Encapsulate(r.bounds);
            visual.transform.position += new Vector3(cb.center.x - vb.center.x, cb.min.y - vb.min.y, cb.center.z - vb.center.z);
        }

        /// <summary>
        /// Concreto del patio: Concrete047A tiene una base beige (145,135,115) que con luz cálida se lee como tierra.
        /// Se compensa con un tinte > 1 en verde y azul para llevarlo a gris cemento.
        /// </summary>
        public static Material PatioMat()
        {
            var m = SurfaceMat("MT_Cap1_Patio_Concreto", "Concrete047A", "#FFFFFF");
            var c = new Color(0.98f, 1.05f, 1.22f);
            m.SetColor("_BaseColor", c); m.SetColor("_Color", c);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------- Materiales de superficie con UV en metros (box mapping en espacio mundo) ----------
        public static Material SurfaceMat(string name, string ambientId, string tint)
        {
            string dir = Cap1ArtPipeline.MaterialsRoot + "/Superficies";
            Directory.CreateDirectory(dir);
            var m = Cap1ArtPipeline.GetOrCreate($"{dir}/{name}.mat");
            Cap1ArtPipeline.ApplyTileSpec(m, new Cap1ArtPipeline.TileSpec(ambientId, tint));
            return m;
        }

        public static void BoxUV(MeshRenderer r, Material mat, float tileMeters, string sceneName)
        {
            if (r == null) return;
            var mf = r.GetComponent<MeshFilter>();
            var srcMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var mesh = Object.Instantiate(srcMesh);
            var v = mesh.vertices; var n = mesh.normals; var uv = new Vector2[v.Length];
            var tr = r.transform;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 wp = tr.TransformPoint(v[i]);
                Vector3 wn = tr.TransformDirection(n[i]);
                Vector3 a = new Vector3(Mathf.Abs(wn.x), Mathf.Abs(wn.y), Mathf.Abs(wn.z));
                Vector2 p;
                if (a.x >= a.y && a.x >= a.z) p = new Vector2(wp.z * Mathf.Sign(wn.x) * -1f, wp.y);
                else if (a.y >= a.z) p = new Vector2(wp.x, wp.z);
                else p = new Vector2(wp.x * Mathf.Sign(wn.z), wp.y);
                uv[i] = p / tileMeters;
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            string dir = $"{Cap1PrefabFactory.MeshRoot}/{sceneName}";
            Directory.CreateDirectory(dir);
            string safe = GetPath(tr).Replace('/', '_').Replace('[', '_').Replace(']', '_').Replace(' ', '_');
            mesh.name = safe;
            string p2 = $"{dir}/{safe}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(p2);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); mesh = old; }
            else AssetDatabase.CreateAsset(mesh, p2);

            mf.sharedMesh = mesh;
            r.sharedMaterial = mat;
        }

        private static string GetPath(Transform t) => t.parent == null ? t.name : GetPath(t.parent) + "/" + t.name;

        public static void MarkStatic(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.ContributeGI);
        }

        // ---------- Cámara, Volume y sonda de reflejos ----------
        public static void SetupCameraAndVolume(UnityEngine.SceneManagement.Scene scene, string profileName, bool interior)
        {
            var cam = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            if (cam != null)
            {
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.renderShadows = true;
                cam.allowHDR = true;
            }

            Directory.CreateDirectory(VolumeRoot);
            string path = $"{VolumeRoot}/{profileName}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }

            var tone = Get<Tonemapping>(profile); tone.mode.Override(TonemappingMode.ACES);
            var bloom = Get<Bloom>(profile); bloom.threshold.Override(1.1f); bloom.intensity.Override(0.45f); bloom.scatter.Override(0.65f); bloom.highQualityFiltering.Override(true);
            var ca = Get<ColorAdjustments>(profile); ca.postExposure.Override(interior ? 0.35f : 0.1f); ca.contrast.Override(14f); ca.saturation.Override(6f);
            var wb = Get<WhiteBalance>(profile); wb.temperature.Override(interior ? 6f : 3f); wb.tint.Override(1f);
            var vig = Get<Vignette>(profile); vig.intensity.Override(0.2f); vig.smoothness.Override(0.45f);
            var smh = Get<ShadowsMidtonesHighlights>(profile); smh.shadows.Override(new Vector4(0.98f, 0.99f, 1.04f, 0f));
            EditorUtility.SetDirty(profile);

            var volGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Global_Volume") ?? new GameObject("Global_Volume");
            var vol = volGo.GetComponent<Volume>();
            if (vol == null) vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 1f; vol.sharedProfile = profile;
        }

        private static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet<T>(out var c)) { c = p.Add<T>(true); AssetDatabase.AddObjectToAsset(c, p); }
            c.active = true;
            return c;
        }

        public static void AddReflectionProbe(UnityEngine.SceneManagement.Scene scene, string name, Vector3 center, Vector3 size)
        {
            var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name) ?? new GameObject(name);
            go.transform.position = center;
            var p = go.GetComponent<ReflectionProbe>();
            if (p == null) p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            p.boxProjection = true;
            p.size = size;
            p.resolution = 256;
            p.intensity = 1f;
            p.importance = 1;
        }
    }
}
