using System.Collections;
using UnityEngine;

// Sky, sunlight, haze and surface textures. Empty slots get a generated stand-in.
public class PortScenery : MonoBehaviour
{
    public Material skybox;                       // optional HDRI sky material
    public Texture2D ground, dock, walls, water;  // optional photo textures
    public Texture2D waterNormal;
    Material sea;

    IEnumerator Start()
    {
        yield return null;   // wait for the warehouse to be built

        var sun = FindFirstObjectByType<Light>();
        if (sun)
        {
            sun.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            sun.color = new Color(1f, 0.94f, 0.83f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }
        if (!skybox)
        {
            skybox = new Material(Shader.Find("Skybox/Procedural"));
            skybox.SetFloat("_AtmosphereThickness", 0.85f);
            skybox.SetFloat("_Exposure", 1.15f);
        }
        RenderSettings.skybox = skybox;
        if (Camera.main) Camera.main.clearFlags = CameraClearFlags.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.7f, 0.79f, 0.86f);
        RenderSettings.fogStartDistance = 120f;
        RenderSettings.fogEndDistance = 350f;
        QualitySettings.shadowDistance = 220f;
        DynamicGI.UpdateEnvironment();

        var g = GameObject.Find("Ground");
        var w = GameObject.Find("Water");
        if (g) g.transform.localScale = new Vector3(30f, 1f, 30f);
        if (w)
        {
            w.transform.position = new Vector3(0f, -0.2f, 58f);
            w.transform.localScale = new Vector3(300f, 1f, 100f);
        }

        // PortRealism dresses the ground, dock and water itself when it is present.
        if (!FindFirstObjectByType<PortRealism>())
        {
            Paint(g, ground, new Color(0.45f, 0.45f, 0.43f), 60f, 60f, 0.1f);
            Paint(GameObject.Find("Dock"), dock, new Color(0.6f, 0.58f, 0.54f), 10f, 2f, 0.15f);
            sea = Paint(w, water, new Color(0.08f, 0.27f, 0.36f), 30f, 10f, 0.9f);
            if (sea && waterNormal)
            {
                sea.EnableKeyword("_NORMALMAP");
                sea.SetTexture("_BumpMap", waterNormal);
            }
        }
        foreach (var info in FindObjectsByType<PortObject>(FindObjectsSortMode.None))
            if (info.assetType == "Warehouse")
                foreach (var r in info.GetComponentsInChildren<Renderer>())
                    if (r.name == "Back" || r.name == "Left" || r.name == "Right")
                        Paint(r.gameObject, walls, new Color(0.55f, 0.6f, 0.65f), 4f, 2f, 0.3f);
    }

    static Material Paint(GameObject target, Texture2D photo, Color tint, float x, float y, float gloss)
    {
        if (!target) return null;
        var m = target.GetComponent<Renderer>().material;
        m.mainTexture = photo ? photo : Grain();
        m.color = photo ? Color.white : tint;
        m.mainTextureScale = new Vector2(x, y);
        m.SetFloat("_Glossiness", gloss);
        return m;
    }

    static Texture2D Grain()
    {
        var t = new Texture2D(128, 128);
        for (int x = 0; x < 128; x++)
            for (int y = 0; y < 128; y++)
            {
                float v = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.12f, y * 0.12f) + Random.Range(-0.06f, 0.06f);
                t.SetPixel(x, y, new Color(v, v, v));
            }
        t.Apply();
        return t;
    }

    void Update()
    {
        if (sea) sea.mainTextureOffset = new Vector2(Time.time * 0.02f, Time.time * 0.01f);
    }
}