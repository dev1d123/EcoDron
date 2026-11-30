#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Configures AmbientCG 1K PBR textures, URP Lit materials, FBX material remaps,
    /// TerrainLayers + terrain painting, and park visual decor for Scenario 2 Level 1.
    /// </summary>
    public static class Scenario2VisualBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Level_2_1.unity";
        private const string TexturesRoot = "Assets/_Project/Textures";
        private const string Scenario2TexRoot = "Assets/_Project/Textures/Scenario_02";
        private const string MaterialsFolder = "Assets/_Project/Materials/Scenario_02";
        private const string TerrainLayersFolder = "Assets/_Project/Materials/Scenario_02/TerrainLayers";
        private const string ModelsFolder = "Assets/_Project/Models/Environment/Scenario_02";
        private const string Scenery2PrefabsFolder = "Assets/_Project/Prefabs/Objects/Scenery_2";

        [MenuItem("EcoDron/9. Build Scenario 2-1 Park Visuals & Textures", false, 24)]
        public static void BuildScenario2Visuals()
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(TerrainLayersFolder);

            ConfigureTextureImporters();
            Dictionary<string, Material> mats = CreateScenario2Materials();
            RemapAllScenario2FbxMaterials(mats);
            EnsureTachoPrefab();
            SyncAllPrefabsFromFbx();

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ClearSceneMaterialOverrides();
            ConfigureAndPaintTerrain();
            EnsureTachoInScene();
            BuildParkDecor(mats);
            PolishLightingAndFog();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<b><color=#4CD964>[Scenario2VisualBuilder]</color></b> Texturas AmbientCG, materiales URP, terreno y decoracion visual de Level_2_1 completados.");
        }

        private static void ConfigureTextureImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesRoot });
            int updated = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/UI/") || path.Contains("/Thumbnails/"))
                {
                    continue;
                }

                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                string fileName = Path.GetFileName(path);
                bool isNormal = fileName.Contains("_NormalGL");
                bool isColorAlpha = fileName.Contains("_ColorAlpha");
                bool isLinearData = fileName.Contains("_MetallicSmoothness")
                                    || fileName.Contains("_TerrainMask")
                                    || fileName.Contains("_Roughness")
                                    || fileName.Contains("_Metalness")
                                    || fileName.Contains("_AmbientOcclusion")
                                    || fileName.Contains("_Displacement")
                                    || fileName.Contains("_Opacity");

                bool changed = false;

                if (isNormal)
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        changed = true;
                    }
                    if (importer.sRGBTexture)
                    {
                        importer.sRGBTexture = false;
                        changed = true;
                    }
                }
                else if (isLinearData)
                {
                    if (importer.textureType != TextureImporterType.Default)
                    {
                        importer.textureType = TextureImporterType.Default;
                        changed = true;
                    }
                    if (importer.sRGBTexture)
                    {
                        importer.sRGBTexture = false;
                        changed = true;
                    }
                    if (importer.alphaIsTransparency)
                    {
                        importer.alphaIsTransparency = false;
                        changed = true;
                    }
                }
                else
                {
                    if (importer.textureType != TextureImporterType.Default)
                    {
                        importer.textureType = TextureImporterType.Default;
                        changed = true;
                    }
                    if (!importer.sRGBTexture)
                    {
                        importer.sRGBTexture = true;
                        changed = true;
                    }
                    if (importer.alphaIsTransparency != isColorAlpha)
                    {
                        importer.alphaIsTransparency = isColorAlpha;
                        changed = true;
                    }
                }

                if (importer.maxTextureSize != 1024 && path.Contains("1K-PNG"))
                {
                    importer.maxTextureSize = 1024;
                    changed = true;
                }

                if (importer.anisoLevel < 4 && (fileName.Contains("_Color") || fileName.Contains("_NeutralColor") || isNormal))
                {
                    importer.anisoLevel = 4;
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    updated++;
                }
            }

            Debug.Log($"[Scenario2VisualBuilder] TextureImporters verificados. Actualizados: {updated}");
        }

        private static Dictionary<string, Material> CreateScenario2Materials()
        {
            var mats = new Dictionary<string, Material>();

            // Steel & Dark Iron (high metallic PBR)
            mats["Acero"] = CreateOrUpdatePbrMaterial(
                "M_S2_Acero",
                $"{TexturesRoot}/Metal009_1K-PNG_Color.png",
                $"{TexturesRoot}/Metal009_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Metal009_1K-PNG_VibrantMetallicSmoothness.png",
                null,
                new Color(0.92f, 0.94f, 0.97f, 1f),
                metallic: 1.0f,
                smoothness: 0.90f,
                bumpScale: 0.65f,
                tiling: Vector2.one);

            mats["HierroOscuro"] = CreateOrUpdatePbrMaterial(
                "M_S2_HierroOscuro",
                $"{Scenario2TexRoot}/Metal027/Metal027_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Metal027/Metal027_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Metal027/Metal027_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.28f, 0.30f, 0.34f, 1f),
                metallic: 1.0f,
                smoothness: 0.68f,
                bumpScale: 0.70f,
                tiling: Vector2.one);

            // Real Metallic Colored Metal (Metal009 high-metalness + brushed normal for realistic playground metal)
            string metalColorBase = $"{Scenario2TexRoot}/Metal009_1K-PNG_NeutralColor.png";
            string metalNorm = $"{TexturesRoot}/Metal009_1K-PNG_NormalGL.png";
            string metalMs = $"{Scenario2TexRoot}/Metal009_1K-PNG_VibrantMetallicSmoothness.png";

            mats["MetalRojo"] = CreateOrUpdatePbrMaterial("M_S2_Metal_Rojo", metalColorBase, metalNorm, metalMs, null,
                new Color(0.90f, 0.22f, 0.16f, 1f), 0.95f, 0.88f, 0.65f, Vector2.one);
            mats["MetalAzul"] = CreateOrUpdatePbrMaterial("M_S2_Metal_Azul", metalColorBase, metalNorm, metalMs, null,
                new Color(0.16f, 0.48f, 0.86f, 1f), 0.95f, 0.88f, 0.65f, Vector2.one);
            mats["MetalAmarillo"] = CreateOrUpdatePbrMaterial("M_S2_Metal_Amarillo", metalColorBase, metalNorm, metalMs, null,
                new Color(0.96f, 0.75f, 0.14f, 1f), 0.95f, 0.88f, 0.65f, Vector2.one);
            mats["MetalVerde"] = CreateOrUpdatePbrMaterial("M_S2_Metal_Verde", metalColorBase, metalNorm, metalMs, null,
                new Color(0.18f, 0.64f, 0.34f, 1f), 0.95f, 0.88f, 0.65f, Vector2.one);

            // Colored Plastics & Trash Materials
            string plasticBase = $"{Scenario2TexRoot}/Plastic010_1K-PNG_NeutralColor.png";
            string plasticNorm = $"{TexturesRoot}/Plastic010_1K-PNG_NormalGL.png";
            string plasticMs = $"{Scenario2TexRoot}/Plastic010_1K-PNG_MetallicSmoothness.png";

            mats["PlasticoAmarillo"] = CreateOrUpdatePbrMaterial("M_S2_Plastico_Amarillo", plasticBase, plasticNorm, plasticMs, null,
                new Color(0.95f, 0.74f, 0.14f, 1f), 0.0f, 0.68f, 0.45f, Vector2.one);
            mats["PlasticoAzul"] = CreateOrUpdatePbrMaterial("M_S2_Plastico_Azul", plasticBase, plasticNorm, plasticMs, null,
                new Color(0.16f, 0.48f, 0.84f, 1f), 0.0f, 0.68f, 0.45f, Vector2.one);
            mats["PlasticoRojo"] = CreateOrUpdatePbrMaterial("M_S2_Plastico_Rojo", plasticBase, plasticNorm, plasticMs, null,
                new Color(0.88f, 0.23f, 0.18f, 1f), 0.0f, 0.68f, 0.45f, Vector2.one);
            mats["PlasticoVerde"] = CreateOrUpdatePbrMaterial("M_S2_Plastico_Verde", plasticBase, plasticNorm, plasticMs, null,
                new Color(0.17f, 0.66f, 0.34f, 1f), 0.0f, 0.72f, 0.40f, Vector2.one);
            mats["PlasticoNegro"] = CreateOrUpdatePbrMaterial("M_S2_Plastico_Negro", plasticBase, plasticNorm, plasticMs, null,
                new Color(0.12f, 0.13f, 0.15f, 1f), 0.0f, 0.76f, 0.65f, new Vector2(2f, 2f));

            mats["BotellaPlastico"] = CreateOrUpdatePbrMaterial("M_S2_Botella_Plastico", plasticBase,
                $"{TexturesRoot}/Plastic001_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Plastic001_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.45f, 0.78f, 0.94f, 1f), 0.05f, 0.92f, 0.35f, Vector2.one);

            mats["EtiquetaBlanca"] = CreateOrUpdatePbrMaterial("M_S2_Etiqueta_Blanca", plasticBase,
                $"{TexturesRoot}/Fabric004_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Fabric004_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.92f, 0.95f, 0.96f, 1f), 0.0f, 0.35f, 0.40f, Vector2.one);

            mats["GomaNegra"] = CreateOrUpdatePbrMaterial("M_S2_Goma_Negra",
                $"{TexturesRoot}/Rubber001_1K-PNG_Color.png",
                $"{TexturesRoot}/Rubber001_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Rubber001_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.85f, 0.85f, 0.88f, 1f), 0.0f, 0.32f, 0.85f, new Vector2(2f, 2f));

            // Wood, Sand, Cardboard
            mats["Madera"] = CreateOrUpdatePbrMaterial("M_S2_Madera",
                $"{Scenario2TexRoot}/Wood096/Wood096_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Wood096/Wood096_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Wood096/Wood096_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.92f, 0.82f, 0.72f, 1f), 0.0f, 0.36f, 0.85f, new Vector2(1.5f, 1.5f));

            mats["Arena"] = CreateOrUpdatePbrMaterial("M_S2_Arena",
                $"{Scenario2TexRoot}/Ground054/Ground054_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Ground054/Ground054_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Ground054/Ground054_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(1.00f, 0.94f, 0.82f, 1f), 0.0f, 0.18f, 0.85f, new Vector2(3f, 3f));

            mats["Carton"] = CreateOrUpdatePbrMaterial("M_S2_Carton",
                $"{Scenario2TexRoot}/Cardboard002/Cardboard002_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Cardboard002/Cardboard002_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Cardboard002/Cardboard002_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.96f, 0.90f, 0.82f, 1f), 0.0f, 0.22f, 0.80f, Vector2.one);

            // Park Trees, Foliage, Rocks, Lamp Glow (keep shader variants lean without _OCCLUSIONMAP)
            mats["Corteza"] = CreateOrUpdatePbrMaterial("M_S2_Corteza",
                $"{Scenario2TexRoot}/Bark012/Bark012_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Bark012/Bark012_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Bark012/Bark012_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.88f, 0.78f, 0.70f, 1f), 0.0f, 0.20f, 1.1f, new Vector2(1f, 2f));

            mats["FollajeVerde"] = CreateOrUpdatePbrMaterial("M_S2_Follaje_Verde",
                $"{Scenario2TexRoot}/Moss002/Moss002_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Moss002/Moss002_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Moss002/Moss002_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.76f, 0.92f, 0.68f, 1f), 0.0f, 0.24f, 0.95f, new Vector2(2f, 2f));

            mats["FollajeClaro"] = CreateOrUpdatePbrMaterial("M_S2_Follaje_Claro",
                $"{Scenario2TexRoot}/Moss002/Moss002_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Moss002/Moss002_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Moss002/Moss002_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.95f, 1.05f, 0.78f, 1f), 0.0f, 0.26f, 0.85f, new Vector2(2f, 2f));

            Material treeLeaves = CreateOrUpdatePbrMaterial("M_S2_Hojas_Arbol",
                $"{Scenario2TexRoot}/LeafSet010/LeafSet010_1K-PNG_ColorAlpha.png",
                $"{Scenario2TexRoot}/LeafSet010/LeafSet010_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/LeafSet010/LeafSet010_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.92f, 1.02f, 0.85f, 1f), 0.0f, 0.35f, 0.8f, Vector2.one);
            ConfigureAlphaCutout(treeLeaves, 0.42f);
            mats["HojasArbol"] = treeLeaves;

            Material grassTufts = CreateOrUpdatePbrMaterial("M_S2_Pasto_Briznas",
                $"{Scenario2TexRoot}/Foliage007/Foliage007_1K-PNG_ColorAlpha.png",
                $"{Scenario2TexRoot}/Foliage007/Foliage007_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/Foliage007/Foliage007_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.95f, 1.05f, 0.86f, 1f), 0.0f, 0.30f, 0.75f, Vector2.one);
            ConfigureAlphaCutout(grassTufts, 0.38f);
            mats["PastoBriznas"] = grassTufts;

            mats["Roca"] = CreateOrUpdatePbrMaterial("M_S2_Roca",
                $"{Scenario2TexRoot}/PavingStones138/PavingStones138_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/PavingStones138/PavingStones138_1K-PNG_NormalGL.png",
                $"{Scenario2TexRoot}/PavingStones138/PavingStones138_1K-PNG_MetallicSmoothness.png",
                null,
                new Color(0.76f, 0.76f, 0.74f, 1f), 0.0f, 0.28f, 1.0f, new Vector2(1.5f, 1.5f));

            Material lampGlow = CreateOrUpdatePbrMaterial("M_S2_Farol_Luz",
                null, null, null, null,
                new Color(1.0f, 0.92f, 0.72f, 1f), 0.0f, 0.90f, 1.0f, Vector2.one);
            lampGlow.EnableKeyword("_EMISSION");
            lampGlow.SetColor("_EmissionColor", new Color(1.0f, 0.80f, 0.42f) * 1.4f);
            EditorUtility.SetDirty(lampGlow);
            mats["FarolLuz"] = lampGlow;

            return mats;
        }

        private static Material CreateOrUpdatePbrMaterial(
            string matName,
            string baseMapPath,
            string normalMapPath,
            string metallicSmoothnessPath,
            string aoPath,
            Color baseColor,
            float metallic,
            float smoothness,
            float bumpScale,
            Vector2 tiling)
        {
            string matPath = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, matPath);
            }

            Texture2D baseTex = LoadTex(baseMapPath);
            Texture2D normTex = LoadTex(normalMapPath);
            Texture2D msTex = LoadTex(metallicSmoothnessPath);
            Texture2D aoTex = LoadTex(aoPath);

            mat.SetColor("_BaseColor", baseColor);
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetTextureScale("_BaseMap", tiling);

            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);

            if (msTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", msTex);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", null);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (normTex != null)
            {
                mat.SetTexture("_BumpMap", normTex);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (aoTex != null)
            {
                mat.SetTexture("_OcclusionMap", aoTex);
                mat.SetTextureScale("_OcclusionMap", tiling);
                mat.SetFloat("_OcclusionStrength", 0.85f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                mat.SetTexture("_OcclusionMap", null);
                mat.DisableKeyword("_OCCLUSIONMAP");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureAlphaCutout(Material mat, float cutoff)
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(mat);
        }

        private static void RemapAllScenario2FbxMaterials(Dictionary<string, Material> mats)
        {
            var slotMap = new Dictionary<string, Material>
            {
                // Prop_Arenero
                ["M_Arenero_Acero"] = mats["Acero"],
                ["M_Arenero_Arena"] = mats["Arena"],
                ["M_Arenero_Madera"] = mats["Madera"],

                // Prop_BancaParque
                ["M_Banca_Hierro_Oscuro"] = mats["HierroOscuro"],
                ["M_Banca_Madera"] = mats["Madera"],
                ["M_Banca_Tornillos"] = mats["Acero"],

                // Prop_Carrusel
                ["M_Carrusel_Acero"] = mats["Acero"],
                ["M_Carrusel_Amarillo"] = mats["MetalAmarillo"],
                ["M_Carrusel_Azul"] = mats["MetalAzul"],
                ["M_Carrusel_Goma"] = mats["GomaNegra"],
                ["M_Carrusel_Rojo"] = mats["MetalRojo"],
                ["M_Carrusel_Verde"] = mats["MetalVerde"],

                // Prop_Columpios
                ["M_Columpios_Acero"] = mats["Acero"],
                ["M_Columpios_Asiento_Amarillo"] = mats["PlasticoAmarillo"],
                ["M_Columpios_Asiento_Azul"] = mats["PlasticoAzul"],
                ["M_Columpios_Asiento_Rojo"] = mats["PlasticoRojo"],
                ["M_Columpios_Metal_Amarillo"] = mats["MetalAmarillo"],
                ["M_Columpios_Metal_Azul"] = mats["MetalAzul"],
                ["M_Columpios_Metal_Rojo"] = mats["MetalRojo"],

                // Prop_Resbalin
                ["M_Resbalin_Acero"] = mats["Acero"],
                ["M_Resbalin_Antideslizante"] = mats["GomaNegra"],
                ["M_Resbalin_Barandas_Amarillo"] = mats["MetalAmarillo"],
                ["M_Resbalin_Estructura_Azul"] = mats["MetalAzul"],
                ["M_Resbalin_Rampa_Verde"] = mats["PlasticoVerde"],

                // Prop_Subibaja
                ["M_Subibaja_Acero"] = mats["Acero"],
                ["M_Subibaja_Asiento_Amarillo"] = mats["PlasticoAmarillo"],
                ["M_Subibaja_Asiento_Rojo"] = mats["PlasticoRojo"],
                ["M_Subibaja_Base_Azul"] = mats["MetalAzul"],
                ["M_Subibaja_Goma"] = mats["GomaNegra"],
                ["M_Subibaja_Madera"] = mats["Madera"],

                // Prop_TachoParque
                ["M_Tacho_Acero"] = mats["Acero"],
                ["M_Tacho_Interior_Oscuro"] = mats["HierroOscuro"],
                ["M_Tacho_Madera"] = mats["Madera"],
                ["M_Tacho_Metal_Verde"] = mats["MetalVerde"],
                ["M_Tacho_Placa_Verde"] = mats["MetalVerde"],

                // Waste
                ["M_Bolsa_Cinta_Roja"] = mats["PlasticoRojo"],
                ["M_Bolsa_Plastico_Negro"] = mats["PlasticoNegro"],
                ["M_Botella_Etiqueta"] = mats["EtiquetaBlanca"],
                ["M_Botella_Plastico"] = mats["BotellaPlastico"],
                ["M_Botella_Tapa"] = mats["PlasticoRojo"],
                ["M_Caja_Carton"] = mats["Carton"],
                ["M_Caja_Cinta"] = mats["EtiquetaBlanca"],
                ["M_Lata_Aluminio"] = mats["Acero"],
                ["M_Lata_Pintura_Roja"] = mats["MetalRojo"],
            };

            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
            foreach (string guid in fbxGuids)
            {
                string fbxPath = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null)
                {
                    continue;
                }

                Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
                bool dirty = false;

                foreach (Object sub in subAssets)
                {
                    if (sub is Material embeddedMat && slotMap.TryGetValue(embeddedMat.name, out Material targetMat) && targetMat != null)
                    {
                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embeddedMat.name);
                        var currentMap = importer.GetExternalObjectMap();
                        if (!currentMap.TryGetValue(id, out Object existing) || existing != targetMat)
                        {
                            importer.AddRemap(id, targetMat);
                            dirty = true;
                        }
                    }
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    Debug.Log($"[Scenario2VisualBuilder] Remapeados materiales PBR en {Path.GetFileName(fbxPath)}");
                }
            }
        }

        private static void EnsureTachoPrefab()
        {
            string prefabPath = $"{Scenery2PrefabsFolder}/Prop_TachoParque.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            {
                return;
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/Prop_TachoParque.fbx");
            if (model == null)
            {
                return;
            }

            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            Object.DestroyImmediate(temp);
            Debug.Log($"[Scenario2VisualBuilder] Creado prefab {prefabPath}");
        }

        private static void SyncAllPrefabsFromFbx()
        {
            string[] prefabFolders = { Scenery2PrefabsFolder, "Assets/_Project/Prefabs/Waste" };
            int updatedPrefabs = 0;

            foreach (string folder in prefabFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
                foreach (string guid in guids)
                {
                    string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                    string baseName = Path.GetFileNameWithoutExtension(prefabPath);
                    string fbxPath = $"{ModelsFolder}/{baseName}.fbx";
                    GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                    if (fbxAsset == null) continue;

                    var fbxRenderers = new Dictionary<string, MeshRenderer>();
                    foreach (MeshRenderer mr in fbxAsset.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        fbxRenderers[mr.name] = mr;
                    }

                    GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
                    bool changed = false;

                    foreach (MeshRenderer mr in prefabRoot.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (fbxRenderers.TryGetValue(mr.name, out MeshRenderer sourceMr))
                        {
                            mr.sharedMaterials = sourceMr.sharedMaterials;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                        updatedPrefabs++;
                    }
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
            }

            Debug.Log($"[Scenario2VisualBuilder] Sincronizados materiales en {updatedPrefabs} prefabs.");
        }

        private static void ClearSceneMaterialOverrides()
        {
            string[] rootContainers = { "Environment_Gameplay", "Gameplay" };
            int cleanedInstances = 0;

            foreach (string rootName in rootContainers)
            {
                GameObject rootObj = GameObject.Find(rootName);
                if (rootObj == null) continue;

                foreach (Transform child in rootObj.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = child.gameObject;
                    if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;

                    var mods = PrefabUtility.GetPropertyModifications(go);
                    if (mods == null || mods.Length == 0) continue;

                    var kept = new List<PropertyModification>(mods.Length);
                    bool removedAny = false;
                    foreach (var mod in mods)
                    {
                        if (mod.propertyPath != null && mod.propertyPath.StartsWith("m_Materials"))
                        {
                            removedAny = true;
                        }
                        else
                        {
                            kept.Add(mod);
                        }
                    }

                    if (removedAny)
                    {
                        PrefabUtility.SetPropertyModifications(go, kept.ToArray());
                        PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                        cleanedInstances++;
                    }
                }
            }

            Debug.Log($"[Scenario2VisualBuilder] Limpiados overrides de materiales en {cleanedInstances} instancias de escena.");
        }

        private static void ConfigureAndPaintTerrain()
        {
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            if (terrain == null || terrain.terrainData == null)
            {
                Debug.LogWarning("[Scenario2VisualBuilder] No se encontro Terrain en Level_2_1.");
                return;
            }

            TerrainData td = terrain.terrainData;

            // Omit MaskMap on TerrainLayers to keep TerrainLit shader variant lightweight on low-RAM machines
            TerrainLayer grassLayer = CreateOrUpdateTerrainLayer(
                "TL_S2_Grass",
                $"{Scenario2TexRoot}/Grass004/Grass004_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Grass004/Grass004_1K-PNG_NormalGL.png",
                null,
                new Vector2(6f, 6f),
                new Color(0.95f, 1.15f, 0.85f, 1f),
                0.85f);

            TerrainLayer pavingLayer = CreateOrUpdateTerrainLayer(
                "TL_S2_PavingPath",
                $"{Scenario2TexRoot}/PavingStones138/PavingStones138_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/PavingStones138/PavingStones138_1K-PNG_NormalGL.png",
                null,
                new Vector2(3.6f, 3.6f),
                new Color(1.15f, 1.12f, 1.08f, 1f),
                1.0f);

            TerrainLayer sandLayer = CreateOrUpdateTerrainLayer(
                "TL_S2_Sand",
                $"{Scenario2TexRoot}/Ground054/Ground054_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Ground054/Ground054_1K-PNG_NormalGL.png",
                null,
                new Vector2(3.8f, 3.8f),
                new Color(1.18f, 1.10f, 0.90f, 1f),
                0.75f);

            TerrainLayer dirtLayer = CreateOrUpdateTerrainLayer(
                "TL_S2_DirtSlope",
                $"{Scenario2TexRoot}/Ground106/Ground106_1K-PNG_Color.png",
                $"{Scenario2TexRoot}/Ground106/Ground106_1K-PNG_NormalGL.png",
                null,
                new Vector2(7f, 7f),
                Color.white,
                0.90f);

            td.terrainLayers = new[] { grassLayer, pavingLayer, sandLayer, dirtLayer };

            int res = td.alphamapResolution;
            float[,,] alphamaps = new float[res, res, 4];

            Vector3 terrainPos = terrain.transform.position;
            Vector3 terrainSize = td.size;

            // Collect prop positions for sand & walkway blending
            List<Vector2> sandCenters = new List<Vector2>();
            List<Vector2> benchCenters = new List<Vector2>();
            GameObject envGameplay = GameObject.Find("Environment_Gameplay");
            if (envGameplay != null)
            {
                foreach (Transform child in envGameplay.transform)
                {
                    Vector2 xz = new Vector2(child.position.x, child.position.z);
                    if (child.name.Contains("Arenero") || child.name.Contains("Columpios") || child.name.Contains("Resbalin"))
                    {
                        sandCenters.Add(xz);
                    }
                    else if (child.name.Contains("BancaParque"))
                    {
                        benchCenters.Add(xz);
                    }
                }
            }

            // Stone walkway polyline segments in world XZ
            Vector2[] pathPoints =
            {
                new Vector2(-28f, 9f),
                new Vector2(-13f, 9.5f),
                new Vector2(0f, 9.6f),
                new Vector2(14f, 9.2f),
                new Vector2(29f, 6.5f),
            };
            Vector2[] crossPathPoints =
            {
                new Vector2(0f, -8f),
                new Vector2(0f, 9.6f),
                new Vector2(0f, 22f),
                new Vector2(6f, 29f),
            };

            for (int y = 0; y < res; y++)
            {
                float normZ = (float)y / (res - 1);
                float worldZ = terrainPos.z + normZ * terrainSize.z;

                for (int x = 0; x < res; x++)
                {
                    float normX = (float)x / (res - 1);
                    float worldX = terrainPos.x + normX * terrainSize.x;
                    Vector2 p = new Vector2(worldX, worldZ);

                    float steepness = td.GetSteepness(normX, normZ);
                    float dirtWeight = Mathf.InverseLerp(11f, 28f, steepness) * 0.85f;

                    // Sand around sandboxes, swings, slides
                    float sandWeight = 0f;
                    foreach (Vector2 sc in sandCenters)
                    {
                        float d = Vector2.Distance(p, sc);
                        float w = SmoothFalloff(2.1f, 4.2f, d);
                        if (w > sandWeight) sandWeight = w;
                    }

                    // Central carousel plaza + stone paths + pads under benches and trash bin
                    float pathWeight = SmoothFalloff(4.0f, 5.8f, Vector2.Distance(p, new Vector2(0f, 9.6f)));
                    pathWeight = Mathf.Max(pathWeight, SmoothFalloff(2.8f, 4.2f, Vector2.Distance(p, new Vector2(30.5f, 6.0f))));
                    pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.6f, 2.8f, Vector2.Distance(p, new Vector2(-7.5f, 3.2f))));

                    for (int i = 0; i < pathPoints.Length - 1; i++)
                    {
                        float d = DistanceToSegment(p, pathPoints[i], pathPoints[i + 1]);
                        pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.4f, 2.6f, d));
                    }
                    for (int i = 0; i < crossPathPoints.Length - 1; i++)
                    {
                        float d = DistanceToSegment(p, crossPathPoints[i], crossPathPoints[i + 1]);
                        pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.3f, 2.4f, d));
                    }
                    foreach (Vector2 bc in benchCenters)
                    {
                        float d = Vector2.Distance(p, bc);
                        pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.2f, 2.2f, d) * 0.92f);
                    }

                    // Prevent paving on steep hills and let paths win cleanly where they meet grass
                    pathWeight *= 1f - Mathf.InverseLerp(8f, 16f, steepness);
                    sandWeight *= 1f - pathWeight * 0.65f;

                    float maxOverlay = Mathf.Clamp01(Mathf.Max(dirtWeight, Mathf.Max(sandWeight, pathWeight)));
                    float grassWeight = 1f - maxOverlay;
                    float sum = grassWeight + pathWeight + sandWeight + dirtWeight;
                    if (sum < 0.0001f)
                    {
                        grassWeight = 1f;
                        sum = 1f;
                    }

                    alphamaps[y, x, 0] = grassWeight / sum;
                    alphamaps[y, x, 1] = pathWeight / sum;
                    alphamaps[y, x, 2] = sandWeight / sum;
                    alphamaps[y, x, 3] = dirtWeight / sum;
                }
            }

            td.SetAlphamaps(0, 0, alphamaps);
            EditorUtility.SetDirty(td);
            Debug.Log("[Scenario2VisualBuilder] TerrainLayers asignadas y terreno pintado (cesped, senderos de piedra, arena y tierra en colinas).");
        }

        private static TerrainLayer CreateOrUpdateTerrainLayer(
            string layerName,
            string diffusePath,
            string normalPath,
            string maskPath,
            Vector2 tileSize,
            Color diffuseTint,
            float normalScale)
        {
            string layerPath = $"{TerrainLayersFolder}/{layerName}.terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer == null)
            {
                layer = new TerrainLayer { name = layerName };
                AssetDatabase.CreateAsset(layer, layerPath);
            }

            layer.diffuseTexture = LoadTex(diffusePath);
            layer.normalMapTexture = LoadTex(normalPath);
            layer.maskMapTexture = LoadTex(maskPath);
            layer.tileSize = tileSize;
            layer.tileOffset = Vector2.zero;
            layer.normalScale = normalScale;
            layer.diffuseRemapMax = diffuseTint;
            layer.diffuseRemapMin = Color.black;
            layer.metallic = 0f;
            layer.smoothness = 0.2f;

            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void EnsureTachoInScene()
        {
            GameObject envGameplay = GameObject.Find("Environment_Gameplay");
            if (envGameplay == null)
            {
                return;
            }

            foreach (Transform c in envGameplay.transform)
            {
                if (c.name.Contains("Prop_TachoParque"))
                {
                    return;
                }
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Scenery2PrefabsFolder}/Prop_TachoParque.prefab");
            if (prefab == null)
            {
                return;
            }

            GameObject tacho = (GameObject)PrefabUtility.InstantiatePrefab(prefab, envGameplay.scene);
            tacho.transform.SetParent(envGameplay.transform, true);
            Vector3 pos = new Vector3(-7.5f, SampleTerrainY(-7.5f, 3.2f), 3.2f);
            tacho.transform.position = pos;
            tacho.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            Debug.Log("[Scenario2VisualBuilder] Colocado Prop_TachoParque en Environment_Gameplay.");
        }

        private static void BuildParkDecor(Dictionary<string, Material> mats)
        {
            GameObject decorRoot = GameObject.Find("Environment_Decor");
            if (decorRoot == null)
            {
                decorRoot = new GameObject("Environment_Decor");
            }

            Transform existing = decorRoot.transform.Find("[Park_Visual_Decor]");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            GameObject container = new GameObject("[Park_Visual_Decor]");
            container.transform.SetParent(decorRoot.transform, false);

            EnsureFolder($"{MaterialsFolder}/Meshes");
            Mesh treeLeavesMesh = GetOrCreateFoliageShellMesh($"{MaterialsFolder}/Meshes/TreeLeavesCluster.asset", 136, 2, 2,
                new Vector3(0f, 3.85f, 0f), 1.05f, 1.88f, 0.65f, 1.05f, 101);
            Mesh bushLeavesMesh = GetOrCreateFoliageShellMesh($"{MaterialsFolder}/Meshes/BushLeavesCluster.asset", 48, 2, 2,
                new Vector3(0f, 0.56f, 0f), 0.50f, 0.92f, 0.38f, 0.58f, 202);
            Mesh grassTuftMesh = GetOrCreateGrassTuftMesh($"{MaterialsFolder}/Meshes/GrassTuft.asset", 3, 3);

            // Trees framing the playground perimeter and rolling background hills
            var treePlacements = new (Vector2 xz, float scale, bool lightFoliage, float yaw)[]
            {
                (new Vector2(-36f, 22f), 1.35f, false, 15f),
                (new Vector2(-38f, 34f), 1.55f, true, 75f),
                (new Vector2(-26f, 44f), 1.45f, false, 140f),
                (new Vector2(-10f, 48f), 1.65f, true, 210f),
                (new Vector2(10f, 49f), 1.50f, false, 35f),
                (new Vector2(26f, 46f), 1.60f, true, 165f),
                (new Vector2(39f, 34f), 1.45f, false, 290f),
                (new Vector2(38f, 18f), 1.30f, true, 55f),
                (new Vector2(-25f, -5f), 1.25f, false, 115f),
                (new Vector2(28f, -5f), 1.30f, true, 240f),
                (new Vector2(-35f, -9f), 1.40f, false, 195f),
                (new Vector2(37f, -9f), 1.40f, false, 320f),
            };

            for (int i = 0; i < treePlacements.Length; i++)
            {
                var t = treePlacements[i];
                float y = SampleTerrainY(t.xz.x, t.xz.y);
                CreateParkTree(
                    $"Arbol_Parque_{i + 1:00}",
                    new Vector3(t.xz.x, y, t.xz.y),
                    t.scale,
                    t.yaw,
                    mats["Corteza"],
                    t.lightFoliage ? mats["FollajeClaro"] : mats["FollajeVerde"],
                    mats["HojasArbol"],
                    treeLeavesMesh,
                    container.transform);
            }

            // Low leafy bushes near benches, path corners, and hill toes
            var bushPlacements = new (Vector2 xz, float scale, float yaw)[]
            {
                (new Vector2(-22.5f, 3.2f), 1.0f, 20f),
                (new Vector2(-22.0f, 17.5f), 1.1f, 80f),
                (new Vector2(24.0f, 17.2f), 1.0f, 140f),
                (new Vector2(24.2f, 0.2f), 1.15f, 210f),
                (new Vector2(-4.5f, 22.8f), 0.95f, 45f),
                (new Vector2(5.2f, 22.8f), 0.90f, 160f),
                (new Vector2(-19.5f, 41.5f), 1.35f, 260f),
                (new Vector2(0.5f, 42.5f), 1.40f, 10f),
                (new Vector2(21.5f, 41.5f), 1.30f, 125f),
                (new Vector2(-15.5f, 15.0f), 0.85f, 300f),
                (new Vector2(18.0f, 26.0f), 1.05f, 70f),
            };

            for (int i = 0; i < bushPlacements.Length; i++)
            {
                var b = bushPlacements[i];
                float y = SampleTerrainY(b.xz.x, b.xz.y);
                CreateBush(
                    $"Arbusto_Parque_{i + 1:00}",
                    new Vector3(b.xz.x, y, b.xz.y),
                    b.scale,
                    b.yaw,
                    i % 2 == 0 ? mats["FollajeVerde"] : mats["FollajeClaro"],
                    mats["HojasArbol"],
                    bushLeavesMesh,
                    container.transform);
            }

            // Grass tufts scattered around trees, benches, rocks, and park edges
            var rng = new System.Random(2026);
            int tuftIndex = 0;
            foreach (var t in treePlacements)
            {
                for (int k = 0; k < 3; k++)
                {
                    float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float dist = 1.1f + (float)rng.NextDouble() * 1.4f;
                    float gx = t.xz.x + Mathf.Cos(ang) * dist;
                    float gz = t.xz.y + Mathf.Sin(ang) * dist;
                    CreateGrassTuft($"Mata_Pasto_{++tuftIndex:00}", new Vector3(gx, SampleTerrainY(gx, gz), gz),
                        0.85f + (float)rng.NextDouble() * 0.55f, (float)rng.NextDouble() * 360f,
                        mats["PastoBriznas"], grassTuftMesh, container.transform);
                }
            }
            foreach (var b in bushPlacements)
            {
                float gx = b.xz.x + ((float)rng.NextDouble() - 0.5f) * 2.2f;
                float gz = b.xz.y + ((float)rng.NextDouble() - 0.5f) * 2.2f;
                CreateGrassTuft($"Mata_Pasto_{++tuftIndex:00}", new Vector3(gx, SampleTerrainY(gx, gz), gz),
                    0.8f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 360f,
                    mats["PastoBriznas"], grassTuftMesh, container.transform);
            }

            // Decorative boulders near hill bases
            var rockPlacements = new (Vector2 xz, Vector3 scale, float yaw)[]
            {
                (new Vector2(-30f, 40f), new Vector3(2.2f, 1.3f, 1.8f), 25f),
                (new Vector2(-6f, 44f), new Vector3(2.8f, 1.5f, 2.1f), 60f),
                (new Vector2(18f, 45f), new Vector3(2.5f, 1.4f, 1.9f), 115f),
                (new Vector2(34f, 27f), new Vector3(1.9f, 1.1f, 1.6f), 40f),
            };

            for (int i = 0; i < rockPlacements.Length; i++)
            {
                var r = rockPlacements[i];
                float y = SampleTerrainY(r.xz.x, r.xz.y);
                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.name = $"Roca_Decor_{i + 1:00}";
                rock.transform.SetParent(container.transform, false);
                rock.transform.position = new Vector3(r.xz.x, y + r.scale.y * 0.28f, r.xz.y);
                rock.transform.rotation = Quaternion.Euler(8f, r.yaw, 5f);
                rock.transform.localScale = r.scale;
                rock.GetComponent<MeshRenderer>().sharedMaterial = mats["Roca"];
            }

            // Park Lamp Posts along the central walkway borders
            Vector2[] lampPositions =
            {
                new Vector2(-15.5f, 7.0f),
                new Vector2(-5.2f, 12.2f),
                new Vector2(6.5f, 11.8f),
                new Vector2(23.5f, 4.5f),
            };

            for (int i = 0; i < lampPositions.Length; i++)
            {
                Vector2 lp = lampPositions[i];
                float y = SampleTerrainY(lp.x, lp.y);
                CreateLampPost(
                    $"Farol_Parque_{i + 1:00}",
                    new Vector3(lp.x, y, lp.y),
                    mats["HierroOscuro"],
                    mats["FarolLuz"],
                    container.transform);
            }
        }

        private static void CreateParkTree(
            string name,
            Vector3 pos,
            float scale,
            float yaw,
            Material barkMat,
            Material foliageCoreMat,
            Material leavesMat,
            Mesh leavesMesh,
            Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            // Main trunk + 3 natural branches
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Tronco";
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            trunk.transform.localRotation = Quaternion.Euler(2f, 0f, -2f);
            trunk.transform.localScale = new Vector3(0.46f, 1.65f, 0.46f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = barkMat;

            CreateBranch("Rama_A", new Vector3(-0.35f, 2.75f, 0.15f), new Vector3(12f, 15f, 34f), new Vector3(0.22f, 0.78f, 0.22f), barkMat, root.transform);
            CreateBranch("Rama_B", new Vector3(0.38f, 2.85f, -0.18f), new Vector3(-16f, -25f, -32f), new Vector3(0.20f, 0.72f, 0.20f), barkMat, root.transform);
            CreateBranch("Rama_C", new Vector3(0.05f, 2.95f, 0.35f), new Vector3(28f, 0f, 8f), new Vector3(0.18f, 0.65f, 0.18f), barkMat, root.transform);

            // Inner organic canopy volume + real AmbientCG LeafSet010 alpha-cutout leaves shell
            CreateFoliageBlob("Copa_Nuc_Principal", new Vector3(0f, 3.85f, 0f), new Vector3(2.15f, 1.75f, 2.15f), foliageCoreMat, root.transform);
            CreateFoliageBlob("Copa_Nuc_A", new Vector3(-0.85f, 3.45f, 0.45f), new Vector3(1.50f, 1.30f, 1.50f), foliageCoreMat, root.transform);
            CreateFoliageBlob("Copa_Nuc_B", new Vector3(0.85f, 3.55f, -0.45f), new Vector3(1.45f, 1.25f, 1.45f), foliageCoreMat, root.transform);
            CreateFoliageBlob("Copa_Nuc_Tope", new Vector3(0.08f, 4.55f, 0.08f), new Vector3(1.55f, 1.25f, 1.55f), foliageCoreMat, root.transform);

            if (leavesMesh != null && leavesMat != null)
            {
                GameObject leaves = new GameObject("Copa_Hojas_1K");
                leaves.transform.SetParent(root.transform, false);
                leaves.AddComponent<MeshFilter>().sharedMesh = leavesMesh;
                leaves.AddComponent<MeshRenderer>().sharedMaterial = leavesMat;
            }
        }

        private static void CreateBranch(string name, Vector3 localPos, Vector3 localEuler, Vector3 scale, Material barkMat, Transform parent)
        {
            GameObject branch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            branch.name = name;
            branch.transform.SetParent(parent, false);
            branch.transform.localPosition = localPos;
            branch.transform.localRotation = Quaternion.Euler(localEuler);
            branch.transform.localScale = scale;
            branch.GetComponent<MeshRenderer>().sharedMaterial = barkMat;
        }

        private static void CreateBush(
            string name,
            Vector3 pos,
            float scale,
            float yaw,
            Material foliageCoreMat,
            Material leavesMat,
            Mesh bushLeavesMesh,
            Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            CreateFoliageBlob("Masa_Centro", new Vector3(0f, 0.50f, 0f), new Vector3(1.30f, 0.95f, 1.25f), foliageCoreMat, root.transform);
            CreateFoliageBlob("Masa_Izq", new Vector3(-0.50f, 0.38f, 0.22f), new Vector3(0.85f, 0.72f, 0.85f), foliageCoreMat, root.transform);
            CreateFoliageBlob("Masa_Der", new Vector3(0.48f, 0.38f, -0.18f), new Vector3(0.82f, 0.70f, 0.82f), foliageCoreMat, root.transform);

            if (bushLeavesMesh != null && leavesMat != null)
            {
                GameObject leaves = new GameObject("Arbusto_Hojas_1K");
                leaves.transform.SetParent(root.transform, false);
                leaves.AddComponent<MeshFilter>().sharedMesh = bushLeavesMesh;
                leaves.AddComponent<MeshRenderer>().sharedMaterial = leavesMat;
            }
        }

        private static void CreateGrassTuft(string name, Vector3 pos, float scale, float yaw, Material mat, Mesh mesh, Transform parent)
        {
            if (mesh == null || mat == null) return;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Mesh GetOrCreateFoliageShellMesh(
            string assetPath,
            int quadCount,
            int cols,
            int rows,
            Vector3 center,
            float minRadius,
            float maxRadius,
            float minLeafSize,
            float maxLeafSize,
            int seed)
        {
            var verts = new List<Vector3>(quadCount * 4);
            var norms = new List<Vector3>(quadCount * 4);
            var uvs = new List<Vector2>(quadCount * 4);
            var tris = new List<int>(quadCount * 6);
            var rng = new System.Random(seed);

            for (int i = 0; i < quadCount; i++)
            {
                // Fibonacci sphere distribution + organic jitter
                float t = (i + 0.5f) / quadCount;
                float phi = Mathf.Acos(1f - 2f * t);
                float theta = Mathf.PI * (1f + Mathf.Sqrt(5f)) * i + ((float)rng.NextDouble() - 0.5f) * 0.45f;
                Vector3 dir = new Vector3(
                    Mathf.Sin(phi) * Mathf.Cos(theta),
                    Mathf.Cos(phi) * 0.82f,
                    Mathf.Sin(phi) * Mathf.Sin(theta)).normalized;

                float r = Mathf.Lerp(minRadius, maxRadius, (float)rng.NextDouble());
                Vector3 pos = center + dir * r;
                float size = Mathf.Lerp(minLeafSize, maxLeafSize, (float)rng.NextDouble());

                Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(
                    ((float)rng.NextDouble() - 0.5f) * 65f,
                    ((float)rng.NextDouble() - 0.5f) * 65f,
                    (float)rng.NextDouble() * 360f);

                int cell = i % (cols * rows);
                int cx = cell % cols;
                int cy = cell / cols;
                float u0 = (float)cx / cols + 0.02f;
                float u1 = (float)(cx + 1) / cols - 0.02f;
                float v0 = (float)cy / rows + 0.02f;
                float v1 = (float)(cy + 1) / rows - 0.02f;

                AddQuad(verts, norms, uvs, tris, pos, rot, size, size, u0, v0, u1, v1);
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh GetOrCreateGrassTuftMesh(string assetPath, int cols, int rows)
        {
            var verts = new List<Vector3>(24);
            var norms = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);

            for (int i = 0; i < 6; i++)
            {
                float yaw = i * 30f;
                Quaternion rot = Quaternion.Euler(10f, yaw, 0f);
                int cx = i % cols;
                int cy = (i / cols) % rows;
                float u0 = (float)cx / cols + 0.02f;
                float u1 = (float)(cx + 1) / cols - 0.02f;
                float v0 = (float)cy / rows + 0.02f;
                float v1 = (float)(cy + 1) / rows - 0.02f;

                AddQuad(verts, norms, uvs, tris, new Vector3(0f, 0.55f, 0f), rot, 1.25f, 1.25f, u0, v0, u1, v1);
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void AddQuad(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            Quaternion rot,
            float width,
            float height,
            float u0,
            float v0,
            float u1,
            float v1)
        {
            int start = verts.Count;
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            Vector3 n = (rot * Vector3.forward).normalized;

            verts.Add(center + rot * new Vector3(-hw, -hh, 0f));
            verts.Add(center + rot * new Vector3(hw, -hh, 0f));
            verts.Add(center + rot * new Vector3(hw, hh, 0f));
            verts.Add(center + rot * new Vector3(-hw, hh, 0f));

            norms.Add(n);
            norms.Add(n);
            norms.Add(n);
            norms.Add(n);

            uvs.Add(new Vector2(u0, v0));
            uvs.Add(new Vector2(u1, v0));
            uvs.Add(new Vector2(u1, v1));
            uvs.Add(new Vector2(u0, v1));

            tris.Add(start);
            tris.Add(start + 2);
            tris.Add(start + 1);
            tris.Add(start);
            tris.Add(start + 3);
            tris.Add(start + 2);
        }

        private static void CreateLampPost(string name, Vector3 pos, Material ironMat, Material glowMat, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            GameObject basePed = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePed.name = "Base";
            basePed.transform.SetParent(root.transform, false);
            basePed.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            basePed.transform.localScale = new Vector3(0.34f, 0.2f, 0.34f);
            basePed.GetComponent<MeshRenderer>().sharedMaterial = ironMat;

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Poste";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            pole.transform.localScale = new Vector3(0.12f, 1.5f, 0.12f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = ironMat;

            GameObject lantern = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lantern.name = "Foco";
            lantern.transform.SetParent(root.transform, false);
            lantern.transform.localPosition = new Vector3(0f, 3.12f, 0f);
            lantern.transform.localScale = new Vector3(0.40f, 0.46f, 0.40f);
            lantern.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "Sombrerete";
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, 3.38f, 0f);
            cap.transform.localScale = new Vector3(0.52f, 0.05f, 0.52f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = ironMat;
        }

        private static void CreateFoliageBlob(string name, Vector3 localPos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void PolishLightingAndFog()
        {
            // Keep fog disabled so URP uses cached base shader variants without extra FOG_EXP2 compilation overhead
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            DynamicGI.UpdateEnvironment();

            Light[] lights = Object.FindObjectsByType<Light>();
            foreach (Light light in lights)
            {
                if (light.type == LightType.Directional)
                {
                    light.shadows = LightShadows.Soft;
                    light.shadowStrength = 0.78f;
                }
            }

            GameObject decorRoot = GameObject.Find("Environment_Decor");
            if (decorRoot != null)
            {
                Transform decorContainer = decorRoot.transform.Find("[Park_Visual_Decor]");
                if (decorContainer != null && decorContainer.Find("Park_ReflectionProbe") == null)
                {
                    GameObject probeGo = new GameObject("Park_ReflectionProbe");
                    probeGo.transform.SetParent(decorContainer, false);
                    probeGo.transform.position = new Vector3(0f, 10f, 15f);
                    ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
                    probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                    probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
                    probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                    probe.size = new Vector3(110f, 45f, 120f);
                    probe.intensity = 1.15f;
                    probe.RenderProbe();
                }
            }
        }

        private static float SmoothFalloff(float innerRadius, float outerRadius, float dist)
        {
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(innerRadius, outerRadius, dist));
        }

        private static float SampleTerrainY(float worldX, float worldZ)
        {
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            if (terrain == null)
            {
                return 0f;
            }
            return terrain.SampleHeight(new Vector3(worldX, 0f, worldZ)) + terrain.transform.position.y;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + t * ab;
            return Vector2.Distance(p, proj);
        }

        private static Texture2D LoadTex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string folderName = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
#endif
