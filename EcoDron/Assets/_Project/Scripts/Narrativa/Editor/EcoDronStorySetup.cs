using UnityEditor;
using UnityEngine;
using TMPro;
using System.Collections.Generic;

namespace EcoDron.Narrativa
{
    public static class EcoDronStorySetup
    {
        const string Root = "Assets/_Project/Narrativa/";
        const string Folder = Root + "Resources";
        const string Path = Folder + "/EcoDronStoryCatalog.asset";

        [MenuItem("EcoDron/Narrativa/Preparar HUD y recursos")]
        public static void Prepare()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"Historia.json");
            if (!json) throw new System.IO.FileNotFoundException(Root+"Historia.json");
            var data = JsonUtility.FromJson<StoryData>(json.text);
            if (data?.escenas == null || data.escenas.Length != 4 || data.recursos == null || data.recursos.Length != 15)
                throw new System.Exception("Revisa el formato de Historia.json.");
            var ids = new List<string>();
            var sprites = new List<Sprite>();
            foreach (var file in data.recursos)
            {
                var path = Root + file.ruta;
                if (ids.Contains(file.id)) throw new System.Exception("ID duplicado " + file.id);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!ti) throw new System.IO.FileNotFoundException(path);
                if (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single ||
                    ti.mipmapEnabled || !ti.alphaIsTransparency || ti.maxTextureSize < 4096 || ti.npotScale != TextureImporterNPOTScale.None)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.maxTextureSize = 4096;
                    ti.SaveAndReimport();
                }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (!sprite) throw new System.Exception("No se pudo importar " + path);
                ids.Add(file.id);
                sprites.Add(sprite);
            }
            foreach (var scene in data.escenas)
                foreach (var step in scene.pasos)
                    foreach (string key in new[] {step.izq,step.der,step.fondo})
                        if (!string.IsNullOrEmpty(key) && key!="Negro" && key!="Comparar" && key!="Proyectar" && !ids.Contains(key))
                            throw new System.Exception("Imagen sin identificar " + key);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root.TrimEnd('/'),"Resources");
            var catalog = AssetDatabase.LoadAssetAtPath<EcoDronStoryCatalog>(Path);
            if (!catalog)
            {
                catalog = ScriptableObject.CreateInstance<EcoDronStoryCatalog>();
                AssetDatabase.CreateAsset(catalog,Path);
            }
            catalog.historia = json;
            catalog.ids = ids.ToArray();
            catalog.sprites = sprites.ToArray();
            catalog.regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/TrebuchetMS_Regular SDF.asset");
            catalog.bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/TrebuchetMS_Bold SDF.asset");
            for (int id = 1; id <= 4; id++)
                if (!catalog.TryGetScene(id, out _))
                    throw new System.Exception($"Revisa la secuencia {id}, sus imágenes y las fuentes Trebuchet MS.");
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            Debug.Log("EcoDron · Catálogo de la novela preparado. 15 imágenes y 4 secuencias.");
        }
    }
}
