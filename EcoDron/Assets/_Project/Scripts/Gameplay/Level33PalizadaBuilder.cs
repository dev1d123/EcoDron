using System.Collections.Generic;
using UnityEngine;

using EcoDron.Interaction;

[DefaultExecutionOrder(-100)]
public sealed class Level33PalizadaBuilder : MonoBehaviour
{
    public Material barkMaterial;
    public Material mossMaterial;
    public int seed = 3307;
    public GrabbableObject[] cargo;
    public MeshCollider westBank, eastBank;

    // Let the existing hook and tether take over as soon as the player grabs a load.
    void FixedUpdate()
    {
        foreach (var item in cargo)
            if (item && item.IsGrabbed && item.Rigidbody.isKinematic)
            {
                // The bag prefab locks Y. Release only this instance when picked up.
                item.Rigidbody.constraints &= ~RigidbodyConstraints.FreezePositionY;
                item.Rigidbody.isKinematic = false;
            }
    }

#if UNITY_EDITOR
    System.Random rng;
    float Noise() => (float)rng.NextDouble() * 2f - 1f;

    [ContextMenu("Rebuild Palizada")]
    public void Rebuild()
    {
        if (Application.isPlaying || gameObject.scene.name != "Level_3_3" ||
            !barkMaterial || !mossMaterial || !westBank || !eastBank || cargo.Length != 3) return;
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (!child.name.StartsWith("Palizada_Tronco_")) continue;
            foreach (var filter in child.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh && !UnityEditor.AssetDatabase.Contains(filter.sharedMesh))
                    DestroyImmediate(filter.sharedMesh);
            DestroyImmediate(child.gameObject);
        }
        rng = new System.Random(seed);
        Physics.SyncTransforms();
        BuildTrunk(1, new(-21,4.55f,-8.4f), new(12,4.16f,-5.4f), .76f, -.97f);
        BuildTrunk(2, new(21,4.68f,-6.9f), new(-12,4.65f,-.8f), .67f, 1.45f);
        BuildTrunk(3, new(21,4.95f,-1.2f), new(-6,5.4f,2.6f), .62f, .92f);
        BuildTrunk(4, new(-21,4.38f,-3.7f), new(6,4.04f,-6.1f), .56f, 1.2f);
        BuildTrunk(5, new(-21,4.45f,1.6f), new(-8,4.9f,-2.8f), .49f, 1.75f);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    static Transform Child(string label, Transform parent)
    {
        var t = new GameObject(label).transform;
        t.SetParent(parent, false);
        t.gameObject.tag = "Untagged";
        t.gameObject.layer = 0;
        return t;
    }

    void BuildTrunk(int number, Vector3 start, Vector3 end, float radius, float bend)
    {
        Transform root = Child($"Palizada_Tronco_{number:00}", transform);
        Vector3 mid = Vector3.Lerp(start, end, .42f) + new Vector3(0,.64f + Noise()*.3f,bend);
        var spine = SampleQuadratic(start, mid, end, 21);
        Tube("Fuste", root, spine, radius, radius*.37f, 9, .105f, true);

        for (int j = 0; j < 3; j++)
        {
            int k = 4 + j*6;
            var origin = spine[k];
            var tangent = (spine[k+1] - spine[k-1]).normalized;
            var side = Vector3.Cross(Vector3.up,tangent) * (j == 1 ? -1 : 1);
            Vector3 tip = origin + tangent*(2.7f + Noise()*.6f) + side*(1.4f + Noise()*.45f)
                         + Vector3.up*(1.05f + Noise()*.45f);
            tip.z = Mathf.Clamp(tip.z,-8.85f,2.94f);
            // Keep the three pickup approaches free of incidental branches.
            foreach (var load in cargo)
                if (Vector3.Distance(tip,load.transform.position) < 2f) tip.y = origin.y + .35f;
            Tube($"Rama_{j+1}", root, SampleQuadratic(origin,origin+tangent*1.05f,tip,8),
                radius*(.45f-j*.07f),.065f,6,.1f);
        }
        if (number <= 3) Support(root,spine,cargo[number-1]);

        float sign = Mathf.Sign(start.x);
        var bank = sign < 0 ? westBank : eastBank;
        for (int j = -1; j <= 1; j++)
        {
            var ray = new Ray(new Vector3(sign*(22.4f+Noise()*.6f),20,start.z+j*1.75f),Vector3.down);
            if (!bank.Raycast(ray,out var hit,40)) throw new System.InvalidOperationException("Root misses bank");
            Vector3 foot = hit.point - Vector3.up*.24f;
            var shoulder = Vector3.Lerp(spine[1],foot,.65f) + Vector3.up*.5f;
            Tube($"Raiz_{j+2}",root,SampleQuadratic(spine[1],shoulder,foot,7),.53f,.19f,6,.12f,false,true);
        }
    }

    void Support(Transform root, Vector3[] spine, GrabbableObject item)
    {
        var bounds = item.GetComponentInChildren<Collider>().bounds;
        Vector3 seat = new(bounds.center.x,bounds.min.y-.19f,bounds.center.z);
        int k = 1;
        while (k < spine.Length-2 && Mathf.Abs(spine[k].x-seat.x)>4.8f) k++;
        Vector3 tangent = (spine[k+1]-spine[k-1]).normalized;
        var along = Vector3.ProjectOnPlane(tangent,Vector3.up).normalized;
        var fork = new List<Vector3>(SampleQuadratic(spine[k],spine[k]+tangent*1.7f,
            seat-along*1.25f,9));
        fork.Add(seat-along*.65f);
        fork.Add(seat+along*.65f);
        fork.Add(seat+along*1.1f+Vector3.down*.12f);
        Tube("Rama_Apoyo",root,fork.ToArray(),.32f,.15f,8,.06f);
    }

    static Vector3[] SampleQuadratic(Vector3 a, Vector3 b, Vector3 c, int count)
    {
        var pts = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            float u = 1f - t;
            pts[i] = u * u * a + 2f * u * t * b + t * t * c;
        }
        return pts;
    }

    void Tube(string label, Transform parent, Vector3[] spine, float r0, float r1,
              int sides, float jitter, bool moss = false, bool buttress = false)
    {
        Transform part = Child(label,parent);
        var rings = new Vector3[spine.Length,sides];
        var bark = new List<Vector3>();
        var patches = new List<Vector3>();
        Vector3 right = Vector3.Cross(Vector3.up,spine[1]-spine[0]).normalized;
        for (int i=0; i<spine.Length; i++)
        {
            Vector3 axis = (spine[Mathf.Min(i+1,spine.Length-1)]-spine[Mathf.Max(0,i-1)]).normalized;
            right = Vector3.ProjectOnPlane(right,axis).normalized;
            Vector3 up = Vector3.Cross(axis,right);
            float r = Mathf.Lerp(r0,r1,i/(spine.Length-1f))*(1+jitter*.4f*Noise());
            for (int j=0; j<sides; j++)
            {
                float angle = j*2*Mathf.PI/sides;
                var radial = right*Mathf.Cos(angle)*(buttress?.44f:1) +
                             up*Mathf.Sin(angle)*(buttress?1.52f:1);
                float size = r*(1+jitter*Noise());
                if (label=="Rama_Apoyo" && i>=spine.Length-3) size=.178f;
                rings[i,j] = spine[i]+radial*size;
            }
        }

        void Face(Vector3 a,Vector3 b,Vector3 c,bool green)
        {
            bark.Add(a); bark.Add(b); bark.Add(c);
            Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
            if (!green || normal.y < .64f) return;
            Vector3 lift = normal*.012f;
            patches.Add(a+lift); patches.Add(b+lift); patches.Add(c+lift);
        }
        for (int j=0; j<sides; j++)
        {
            int next=(j+1)%sides;
            Face(spine[0],rings[0,next],rings[0,j],false);
            int last=spine.Length-1;
            Face(spine[last],rings[last,j],rings[last,next],false);
            for (int i=0; i<last; i++)
            {
                var a=rings[i,j]; var b=rings[i,next];
                var c=rings[i+1,next]; var d=rings[i+1,j];
                bool patch=moss && (i%5==1 || (i%5==2 && Noise()>.15f));
                Face(a,b,c,patch); Face(a,c,d,patch);
            }
        }
        var mesh = Bake(part,bark,barkMaterial);
        part.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        if (patches.Count>0) Bake(Child("Musgo",part),patches,mossMaterial);
    }

    static Mesh Bake(Transform part,List<Vector3> vertices, Material material)
    {
        var mesh = new Mesh { name=part.name+"_Faceted" };
        int[] indices = new int[vertices.Count];
        for (int i=0;i<indices.Length;i++) indices[i]=i;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var visual = Child("Visual_Placeholder",part);
        visual.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        visual.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        return mesh;
    }
#endif
}
