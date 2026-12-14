using System;
using UnityEngine;
using TMPro;

namespace EcoDron.Narrativa
{
    public sealed class EcoDronStoryCatalog : ScriptableObject
    {
        public TextAsset historia;
        public TMP_FontAsset regular, bold;
        public string[] ids;
        public Sprite[] sprites;

        public bool TryGetScene(int id, out StoryScene scene)
        {
            scene = null;
            if (!historia || !regular || !bold || ids?.Length != 15 || sprites?.Length != 15)
                return false;
            var data = JsonUtility.FromJson<StoryData>(historia.text);
            if (data?.escenas?.Length != 4 || data.recursos?.Length != 15) return false;
            foreach (var image in data.recursos)
                if (image == null || !Get(image.id)) return false;
            scene = Array.Find(data.escenas, item => item != null && item.id == id);
            return scene?.pasos != null && scene.pasos.Length > 0 &&
                Array.TrueForAll(scene.pasos, step => step != null && !string.IsNullOrEmpty(step.texto));
        }

        public Sprite Get(string id)
        {
            if (string.IsNullOrEmpty(id) || ids == null || sprites == null) return null;
            int k = Array.IndexOf(ids, id);
            return k < 0 || k >= sprites.Length ? null : sprites[k];
        }
    }

    [Serializable] public class StoryData { public StoryImage[] recursos; public StoryScene[] escenas; }
    [Serializable] public class StoryImage { public string id, ruta; }
    [Serializable] public class StoryScene { public int id; public string titulo, momento; public StoryStep[] pasos; }
    [Serializable] public class StoryStep { public string fondo, izq, der, voz, texto, rotulo; }
}
