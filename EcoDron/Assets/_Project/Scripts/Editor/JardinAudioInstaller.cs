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

        private const string MusicRoot = "Assets/_Project/Audio/Music/";

        /// <summary>Background music for Chapter 1 (school) and Chapter 3 (river), using the same player as the Jardín.</summary>
        [MenuItem("EcoDron/Audio/Instalar música de los capítulos 1 y 3")]
        public static void InstallChapterMusic()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previous = EditorSceneManager.GetActiveScene().path;

            ConfigureImport(MusicRoot + "chapter1_music.ogg", true);
            ConfigureImport(MusicRoot + "chapter3_music.ogg", true);
            var cap1 = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicRoot + "chapter1_music.ogg");
            var cap3 = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicRoot + "chapter3_music.ogg");
            if (cap1 == null || cap3 == null)
            {
                Debug.LogError("[Música] Falta chapter1_music.ogg o chapter3_music.ogg en " + MusicRoot);
                return;
            }

            const string cap1Scenes = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/";
            const string cap3Scenes = "Assets/_Project/Scenes/Scenarios/Scenario_03_Rio/";
            // Chapter 1 already has room ambience, so the music sits a little lower.
            foreach (string level in new[] { "Level_1_1", "Level_1_2", "Level_1_3" })
                InstallAt(cap1Scenes + level + ".unity", "[Audio_Musica]", a => { a.music = cap1; a.musicVolume = 0.25f; });
            foreach (string level in new[] { "Level_3_1", "Level_3_2", "Level_3_3" })
                InstallAt(cap3Scenes + level + ".unity", "[Audio_Musica]", a => { a.music = cap3; a.musicVolume = 0.33f; });

            if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
            Debug.Log("<b>[Música]</b> Música instalada en los niveles 1.1-1.3 y 3.1-3.3.");
        }

        private static void Install(string sceneName, System.Action<JardinAmbienceAudio> configure)
        {
            InstallAt(Scenes + sceneName + ".unity", HolderName, configure);
        }

        private static void InstallAt(string scenePath, string holderName, System.Action<JardinAmbienceAudio> configure)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject holder = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == holderName) holder = root;
            if (holder == null) holder = new GameObject(holderName);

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
