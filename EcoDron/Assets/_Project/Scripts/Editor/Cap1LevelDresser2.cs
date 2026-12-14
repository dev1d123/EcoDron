using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static EcoDron.EditorTools.Cap1LevelDresser;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Niveles 1.2 (pasadizo) y 1.3 (patio): mismas reglas que el 1.1 (ver Cap1LevelDresser).
    /// Recordatorio: el frente de los FBX mira a +Z, así que lo que mira a la cámara (que mira hacia +Z) se gira 180°.
    /// </summary>
    public static class Cap1LevelDresser2
    {
        private const string Level12Path = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_2.unity";
        private const string Level13Path = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_3.unity";

        // ==================================================================
        // NIVEL 1.2 — PASADIZO
        // ==================================================================
        [MenuItem("EcoDron/Capitulo 1/3. Vestir Nivel 1.2 (Pasadizo)")]
        public static void DressLevel12()
        {
            var scene = EditorSceneManager.OpenScene(Level12Path, OpenSceneMode.Single);
            var refs = CollectReferencedObjects(scene);

            var piso = SurfaceMat("MT_Cap1_Piso_Loseta", "Tiles043", "#F4F1EA");
            var pared = SurfaceMat("MT_Cap1_Pared_Marfil", "PaintedPlaster017", "#F0E9D8");
            pared.SetFloat("_BumpScale", 0.55f);
            var zocalo = SurfaceMat("MT_Cap1_Zocalo_Azul", "PaintedPlaster017", "#5A7E95");
            var techo = SurfaceMat("MT_Cap1_Techo", "Plaster001", "#F1F0EC");
            var concreto = SurfaceMat("MT_Cap1_Concreto_Pintado", "Concrete034", "#E6E2DA");
            var moldura = SurfaceMat("MT_Cap1_Moldura_Madera", "Wood051", "#FFFFFF");
            var metal = SurfaceMat("MT_Cap1_Metal_Grafito", "PaintedMetal012", "#4A525A");
            var patio = PatioMat();
            var losa = SurfaceMat("MT_Cap1_Losa_Deportiva", "Asphalt031", "#2F5F8A");
            var linea = SurfaceMat("MT_Cap1_Linea_Blanca", "PaintedPlaster017", "#F4F4EF");

            // ---------- Arquitectura ----------
            var arch = Find(scene, "[Pasadizo_Peru_25D_Greybox]/Arquitectura_Pasadizo");
            foreach (var r in arch.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("Loseta_Franja")) { Object.DestroyImmediate(r.gameObject); continue; }
                if (r.transform.parent.name.StartsWith("Fluorescente")) continue;

                if (n == "Piso_Pasadizo") BoxUV(r, piso, 4.0f, scene.name);
                else if (n == "Vereda_Salida_Patio") BoxUV(r, patio, 3.0f, scene.name);
                else if (n == "Umbral_Transicion" || n == "Borde_Corte_Piso") BoxUV(r, metal, 1.0f, scene.name);
                else if (n == "Techo_Losa") BoxUV(r, techo, 3.0f, scene.name);
                else if (n.StartsWith("Columna") || n.StartsWith("Viga")) BoxUV(r, concreto, 2.0f, scene.name);
                else if (n.Contains("Zocalo")) BoxUV(r, zocalo, 2.0f, scene.name);
                else if (n.StartsWith("Pared")) BoxUV(r, pared, 2.5f, scene.name);
                else if (n == "Puerta_Origen_Aula" || n == "Marco_Origen_Aula") BoxUV(r, moldura, 1.5f, scene.name);
            }
            foreach (Transform t in arch)
                if (t.name.StartsWith("Fluorescente_"))
                    Replace(t, refs, "Comun", "Cap1_Luminaria_Fluorescente", new Vector3(0f, -0.005f, 0f), 180f);
            MarkStatic(arch);

            // ---------- Pared del fondo: muros, ventanas, puertas y periódico mural ----------
            var fondo = Find(scene, "[Pasadizo_Peru_25D_Greybox]/Pared_Fondo_Ventanas");
            const float wallZ = 5.45f;
            foreach (Transform t in fondo.Cast<Transform>().ToList())
            {
                var r = t.GetComponent<MeshRenderer>();
                if (r != null)
                {
                    if (t.name == "Zocalo_Moldura") BoxUV(r, moldura, 2.0f, scene.name);
                    else if (t.name.Contains("Zocalo")) BoxUV(r, zocalo, 2.0f, scene.name);
                    else if (t.name.StartsWith("Muro") || t.name.StartsWith("Pilar")) BoxUV(r, pared, 2.5f, scene.name);
                    continue;
                }
                if (t.name.StartsWith("Ventana_Pasadizo"))
                {
                    var marco = t.Find("Marco_Arriba");
                    var prev = t.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith("Visual_Ventana_Escolar"));
                    if (marco == null && prev == null) continue;
                    float w = marco != null ? marco.lossyScale.x - 0.09f : 0f;
                    string model = marco == null ? "Cap1_" + prev.name.Substring("Visual_".Length)
                                 : w < 3.0f ? "Cap1_Ventana_Escolar_2_95x4_0"
                                 : w < 3.08f ? "Cap1_Ventana_Escolar_3_05x4_0"
                                 : w < 3.2f ? "Cap1_Ventana_Escolar_3_1x4_0"
                                 : "Cap1_Ventana_Escolar_3_3x4_0";
                    Replace(t, refs, "Comun", model, Vector3.zero, 180f);
                }
                else if (t.name.StartsWith("Puerta_Aula"))
                    Replace(t, refs, "Comun", "Cap1_Puerta_Aula", new Vector3(0f, 0f, wallZ - t.position.z), 180f);
                else if (t.name == "Periodico_Mural_Pasadizo")
                    Replace(t, refs, "Comun", "Cap1_Periodico_Mural_Pasadizo", new Vector3(0f, 0f, wallZ - t.position.z), 180f);
            }
            MarkStatic(fondo);

            // ---------- Mobiliario de fondo ----------
            var mob = Find(scene, "[Pasadizo_Peru_25D_Greybox]/Mobiliario_Fondo");
            foreach (Transform t in mob)
            {
                if (t.name.StartsWith("Casilleros_Fondo")) Replace(t, refs, "Pasadizo_1_2", "Cap1_Casilleros_Fondo", Vector3.zero, 180f);
                else if (t.name.StartsWith("Banca_Fondo")) Replace(t, refs, "Pasadizo_1_2", "Cap1_Banca_Fondo", Vector3.zero, 180f);
                else if (t.name.StartsWith("Maceta_Salida")) Replace(t, refs, "Pasadizo_1_2", "Cap1_Maceta_Planta", Vector3.zero, t.name.EndsWith("1") ? 160f : 20f);
            }
            MarkStatic(mob);

            // ---------- Salida al patio: pórtico (cruza el pasadizo en Z), baranda, exterior ----------
            var salida = Find(scene, "[Pasadizo_Peru_25D_Greybox]/Salida_Luminosa_Patio");
            var portico = GetOrCreateChild(salida, "Portico_Salida", new Vector3(19.2f, 0f, 1.5f));
            foreach (var n in new[] { "Portico_Pilar_Fondo", "Portico_Dintel_Sup", "Portico_Cornisa_Roja", "Cartel_Salida_Base", "Cartel_Salida_Brillo" })
            { var c = salida.Find(n); if (c != null) Strip(c.gameObject, refs); }
            // Girado 270° el cartel mira a -X (hacia el jugador) pero el pilar queda del lado de la cámara:
            // se espeja en X local para llevar el pilar al fondo (Z = 5.4). El cartel no tiene texto, así que no se nota.
            var porticoV = Replace(portico, refs, "Pasadizo_1_2", "Cap1_Portico_Salida_Patio", Vector3.zero, 270f);
            porticoV.transform.localScale = new Vector3(-1f, 1f, 1f);

            var baranda = GetOrCreateChild(salida, "Baranda_Patio", new Vector3(25.7f, 0f, 5.65f));
            foreach (var n in new[] { "Baranda_Patio_Base", "Baranda_Patio_Remate" })
            { var c = salida.Find(n); if (c != null) Strip(c.gameObject, refs); }
            Replace(baranda, refs, "Pasadizo_1_2", "Cap1_Baranda_Patio", Vector3.zero, 180f);

            var ext = Child(salida, "Exterior_Patio_Canchas");
            BoxUV(Child(ext, "Patio_Suelo").GetComponent<MeshRenderer>(), patio, 3.0f, scene.name);
            BoxUV(Child(ext, "Cancha_Superficie").GetComponent<MeshRenderer>(), losa, 3.0f, scene.name);
            foreach (Transform t in ext)
                if (t.name.StartsWith("Cancha_Linea")) BoxUV(t.GetComponent<MeshRenderer>(), linea, 2.0f, scene.name);

            // El greybox dejaba un hueco al cielo pasada la vereda (x > 32, z < 5.5): relleno de suelo sin collider.
            var relleno = ext.Find("Suelo_Relleno_Este");
            if (relleno == null)
            {
                relleno = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                relleno.name = "Suelo_Relleno_Este";
                relleno.SetParent(ext, false);
                Object.DestroyImmediate(relleno.GetComponent<Collider>());
            }
            relleno.position = new Vector3(40f, -0.25f, 1.4f);
            relleno.localScale = new Vector3(16f, 0.5f, 8.2f);
            BoxUV(relleno.GetComponent<MeshRenderer>(), patio, 3.0f, scene.name);

            var pab = GetOrCreateChild(ext, "Pabellon_Opuesto", new Vector3(6f, 0f, 24.5f));
            foreach (var n in new[] { "Pabellon_Opuesto_Base", "Pabellon_Opuesto_Zocalo", "Pabellon_Opuesto_Techo" })
            { var c = ext.Find(n); if (c != null) Strip(c.gameObject, refs); }
            Replace(pab, refs, "Pasadizo_1_2", "Cap1_Pabellon_Exterior_Pasadizo", Vector3.zero, 180f);

            var arco = GetOrCreateChild(ext, "Arco_Fulbito", new Vector3(33.5f, 0f, 13.5f));
            foreach (var n in new[] { "Arco_Poste_Izq", "Arco_Poste_Der", "Arco_Travesano" })
            { var c = ext.Find(n); if (c != null) Strip(c.gameObject, refs); }
            Replace(arco, refs, "Pasadizo_1_2", "Cap1_Arco_Fulbito_Silueta", Vector3.zero, 90f);

            for (int i = 1; i <= 7; i++)
            {
                var tronco = ext.Find($"Arbol_Patio_{i}_Tronco");
                Vector3 p = tronco != null ? tronco.position : ext.Find($"Arbol_Patio_{i}")?.position ?? Vector3.zero;
                var holder = GetOrCreateChild(ext, $"Arbol_Patio_{i}", new Vector3(p.x, 0f, p.z));
                foreach (var n in new[] { $"Arbol_Patio_{i}_Tronco", $"Arbol_Patio_{i}_Copa" })
                { var c = ext.Find(n); if (c != null) Strip(c.gameObject, refs); }
                Replace(holder, refs, "Vegetacion", "Cap1_Arbol_Ficus_Fondo", Vector3.zero, i * 73f % 360f);
            }
            MarkStatic(ext);

            // ---------- Plano de juego Z = 0 ----------
            var play = Find(scene, "[Gameplay_Plane_Z0]");
            Replace(Child(play, "Banca_Pasadizo_1"), refs, "Pasadizo_1_2", "Cap1_Banca_Pasadizo", Vector3.zero, 180f, keep: new[] { "Pad_Banca" });
            Replace(Child(play, "Casillero_Medio"), refs, "Pasadizo_1_2", "Cap1_Casillero_Medio", Vector3.zero, 180f, keep: new[] { "Pad_Casillero" });
            Replace(Child(play, "Vitrina_Elevada"), refs, "Pasadizo_1_2", "Cap1_Vitrina_Trofeos", Vector3.zero, 180f, keep: new[] { "Pad_Vitrina" });
            var tacho = Child(play, "Tacho_Salida_Patio");
            var tachoV = Replace(tacho, refs, "Comun", "Cap1_Tacho_Reciclaje_Pasadizo", Vector3.zero, 180f, keep: new[] { "Pad_Tacho", "DepositZone" });
            RewireIndicator(tacho, tachoV, "Bin_Indicator", refs);

            // ---------- Obstáculos ----------
            var obs = Find(scene, "[Obstaculos_Moviles]");
            Replace(Child(obs, "Obstaculo_CarritoLimpieza"), refs, "Pasadizo_1_2", "Cap1_Carrito_Limpieza", Vector3.zero, 0f);

            // Ventilador: el pivote es la cara superior de la base; se cuelga de la losa (cara inferior en Y = 8.6).
            var vent = Child(obs, "Obstaculo_VentiladorPasadizo");
            var ventV = Replace(vent, refs, "Pasadizo_1_2", "Cap1_Ventilador_Techo", new Vector3(0f, 8.6f - vent.position.y, 0f), 0f,
                                keep: new[] { "Visual_Cono_Aire", "Zona_Corriente_Aire", "Aspas_Pivot", "Indicador_Estado_Ventilador" });
            RewireChild(vent, ventV, "Aspas_Pivot", refs);
            RewireChild(vent, ventV, "Indicador_Estado_Ventilador", refs);
            foreach (var n in new[] { "Aspas_Pivot", "Indicador_Estado_Ventilador" })
            {   // si no estaban referenciados, el greybox sobra
                var old = vent.Cast<Transform>().FirstOrDefault(c => c.name == n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // Fluorescente pendular: el pivote de giro pasa al punto de anclaje en la losa para que no se despegue al oscilar.
            var pend = Child(obs, "Obstaculo_FluorescentePendular");
            float dy = 8.6f - pend.position.y;
            if (Mathf.Abs(dy) > 0.001f)
            {
                var kids = pend.Cast<Transform>().ToList();
                pend.position += Vector3.up * dy;
                foreach (var k in kids) k.position -= Vector3.up * dy;
                var bc = pend.GetComponent<BoxCollider>();
                if (bc != null) bc.center -= Vector3.up * dy / pend.lossyScale.y;
            }
            Replace(pend, refs, "Pasadizo_1_2", "Cap1_Fluorescente_Pendular", Vector3.zero, 0f);

            var soporte = GetOrCreateChild(obs, "Soporte_Roto_Techo_Holder", new Vector3(17.75f, 8.6f, 0f));
            foreach (var n in new[] { "Soporte_Roto_Techo", "Varilla_Rota_Techo" })
            { var c = obs.Find(n); if (c != null) Strip(c.gameObject, refs); }
            Replace(soporte, refs, "Pasadizo_1_2", "Cap1_Soporte_Roto_Techo", Vector3.zero, 0f);

            // ---------- Residuos ----------
            var res = Find(scene, "[Residuos_Pasadizo_3]");
            DressTrash(res, "Residuo_1_Botella", "Cap1_Botella", 180f, refs);
            DressTrash(res, "Residuo_2_CajaCarton", "Cap1_Caja_Carton", 200f, refs);
            DressTrash(res, "Residuo_3_Lata", "Cap1_Lata", 150f, refs);

            SetupCameraAndVolume(scene, "VP_Cap1_Interior_Pasadizo", interior: true);
            AddReflectionProbe(scene, "Sonda_Reflejos_Pasadizo", new Vector3(-2.5f, 4.3f, 1.6f), new Vector3(44f, 8.6f, 8.8f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Cap1LevelDresser2] Nivel 1.2 vestido.");
        }

        // ==================================================================
        // NIVEL 1.3 — PATIO
        // ==================================================================
        [MenuItem("EcoDron/Capitulo 1/4. Vestir Nivel 1.3 (Patio)")]
        public static void DressLevel13()
        {
            var scene = EditorSceneManager.OpenScene(Level13Path, OpenSceneMode.Single);
            var refs = CollectReferencedObjects(scene);

            var patio = PatioMat();
            var losa = SurfaceMat("MT_Cap1_Losa_Deportiva", "Asphalt031", "#2F5F8A");
            var linea = SurfaceMat("MT_Cap1_Linea_Blanca", "PaintedPlaster017", "#F4F4EF");

            var root = Find(scene, "[Patio_Escolar_3D_Greybox]");

            // ---------- Suelo, losa deportiva y arcos ----------
            var suelo = Child(root, "Suelo_Y_LosaDeportiva");
            foreach (Transform t in suelo)
            {
                var r = t.GetComponent<MeshRenderer>();
                if (r == null) continue;
                if (t.name == "Piso_Patio_Concreto") BoxUV(r, patio, 3.0f, scene.name);
                else if (t.name == "Losa_Superficie_Azul") BoxUV(r, losa, 3.0f, scene.name);
                else if (t.name.StartsWith("Linea") || t.name.StartsWith("Area") || t.name == "Marca_Centro") BoxUV(r, linea, 2.0f, scene.name);
            }
            Replace(Child(suelo, "Arco_Multiuso_Oeste"), refs, "Patio_1_3", "Cap1_Arco_Multiuso", Vector3.zero, 180f); // FBX llega espejado en X: 180° deja el aro mirando a la cancha
            Replace(Child(suelo, "Arco_Multiuso_Este"), refs, "Patio_1_3", "Cap1_Arco_Multiuso", Vector3.zero, 0f);
            MarkStatic(suelo);

            // ---------- Pabellón, pórtico y asta ----------
            var pab = Child(root, "Pabellon_Escolar_Fondo");
            Replace(Child(pab, "Portico_Salida_Pasadizo_1_2"), refs, "Patio_1_3", "Cap1_Portico_Pasadizo", new Vector3(0f, 0f, -0.15f), 180f);
            var asta = Child(pab, "Asta_Bandera_Peru");
            Replace(asta, refs, "Patio_1_3", "Cap1_Asta_Bandera", Vector3.zero, 180f);
            var fachada = GetOrCreateChild(pab, "Fachada_Pabellon", new Vector3(0f, 0f, 31f));
            foreach (Transform t in pab.Cast<Transform>().ToList())
                if (t != fachada && t != asta && t.name != "Portico_Salida_Pasadizo_1_2") Strip(t.gameObject, refs);
            Replace(fachada, refs, "Patio_1_3", "Cap1_Pabellon_Escolar_Fachada", Vector3.zero, 180f);
            MarkStatic(pab);

            // ---------- Kiosco ----------
            // El agente de Blender dejó el mostrador y el toldo en +X (el doc pedía -X): se gira para que den a la losa.
            Replace(Child(root, "Kiosco_Escolar"), refs, "Patio_1_3", "Cap1_Kiosco_Escolar", Vector3.zero, 180f);
            MarkStatic(Child(root, "Kiosco_Escolar"));

            // ---------- Bancas, jardineras con ficus, muros y sardinel ----------
            var bjm = Child(root, "Bancas_Jardineras_Muros");
            foreach (Transform t in bjm.Cast<Transform>().ToList())
            {
                if (t.name.StartsWith("Banca_")) Replace(t, refs, "Patio_1_3", "Cap1_Banca_Patio", Vector3.zero, 0f);
                else if (t.name.StartsWith("Jardinera_"))
                {
                    Replace(t, refs, "Patio_1_3", "Cap1_Jardinera_Arbol", Vector3.zero, 0f, keep: new[] { "Ficus" });
                    var tree = AddProp(t, "Vegetacion", "Cap1_Arbol_Ficus_Grande", "Ficus", new Vector3(-1.0f, 0.94f, 0.3f), t.position.x * 7f % 360f, 1f);
                    SetupTreeLod(tree);
                }
            }
            foreach (var side in new[] { "Oeste", "Este" })
            {
                var muro = Child(bjm, "Muro_" + side);
                var holder = GetOrCreateChild(bjm, "Muro_" + side + "_Modelo", new Vector3(muro.position.x, 0f, muro.position.z));
                Strip(muro.gameObject, refs, selfOnly: true);
                var z = bjm.Find("Muro_" + side + "_Zocalo"); if (z != null) Strip(z.gameObject, refs);
                Replace(holder, refs, "Patio_1_3", "Cap1_Muro_Perimetral", Vector3.zero, side == "Oeste" ? 90f : 270f);
            }
            var sard = Child(bjm, "Sardinel_Sur");
            var sardH = GetOrCreateChild(bjm, "Sardinel_Sur_Modelo", new Vector3(sard.position.x, 0f, sard.position.z));
            Strip(sard.gameObject, refs, selfOnly: true);
            Replace(sardH, refs, "Patio_1_3", "Cap1_Sardinel_Sur", Vector3.zero, 0f);
            MarkStatic(bjm);

            // ---------- Red de vóley ----------
            var red = Child(root, "Red_Voley_Central");
            Replace(red, refs, "Patio_1_3", "Cap1_Red_Voley", Vector3.zero, 0f, keep: new[] { "Anchor_Red_Voley" });

            // ---------- Tacho ----------
            var tacho = Find(scene, "[Gameplay_Patio_3D]/Tacho_Reciclaje_Patio");
            var tachoV = Replace(tacho, refs, "Comun", "Cap1_Tacho_Reciclaje_Patio", Vector3.zero, 180f, keep: new[] { "Pad_Tacho", "DepositZone" });
            RewireIndicator(tacho, tachoV, "Bin_Indicator", refs);

            // ---------- Lanzadores y pelotas ----------
            var obs = Find(scene, "[Obstaculos_Patio]");
            DressLauncher(obs, "Lanzador_Pelota_Voley", "Cap1_Pelota_Voley", refs);
            DressLauncher(obs, "Lanzador_Pelota_Futbol", "Cap1_Pelota_Futbol", refs);

            // ---------- Residuos ----------
            var res = Find(scene, "[Residuos_Patio_5]");
            DressTrash(res, "Residuo_1_Botella", "Cap1_Botella", 0f, refs);
            DressTrash(res, "Residuo_2_Lata", "Cap1_Lata", 0f, refs);
            DressTrash(res, "Residuo_3_CajaCarton_Kiosco", "Cap1_Caja_Carton", 0f, refs);
            DressTrash(res, "Residuo_4_BolsaBasura_Red", "Cap1_Bolsa_Basura", 0f, refs, "Enredo_Red_Visual");
            // La bolsa está enredada en la red (cinta superior a 3.93 m): el modelo baja 30 cm para quedar montado sobre la red
            // en vez de flotar 15 cm por encima. El collider y el AttachPoint no se tocan.
            var bolsaV = Child(res, "Residuo_4_BolsaBasura_Red").Cast<Transform>().First(c => c.name.StartsWith("Visual_"));
            bolsaV.position += Vector3.down * 0.30f;
            DressTrash(res, "Residuo_5_Botella_Jardinera", "Cap1_Botella", 90f, refs);

            SetupCameraAndVolume(scene, "VP_Cap1_Exterior_Patio", interior: false);

            // Tarde (el capítulo va de mañana a atardecer): se mantiene el cielo de atardecer, pero con el sol más alto
            // y menos saturado; con 22° y luz naranja intensa el patio quedaba marrón y en penumbra.
            var sun = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)).FirstOrDefault(l => l.type == LightType.Directional);
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(34f, 40f, 0f);
                sun.color = new Color(1f, 0.84f, 0.68f);
                sun.intensity = 1.7f;
                sun.shadows = LightShadows.Soft;
            }
            // El ambiente muestreado del cielo de atardecer (rojo) teñía de marrón el concreto: luz ambiente trilight cálida pero neutra.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.68f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.56f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.29f, 0.26f);
            AddReflectionProbe(scene, "Sonda_Reflejos_Patio", new Vector3(0f, 8f, 2f), new Vector3(80f, 20f, 60f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Cap1LevelDresser2] Nivel 1.3 vestido.");
        }

        // ==================================================================
        private static void DressTrash(Transform parent, string holderName, string model, float yRot, HashSet<GameObject> refs, params string[] extraKeep)
        {
            var h = Child(parent, holderName);
            var keep = new List<string> { "AttachPoint" }; keep.AddRange(extraKeep);
            var v = Replace(h, refs, "Basura", model, Vector3.zero, yRot, keep: keep.ToArray());
            AlignToColliders(h, v);

            // El greybox dejaba los residuos 4 cm por encima de su apoyo (caían al empezar): se asientan ya en el editor.
            Physics.SyncTransforms();
            var own = h.GetComponentsInChildren<Collider>(true);
            Bounds cb = own[0].bounds; foreach (var c in own) cb.Encapsulate(c.bounds);
            var hit = Physics.RaycastAll(new Vector3(cb.center.x, cb.min.y + 0.01f, cb.center.z), Vector3.down, 0.5f)
                             .Where(x => !own.Contains(x.collider) && !x.collider.isTrigger).OrderBy(x => x.distance).FirstOrDefault();
            if (hit.collider != null)
            {
                float gap = cb.min.y - hit.point.y;
                if (gap > 0.001f && gap < 0.15f) h.position -= Vector3.up * gap;
            }
        }

        private static void DressLauncher(Transform parent, string name, string ballModel, HashSet<GameObject> refs)
        {
            var l = Child(parent, name);
            var so = new SerializedObject(l.GetComponent<MonoBehaviour>());
            Vector3 end = so.FindProperty("endOffset").vector3Value - so.FindProperty("startOffset").vector3Value;
            float yaw = Mathf.Atan2(end.x, end.z) * Mathf.Rad2Deg;
            var v = Replace(l, refs, "Patio_1_3", "Cap1_Lanzador_Pelotas", new Vector3(0f, -l.position.y, 0f), yaw,
                            keep: new[] { "Marca_Destino", "Pelota_Proyectil", "Indicador_Lanzamiento" });
            RewireChild(l, v, "Indicador_Lanzamiento", refs);
            var oldInd = l.Cast<Transform>().FirstOrDefault(c => c.name == "Indicador_Lanzamiento");
            if (oldInd != null) Object.DestroyImmediate(oldInd.gameObject);

            var ball = Child(l, "Pelota_Proyectil");
            var bv = Replace(ball, refs, "Pelotas", ballModel, Vector3.zero, 0f);
            bv.transform.localScale = Vector3.one / Mathf.Max(0.01f, ball.lossyScale.x);
            var br = ball.GetComponent<MeshRenderer>(); if (br != null) br.enabled = false;
        }

        private static void SetupTreeLod(GameObject tree)
        {
            var lod0 = tree.GetComponentsInChildren<Renderer>(true).Where(r => r.name.EndsWith("LOD0")).ToArray();
            var lod1 = tree.GetComponentsInChildren<Renderer>(true).Where(r => r.name.EndsWith("LOD1")).ToArray();
            if (lod0.Length == 0 || lod1.Length == 0) return;
            var g = tree.GetComponent<LODGroup>(); if (g == null) g = tree.AddComponent<LODGroup>();
            g.SetLODs(new[] { new LOD(0.35f, lod0), new LOD(0.02f, lod1) });
            g.RecalculateBounds();
        }
    }
}
