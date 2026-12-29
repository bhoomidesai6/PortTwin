using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Tap or click any object to see its live state and a live picture of it.
public class PortInspector : MonoBehaviour
{
    public ContainerTransferManager port;

    const int PhotoLayer = 31;
    PortObject selected;
    Camera photo;
    RenderTexture picture;
    readonly List<Renderer> lit = new List<Renderer>();
    Vector3 lastPosition;
    float speed;
    GUIStyle heading, caption, label, value, badge;
    readonly List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>();
    static readonly Color Card = new Color(0.07f, 0.1f, 0.15f, 0.94f);
    static readonly Color Muted = new Color(0.6f, 0.68f, 0.78f);

    float UiScale => Mathf.Max(0.6f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
    Rect Panel => new Rect(Screen.width / UiScale - 356f, 16f, 340f, 462f);

    void Start()
    {
        picture = new RenderTexture(600, 400, 16);
        photo = new GameObject("PhotoCamera").AddComponent<Camera>();
        photo.enabled = false;
        photo.targetTexture = picture;
        photo.clearFlags = CameraClearFlags.SolidColor;
        photo.backgroundColor = new Color(0.82f, 0.88f, 0.92f);
        photo.cullingMask = 1 << PhotoLayer;
        photo.fieldOfView = 30f;
    }

    void Update()
    {
        var pointer = Pointer.current;
        if (pointer == null || !pointer.press.wasPressedThisFrame || !Camera.main) return;

        Vector2 screen = pointer.position.ReadValue();
        Vector2 ui = new Vector2(screen.x, Screen.height - screen.y) / UiScale;
        if (PortDashboard.Covers(ui)) return;
        if (selected && Panel.Contains(ui)) return;

        Physics.SyncTransforms();
        if (!Physics.Raycast(Camera.main.ScreenPointToRay(screen), out var hit)) return;
        var found = hit.collider.GetComponentInParent<PortObject>();
        if (!found) return;
        selected = found;
        lastPosition = found.transform.position;
        speed = 0f;
    }

    void LateUpdate()
    {
        foreach (var r in lit) if (r) r.SetPropertyBlock(null);
        lit.Clear();
        if (!selected) return;

        if (Time.deltaTime > 0f)
            speed = Vector3.Distance(selected.transform.position, lastPosition) / Time.deltaTime;
        lastPosition = selected.transform.position;

        var renderers = selected.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        TakePicture(renderers);

        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(1f, 0.85f, 0.2f));
        foreach (var r in renderers) { r.SetPropertyBlock(tint); lit.Add(r); }
    }

    // Puts only the selected object on its own layer for one render, then restores it.
    void TakePicture(Renderer[] renderers)
    {
        var bounds = renderers[0].bounds;
        var layers = new int[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
            layers[i] = renderers[i].gameObject.layer;
            renderers[i].gameObject.layer = PhotoLayer;
        }
        float distance = bounds.extents.magnitude / Mathf.Sin(photo.fieldOfView * 0.5f * Mathf.Deg2Rad);
        photo.transform.position = bounds.center + new Vector3(0.8f, 0.6f, 1f).normalized * distance;
        photo.transform.LookAt(bounds.center);
        photo.Render();
        for (int i = 0; i < renderers.Length; i++) renderers[i].gameObject.layer = layers[i];
    }

    void OnGUI()
    {
        GUI.matrix = Matrix4x4.Scale(new Vector3(UiScale, UiScale, 1f));
        if (heading == null)
        {
            heading = Style(24, Color.white, FontStyle.Bold);
            caption = Style(12, Muted, FontStyle.Bold);
            label = Style(15, Muted, FontStyle.Normal);
            value = Style(15, Color.white, FontStyle.Bold);
            value.alignment = TextAnchor.MiddleRight;
            badge = Style(12, Color.white, FontStyle.Bold);
            badge.alignment = TextAnchor.MiddleCenter;
        }
        if (!selected)
        {
            Fill(new Rect(180f, 16f, 250f, 36f), Card, 18f);
            GUI.Label(new Rect(198f, 23f, 230f, 24f), "Tap any object to inspect", label);
            return;
        }

        rows.Clear();
        string badgeText = port.Describe(selected, rows, out bool loaded);
        rows.Add(new KeyValuePair<string, string>("Activity", selected.status));
        rows.Add(new KeyValuePair<string, string>("Location", selected.location));
        rows.Add(new KeyValuePair<string, string>("Speed", speed.ToString("0.0") + " m/s"));

        Rect p = Panel;
        Fill(p, Card, 16f);
        float x = p.x + 20f, width = p.width - 40f;
        GUI.Label(new Rect(x, p.y + 16f, width, 18f), selected.assetType.ToUpper(), caption);
        Fill(new Rect(p.x + 8f, p.y + 20f, 5f, 44f), port.Accent(selected), 2f);
        GUI.Label(new Rect(x, p.y + 32f, 170f, 32f), selected.assetID, heading);

        Rect pill = new Rect(p.xMax - 164f, p.y + 36f, 102f, 24f);
        Fill(pill, loaded ? new Color(0.1f, 0.6f, 0.4f) : new Color(0.35f, 0.4f, 0.47f), 12f);
        GUI.Label(pill, badgeText, badge);
        Rect close = new Rect(p.xMax - 48f, p.y + 34f, 28f, 28f);
        Fill(close, new Color(1f, 1f, 1f, 0.1f), 14f);
        if (GUI.Button(close, "×", badge)) selected = null;

        GUI.DrawTexture(new Rect(x, p.y + 76f, width, width * 2f / 3f), picture, ScaleMode.StretchToFill, false, 0f, Color.white, 0f, 10f);

        float y = p.y + 88f + width * 2f / 3f;
        foreach (var row in rows)
        {
            Fill(new Rect(x, y, width, 1f), new Color(1f, 1f, 1f, 0.08f), 0f);
            GUI.Label(new Rect(x, y + 6f, 130f, 22f), row.Key, label);
            GUI.Label(new Rect(x + 120f, y + 6f, width - 120f, 22f), row.Value, value);
            y += 32f;
        }
    }

    static void Fill(Rect r, Color color, float radius) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);

    static GUIStyle Style(int size, Color color, FontStyle weight)
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, wordWrap = false, padding = new RectOffset() };
        s.normal.textColor = s.hover.textColor = s.active.textColor = color;
        return s;
    }

    void OnDestroy()
    {
        if (picture) picture.Release();
    }
}