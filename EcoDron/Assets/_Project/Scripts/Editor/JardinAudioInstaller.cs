using EcoDron.Gameplay.Scenario02;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoDron.EditorTools
{
    /// <summary>Puts the Chapter 2 (Jardín) audio from Audio/SFX/jardin into levels 2.1, 2.2 and 2.3.</summary>
    public static class JardinAudioInstaller
    {
        private const string Root = "Assets/_Project/Audio/SFX/jardin/";
        private const string Scenes = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/";
        private const string HolderName = "[Audio_Jardin]";

        [MenuItem("EcoDron/Audio/Instalar audio del Jardín (niveles 2.1 - 2.3)")]
        public static void InstallAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previous = EditorSceneManager.GetActiveScene().path;

            ConfigureImport(Root + "Nivel_1/escenariojardinnivel1_canciondeambiente.mp3", true);
            ConfigureImport(Root + "Nivel_2/escenariojardinnivel2_canciondeambiente.mp3", true);
            ConfigureImport(Root + "Nivel_3/escenariojardinnivel3_sonidodeambiente.mp3", true);
            ConfigureImport(Root + "Nivel_1/escenariojardinnivel1_carrusel.mp3", false);
            ConfigureImport(Root + "Nivel_1/escenariojardinnivel1_columpio.mp3", false);
            ConfigureImport(Root + "Nivel_2/escenariojardinnivel2_grillos.mp3", false);
            ConfigureImport(Root + "Nivel_3/escenariojardinnivel3_vientos.mp3", false);

            Install("Level_2_1", a =>
            {
                a.music = Clip("Nivel_1/escenariojardinnivel1_canciondeambiente.mp3");
                a.musicVolume = 0.3f;
                a.swingLoop = Clip("Nivel_1/escenariojardinnivel1_columpio.mp3");
                a.carouselLoop = Clip("Nivel_1/escenariojardinnivel1_carrusel.mp3");
            });
            Install("Level_2_2", a =>
            {
                a.music = Clip("Nivel_2/escenariojardinnivel2_canciondeambiente.mp3");
                a.musicVolume = 0.35f;
                a.nightLoop = Clip("Nivel_2/escenariojardinnivel2_grillos.mp3");
            });
            Install("Level_2_3", a =>
            {
                a.music = Clip("Nivel_3/escenariojardinnivel3_sonidodeambiente.mp3");
                a.musicVolume = 0.35f;
                a.windClip = Clip("Nivel_3/escenariojardinnivel3_vientos.mp3");
            });

            if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
            Debug.Log("<b>[JardinAudio]</b> Audio del Jardín instalado en los niveles 2.1, 2.2 y 2.3.");
        }

        private static void Install(string sceneName, System.Action<JardinAmbienceAudio> configure)
        {
            var scene = EditorSceneManager.OpenScene(Scenes + sceneName + ".unity", OpenSceneMode.Single);
            GameObject holder = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == HolderName) holder = root;
            if (holder == null) holder = new GameObject(HolderName);

            var audio = holder.GetComponent<JardinAmbienceAudio>();
            if (audio == null) audio = holder.AddComponent<JardinAmbienceAudio>();
            configure(audio);
            EditorUtility.SetDirty(audio);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static AudioClip Clip(string relative)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + relative);
            if (clip == null) Debug.LogWarning("[JardinAudio] No se encontró " + Root + relative);
            return clip;
        }

        private static void ConfigureImport(string path, bool stream)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = stream ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = stream ? 0.6f : 0.7f;
            importer.defaultSampleSettings = s;
            importer.loadInBackground = stream;
            importer.SaveAndReimport();
        }
    }
}
