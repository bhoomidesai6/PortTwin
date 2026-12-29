using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;


[DefaultExecutionOrder(-100)]
public class PortRealism : MonoBehaviour
{
    public static Texture2D Skin;          // ribbed container-panel texture, used by the yard stacks

    [Header("Switches")]
    public bool quayDetails = true;//, lightMasts = true, realisticWater = false, drawRoads = true ,dressGround = false,

    [Header("Look")]
    public Color craneColour = new Color(0.07f, 0.47f, 0.42f);
    public Color spreaderColour = new Color(0.95f, 0.74f, 0.08f);
    public float waveHeight = 0.12f, waveLength = 12f, puddleAmount = 0.62f, roadWidth = 5f;

    ContainerTransferManager port;
    Material asphalt, white, yellow, metal, rubber, lamp;
    Transform root;

    void Awake() { Skin = MakeSkin(); }

    void Start() { StartCoroutine(Dress()); }

    IEnumerator Dress()
    {
        yield return null;
        yield return null;      // let the manager and PortScenery finish building first
        port = FindFirstObjectByType<ContainerTransferManager>();
        if (port == null || port.Lanes.Count == 0) yield break;

        root = new GameObject("Port Details").transform;
        Texture2D grain = MakeGrain();
        asphalt = Surface(new Color(0.13f, 0.13f, 0.14f), 0.25f);
        white = Surface(new Color(0.9f, 0.9f, 0.88f), 0.2f);
        yellow = Surface(new Color(0.95f, 0.75f, 0.1f), 0.2f);
        metal = Surface(new Color(0.22f, 0.24f, 0.26f), 0.4f);
        rubber = Surface(new Color(0.04f, 0.04f, 0.04f), 0.1f);
        lamp = Surface(new Color(1f, 0.93f, 0.75f), 0.3f);
        lamp.EnableKeyword("_EMISSION");
        lamp.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.7f) * 1.6f);

        //if (dressGround) Ground(grain);
        DressConcrete("Dock");
        DressConcrete("Dock (1)");
        //if (drawRoads) Roads();
        if (quayDetails) Quay();
        //if (lightMasts) Masts();
        //if (realisticWater) Ocean();
        StaticBatchingUtility.Combine(root.gameObject);
    }

    // ---- ground and concrete ----

    //void Ground(Texture2D grain)
    //{
    //    var g = GameObject.Find("Ground");
    //    if (!g) return;
    //    g.transform.localScale = new Vector3(30f, 1f, 30f);
    //    var m = new Material(Shader.Find("Standard"));
    //    m.mainTexture = MakeGroundMacro();
    //    m.SetFloat("_SmoothnessTextureChannel", 1f);                 // smoothness from the albedo alpha: puddles shine
    //    m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
    //    m.SetFloat("_Metallic", 0f);
    //    m.EnableKeyword("_DETAIL_MULX2");                            // fine asphalt grain on top
    //    m.SetTexture("_DetailAlbedoMap", grain);
    //    m.SetTextureScale("_DetailAlbedoMap", new Vector2(280f, 280f));
    //    g.GetComponent<Renderer>().material = m;
    //}

    void DressConcrete(string objectName)
    {
        var o = GameObject.Find(objectName);
        if (!o) return;
        var m = new Material(Shader.Find("Standard"));
        m.mainTexture = MakeSlab();
        m.mainTextureScale = new Vector2(o.transform.localScale.x / 5f, o.transform.localScale.z / 5f);   // 5 m slabs
        m.SetFloat("_Glossiness", 0.15f);
        o.GetComponent<Renderer>().material = m;
    }

    // ---- roads, quay details, masts ----

    //void Roads()
    //{
    //    foreach (var l in port.Lanes)
    //    {
    //        Vector3 near = l.depots[0].shed.position, far = l.depots[1].shed.position;
    //        float stopNear = near.z + 10.9f, stopFar = far.z + 10.9f, crossFar = stopFar + 3.5f;
    //        float x0 = Mathf.Min(near.x, Mathf.Min(l.roadX, l.truckHome.x)), x1 = Mathf.Max(near.x, Mathf.Max(l.roadX, l.truckHome.x));
    //        Road(new Vector3(x0, 0f, 0f), new Vector3(x1, 0f, 0f));                           // quay road
    //        Road(new Vector3(l.roadX, 0f, 0f), new Vector3(l.roadX, 0f, crossFar));           // road to the far warehouse
    //        Road(new Vector3(l.roadX, 0f, crossFar), new Vector3(far.x, 0f, crossFar));
    //        Road(new Vector3(near.x, 0f, 0f), new Vector3(near.x, 0f, stopNear - 4.5f));      // spur to each yard
    //        Road(new Vector3(far.x, 0f, crossFar), new Vector3(far.x, 0f, stopFar - 4.5f));
    //    }
    //}

    // Asphalt strip with white edge lines and a dashed yellow centre line. Ends are extended so corners join.
    //void Road(Vector3 a, Vector3 b)
    //{
    //    Vector3 dir = (b - a).normalized;
    //    a -= dir * roadWidth / 2f;
    //    b += dir * roadWidth / 2f;
    //    Slab(a, b, roadWidth, 0.03f, 0.04f, asphalt);
    //    Vector3 side = Vector3.Cross(Vector3.up, dir) * (roadWidth / 2f - 0.25f);
    //    Slab(a + side, b + side, 0.12f, 0.056f, 0.012f, white);
    //    Slab(a - side, b - side, 0.12f, 0.056f, 0.012f, white);
    //    float length = Vector3.Distance(a, b);
    //    for (float d = 1f; d + 1.6f < length; d += 3.2f)
    //        Slab(a + dir * d, a + dir * (d + 1.6f), 0.14f, 0.056f, 0.012f, yellow);
    //}

    void Quay()
    {
        var dock = GameObject.Find("Dock");
        if (!dock) return;
        Bounds b = dock.GetComponent<Renderer>().bounds;
        float top = b.max.y;
        Slab(new Vector3(b.min.x + 0.3f, 0f, b.max.z - 0.4f), new Vector3(b.max.x - 0.3f, 0f, b.max.z - 0.4f), 0.45f, top + 0.012f, 0.02f, yellow);
        for (float x = b.min.x + 3f; x < b.max.x - 2f; x += 7f)
        {
            Post(PrimitiveType.Cylinder, new Vector3(x, top + 0.25f, b.max.z - 1.1f), new Vector3(0.55f, 0.25f, 0.55f), metal);   // bollard
            Post(PrimitiveType.Cylinder, new Vector3(x + 3.5f, top - 0.5f, b.max.z + 0.12f), new Vector3(0.4f, 0.45f, 0.4f), rubber);   // fender
        }
    }

    //void Masts()
    //{
    //    foreach (var l in port.Lanes)
    //        foreach (var d in l.depots)
    //            foreach (float sx in new[] { -6.3f, 6.3f })
    //            {
    //                Vector3 p = d.shed.position + new Vector3(sx, 0f, -5.2f);   // behind the yard, clear of every route
    //                Post(PrimitiveType.Cylinder, p + Vector3.up * 6f, new Vector3(0.25f, 6f, 0.25f), metal);
    //                Post(PrimitiveType.Cube, p + Vector3.up * 12.1f, new Vector3(1.6f, 0.3f, 0.7f), lamp);
    //            }
    //}

    

    // Keeps the model's own light and dark parts but swaps the hue.
    static void Recolour(Renderer r, Color baseColour)
    {
        var mats = r.materials;
        foreach (var m in mats)
        {
            float lum = m.HasProperty("_Color") ? m.color.grayscale : 0.8f;
            Color c = baseColour * Mathf.Lerp(0.55f, 1.15f, lum);
            c.a = 1f;
            m.color = c;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.45f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.45f);
        }
        r.materials = mats;
    }

    // ---- ocean ----

    //void Ocean()
    //{
    //    var shader = Shader.Find("Port/Water");
    //    //if (!shader) { Debug.LogWarning("PortRealism: shader 'Port/Water' not found. Put PortWater.shader in Assets. Keeping the old water."); return; }
    //    var old = GameObject.Find("Water");
    //    float top = old ? old.GetComponent<Renderer>().bounds.max.y : 0.3f;
    //    var dock = GameObject.Find("Dock");
    //    float front = dock ? dock.GetComponent<Renderer>().bounds.max.z : 8.5f;

    //    var near = new Material(shader);
    //    //near.SetFloat("_WaveHeight", waveHeight);
    //    //near.SetFloat("_WaveLength", waveLength);
    //    //near.SetFloat("_ShoreZ", front);
    //    //var far = new Material(near);
    //    //far.SetFloat("_WaveHeight", 0f);

    //    var surface = new GameObject("Ocean");
    //    surface.transform.position = new Vector3(0f, top, 0f);
    //    surface.AddComponent<MeshFilter>().mesh = Grid(-170f, 170f, front + 0.02f, 150f, 300, 130);
    //    var mr = surface.AddComponent<MeshRenderer>();
    //    mr.sharedMaterial = near;
    //    mr.shadowCastingMode = ShadowCastingMode.Off;

    //    // A flat sheet carries the sea out to the horizon, just under the waves and above the ground.
    //    var horizon = GameObject.CreatePrimitive(PrimitiveType.Quad);
    //    horizon.name = "Ocean Horizon";
    //    Destroy(horizon.GetComponent<Collider>());
    //    horizon.transform.SetPositionAndRotation(new Vector3(0f, 0.02f, front + 1000f), Quaternion.Euler(90f, 0f, 0f));
    //    horizon.transform.localScale = new Vector3(2000f, 2000f, 1f);
    //    var hr = horizon.GetComponent<Renderer>();
    //    //hr.sharedMaterial = far;
    //    hr.shadowCastingMode = ShadowCastingMode.Off;

    //    //if (old) old.GetComponent<Renderer>().enabled = false;
    //}

    static Mesh Grid(float x0, float x1, float z0, float z1, int nx, int nz)
    {
        int count = (nx + 1) * (nz + 1);
        var vertices = new Vector3[count];
        var normals = new Vector3[count];
        var tangents = new Vector4[count];
        var uv = new Vector2[count];
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                int k = j * (nx + 1) + i;
                vertices[k] = new Vector3(Mathf.Lerp(x0, x1, i / (float)nx), 0f, Mathf.Lerp(z0, z1, j / (float)nz));
                normals[k] = Vector3.up;
                tangents[k] = new Vector4(1f, 0f, 0f, 1f);
                uv[k] = new Vector2(i / (float)nx, j / (float)nz);
            }
        var triangles = new int[nx * nz * 6];
        int t = 0;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
            }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = vertices, normals = normals, tangents = tangents, uv = uv, triangles = triangles };
        mesh.bounds = new Bounds(new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f), new Vector3(x1 - x0, 4f, z1 - z0));
        return mesh;
    }

    // ---- small builders ----

    static Material Surface(Color c, float smoothness)
    {
        var m = new Material(Shader.Find("Standard")) { color = c };
        m.SetFloat("_Glossiness", smoothness);
        m.SetFloat("_Metallic", 0f);
        return m;
    }

    // Flat strip from a to b (x and z only) at height y.
    void Slab(Vector3 a, Vector3 b, float width, float y, float thickness, Material m)
    {
        Vector3 d = b - a;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) return;
        var t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        Destroy(t.GetComponent<Collider>());
        t.SetParent(root, false);
        t.position = new Vector3((a.x + b.x) / 2f, y, (a.z + b.z) / 2f);
        t.rotation = Quaternion.LookRotation(d);
        t.localScale = new Vector3(width, thickness, d.magnitude);
        t.GetComponent<Renderer>().sharedMaterial = m;
    }

    void Post(PrimitiveType shape, Vector3 position, Vector3 scale, Material m)
    {
        var t = GameObject.CreatePrimitive(shape).transform;
        Destroy(t.GetComponent<Collider>());
        t.SetParent(root, false);
        t.position = position;
        t.localScale = scale;
        t.GetComponent<Renderer>().sharedMaterial = m;
    }

    // ---- generated textures ----

    // Wet, stained asphalt. The alpha channel is smoothness, so puddles reflect the sky.
    Texture2D MakeGroundMacro()
    {
        const int N = 1024;
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float broad = Mathf.PerlinNoise(x * 0.008f, y * 0.008f), fine = Mathf.PerlinNoise(x * 0.045f + 30f, y * 0.045f + 30f);
                float v = 0.30f + 0.12f * (broad - 0.5f) + 0.06f * (fine - 0.5f);
                float p = Mathf.PerlinNoise(x * 0.018f + 80f, y * 0.018f + 80f);
                float puddle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(puddleAmount, puddleAmount + 0.08f, p));
                v *= 1f - 0.35f * puddle;
                px[y * N + x] = new Color32((byte)(v * 255f), (byte)(v * 247f), (byte)(v * 235f), (byte)(Mathf.Lerp(0.12f, 0.92f, puddle) * 255f));
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 8;
        return tex;
    }

    // Neutral speckle (mid grey is "no change") that tiles without seams.
    static Texture2D MakeGrain()
    {
        const int N = 128;
        var px = new Color32[N * N];
        for (int i = 0; i < px.Length; i++)
        {
            byte g = (byte)((0.5f + (Random.value - 0.5f) * 0.3f) * 255f);
            px[i] = new Color32(g, g, g, 255);
        }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Repeat;
        return tex;
    }

    // Concrete slab with darker joints round the edge, so tiling shows 5 m slabs.
    static Texture2D MakeSlab()
    {
        const int N = 256;
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float v = 0.55f + 0.08f * (Mathf.PerlinNoise(x * 0.03f, y * 0.03f) - 0.5f) + (Random.value - 0.5f) * 0.03f;
                int edge = Mathf.Min(Mathf.Min(x, N - 1 - x), Mathf.Min(y, N - 1 - y));
                if (edge < 3) v *= 0.6f;
                byte g = (byte)(Mathf.Clamp01(v) * 255f);
                px[y * N + x] = new Color32(g, g, (byte)(g * 0.97f), 255);
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 8;
        return tex;
    }

    // Grey ribbed panel with worn edges and grime at the bottom. It is tinted by each material's colour.
    static Texture2D MakeSkin()
    {
        const int N = 128;
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float shade = 0.8f + 0.2f * (0.5f + 0.5f * Mathf.Cos(u * Mathf.PI * 20f));
                shade *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) / 0.06f));
                shade *= Mathf.Lerp(0.82f, 1.04f, Mathf.PerlinNoise(u * 6f, v * 6f));
                if (v < 0.12f) shade *= Mathf.Lerp(0.7f, 1f, v / 0.12f);
                byte g = (byte)(Mathf.Clamp01(shade) * 255f);
                px[y * N + x] = new Color32(g, g, g, 255);
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 4;
        return tex;
    }
}
