using UnityEngine;

namespace EcoDron.Gameplay
{
    public class RiverWaterFlow : MonoBehaviour
    {
        public Vector2 scrollSpeed = new Vector2(0.1f, 0.05f);
        public float waveAmplitude = 0.05f;
        public float waveFrequency = 2.0f;

        private Renderer rend;
        private MeshFilter meshFilter;
        private Vector3[] baseVertices;
        private Material mat;

        void Start()
        {
            rend = GetComponent<Renderer>();
            if (rend != null)
            {
                mat = rend.material;
            }
            meshFilter = GetComponent<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                baseVertices = meshFilter.sharedMesh.vertices;
            }
        }

        void Update()
        {
            if (mat != null)
            {
                Vector2 offset = scrollSpeed * Time.time;
                mat.mainTextureOffset = offset;
            }

            if (meshFilter != null && baseVertices != null)
            {
                Mesh mesh = meshFilter.mesh;
                Vector3[] vertices = new Vector3[baseVertices.Length];
                float time = Time.time * waveFrequency;

                for (int i = 0; i < baseVertices.Length; i++)
                {
                    Vector3 v = baseVertices[i];
                    float wave = Mathf.Sin(v.x * 0.5f + time) * Mathf.Cos(v.z * 0.5f + time) * waveAmplitude;
                    v.y = baseVertices[i].y + wave;
                    vertices[i] = v;
                }
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
            }
        }
    }
}
