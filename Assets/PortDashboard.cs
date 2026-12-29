using System.Collections.Generic;
using UnityEngine;

// Full-screen live dashboard. Everything shown is read from the running simulation.
public class PortDashboard : MonoBehaviour
{
    public ContainerTransferManager port;

    public static bool IsOpen;
    public static readonly Rect ButtonRect = new Rect(16f, 16f, 170f, 44f);
    public static bool Covers(Vector2 uiPoint) => IsOpen || ButtonRect.Contains(uiPoint);//Whether the pointer is inside the button rectangle
    //becomes true if the dashboard is open or if the pointer is on the button
    static readonly Color PanelBg = new Color(0.025f, 0.055f, 0.12f, 0.99f), CardBg = new Color(0.075f, 0.14f, 0.25f, 0.96f),
        Rule = new Color(0.48f, 0.68f, 0.88f, 0.3f), Muted = new Color(0.76f, 0.84f, 0.93f), Good = new Color(0.24f, 0.9f, 0.58f),
        Warn = new Color(1f, 0.69f, 0.13f), Cyan = new Color(0.22f, 0.75f, 1f), Orange = new Color(1f, 0.48f, 0.24f),
        Track = new Color(1f, 1f, 1f, 0.1f);

    GUIStyle titleStyle, cardTitle, body, value, kpiValue, kpiLabel, tiny, centred;
    float Scale => Mathf.Max(0.6f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));

    void Start() { IsOpen = false; }//when the game starts, the dashboard is hidden

    void OnGUI()//Draws and handles the components that immideatly appear in the frame
    {
        if (port == null || port.Lanes.Count == 0) return;
        if (titleStyle == null) MakeStyles();
        GUI.depth = -10;//to show the dashboard on top of all other elements
        float s = Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        if (!IsOpen)
        {
            Fill(ButtonRect, new Color(0.1f, 0.35f, 0.75f, 0.95f), 19f);//draws rectangle
            Lbl(ButtonRect, "Dashboard", centred);//label for the same
            if (GUI.Button(ButtonRect, GUIContent.none, GUIStyle.none)) IsOpen = true;//makes an invisible clickable button over the rectangle
            return;
        }
        // Design space is 1280 x 720, centred on whatever the screen is.
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280f * s) / 2f, (Screen.height - 720f * s) / 2f, 0f), Quaternion.identity, new Vector3(s, s, 1f));
        Draw();
    }

    void Draw()
    {
        var lanes = port.Lanes;//stores the lanes of the port, contains info about the gameobjects
        var stats = port.stats;
        Rect p = new Rect(20f, 14f, 1240f, 692f);//(x,y,width,height)
        Fill(new Rect(p.x + 5f, p.y + 6f, p.width, p.height), new Color(0f, 0f, 0f, 0.28f), 16f);//(rectangle, color, roounded corners)
        Fill(p, PanelBg, 14f);
        Fill(new Rect(p.x + 18f, p.y + 48f, p.width - 36f, 2f), new Color(0.22f, 0.68f, 0.96f, 0.8f), 1f);
        Lbl(new Rect(p.x + 22f, p.y + 8f, 650f, 38f), "PORT OPERATIONS DASHBOARD", titleStyle);//(where to display, string, style)
        float t = Time.timeSinceLevelLoad;//time since scene was loaded
        var live = Color.Lerp(Good, new Color(0.1f, 0.4f, 0.25f), Mathf.PingPong(Time.time, 1f));
        //color.lerp()- the color gradually changes from one to another
        // mathf.pingpong()- the number repeatedly increases
        Fill(new Rect(p.xMax - 262f, p.y + 22f, 10f, 10f), live, 5f);
        Lbl(new Rect(p.xMax - 246f, p.y + 15f, 190f, 24f), "LIVE   " + Mathf.FloorToInt(t / 60f).ToString("00") + ":" + Mathf.FloorToInt(t % 60f).ToString("00"), body);
        // creates rectangle for label, string= live + time elapsed, style)
        Rect close = new Rect(p.xMax - 50f, p.y + 12f, 32f, 32f);
        Fill(close, new Color(1f, 1f, 1f, 0.12f), 16f);
        Lbl(close, "×", centred);
        if (GUI.Button(close, GUIContent.none, GUIStyle.none)) IsOpen = false;

        // Live counts
        int berths = 0, tugs = 0, waiting = 0, pushing = 0, towing = 0, unloaded = 0, stored = 0, transit = 0, cranesBusy = 0, nearFull = 0, onward = 0, assists = 0;
        int[] yardUsed = new int[lanes.Count];
        foreach (var l in lanes)//lanes=[portA, portB]
        {//l=portA
            if (Vector3.Distance(l.ship.position, l.berth) < 0.2f) berths++;//Distance=(pos1,pos2)= calculates distance
            if (l.mode != ContainerTransferManager.TugMode.Idle) tugs++;//if not idle
            if (l.mode == ContainerTransferManager.TugMode.Push) pushing++;//pushig or towing tugboat
            if (l.mode == ContainerTransferManager.TugMode.Tow) towing++;
            if (l.shipInfo.status == "Waiting for tug") waiting++;
            if (l.craneInfo.status != "Idle") cranesBusy++;
            unloaded += l.lifts; assists += l.assists;//unloaded is increased everytime load is lifted by a crane
            if (l.held) transit++;
            if (l.onTruck) transit++;
            foreach (var d in l.depots)
            {
                stored += d.stored.Count; onward += d.dispatched; yardUsed[l.index] += d.stored.Count;
                if (d.onFork) transit++;
                if (d.stored.Count >= Mathf.CeilToInt(ContainerTransferManager.Capacity * 0.8f)) nearFull++;
            }
        }

        float kx = p.x + 16f, ky = p.y + 54f, kw = (p.width - 32f - 48f) / 5f;
        Kpi(new Rect(kx, ky, kw, 62f), "Ships at berth", berths + " / " + lanes.Count);//printing the right column
        Kpi(new Rect(kx + (kw + 12f), ky, kw, 62f), "Tugboats active", tugs + " / " + lanes.Count);
        Kpi(new Rect(kx + 2 * (kw + 12f), ky, kw, 62f), "Containers unloaded", unloaded.ToString());
        Kpi(new Rect(kx + 3 * (kw + 12f), ky, kw, 62f), "Avg ship turnaround", Duration(PortStats.Average(stats.shipTurnaround)));
        Kpi(new Rect(kx + 4 * (kw + 12f), ky, kw, 62f), "Containers in transit", transit.ToString());

        float top = ky + 74f, left = p.x + 16f, mid = left + 404f, right = mid + 412f;

        // Left column
        Rect r = Card(new Rect(left, top, 392f, 172f), "Containers unloaded per minute");
        Throughput(r, stats);

        r = Card(new Rect(left, top + 184f, 392f, 120f), "Berths & tugboats");
        Row(r, 0, "Berths occupied", berths + " / " + lanes.Count);
        Row(r, 1, "Ships waiting for tug", waiting.ToString());
        Row(r, 2, "Tugs pushing in / towing out", pushing + " / " + towing);
        Row(r, 3, "Ships assisted", assists.ToString());

        float minutes = Mathf.Max(t / 60f, 0.1f);
        r = Card(new Rect(left, top + 316f, 392f, 120f), "Performance metrics");
        Row(r, 0, "Crane cycle (ship to truck)", Seconds(PortStats.Average(stats.craneCycle)));
        Row(r, 1, "Truck round trip", Seconds(PortStats.Average(stats.truckTrip)));
        Row(r, 2, "Forklift store cycle", Seconds(PortStats.Average(stats.forkCycle)));
        Row(r, 3, "Unloading rate", (unloaded / minutes).ToString("0.0") + " / min");

        r = Card(new Rect(left, top + 448f, 392f, 100f), "Yard events");
        Row(r, 0, "Containers stored now", stored.ToString());
        Row(r, 1, "Sent onward (yards cleared)", onward.ToString());
        Row(r, 2, "Yards nearly full (80% or more)", nearFull.ToString());

        // Middle column
        r = Card(new Rect(mid, top, 400f, 196f), "Yard & crane operations");
        int perPort = 2 * ContainerTransferManager.Capacity;
        for (int i = 0; i < lanes.Count; i++)
        {
            Gauge(new Rect(r.x + i * 190f, r.y, 180f, 100f), yardUsed[i] / (float)perPort, i == 0 ? Cyan : Warn, "Port " + lanes[i].name + " yard used");
        }
        Row(r, 5, "Cranes busy", cranesBusy + " / " + lanes.Count);
        Row(r, 6, "Idle cranes", (lanes.Count - cranesBusy).ToString());

        r = Card(new Rect(mid, top + 208f, 400f, 340f), "Live port map");
        DrawMap(new Rect(r.x, r.y, r.width, r.height - 20f));
        Lbl(new Rect(r.x, r.yMax - 18f, r.width, 16f), "Positions are read from the simulation every frame", tiny);

        // Right column
        r = Card(new Rect(right, top, 392f, 168f), "Cargo mix (unloaded)");
        Mix(r, stats);

        r = Card(new Rect(right, top + 180f, 392f, 118f), "Yard stock (containers)");
        int row = 0;
        foreach (var l in lanes)
            foreach (var d in l.depots)
            {
                float y = r.y + row * 19f;
                Lbl(new Rect(r.x, y, 170f, 18f), d.info.assetID + "  " + ContainerTransferManager.CargoNames[d.type], tiny);
                Fill(new Rect(r.x + 176f, y + 4f, 150f, 10f), Track, 5f);
                float fill = d.stored.Count / (float)ContainerTransferManager.Capacity;
                if (fill > 0f) Fill(new Rect(r.x + 176f, y + 4f, 150f * fill, 10f), ContainerTransferManager.CargoColors[d.type], 5f);
                Lbl(new Rect(r.x + 330f, y, 50f, 18f), d.stored.Count + "/" + ContainerTransferManager.Capacity, value);
                row++;
            }

        r = Card(new Rect(right, top + 310f, 392f, 238f), "Live equipment");
        row = 0;
        foreach (var l in lanes) { Equipment(r, row++, l.shipInfo); Equipment(r, row++, l.tugInfo); }
        foreach (var l in lanes) { Equipment(r, row++, l.craneInfo); Equipment(r, row++, l.truckInfo); }
        foreach (var l in lanes) foreach (var d in l.depots) Equipment(r, row++, d.forkInfo);
    }

    // ---- panels ----

    void Throughput(Rect r, PortStats stats)
    {
        const int Buckets = 12;//time divided
        int now = PortStats.BucketOf(Time.time);//calculating te time from the time loaded
        int peak = 4;
        for (int i = 0; i < Buckets; i++)
            for (int lane = 0; lane < 2; lane++) peak = Mathf.Max(peak, stats.InBucket(lane, now - (Buckets - 1) + i));//highest value
        peak = Mathf.CeilToInt(peak / 4f) * 4;

        Rect plot = new Rect(r.x + 26f, r.y + 6f, r.width - 28f, r.height - 56f);
        for (int g = 0; g <= 4; g++)
        {
            float y = plot.yMax - plot.height * g / 4f;
            Fill(new Rect(plot.x, y, plot.width, 1f), Rule, 0f);
            Lbl(new Rect(r.x - 4f, y - 8f, 26f, 16f), (peak * g / 4).ToString(), tiny);
        }
        float group = plot.width / Buckets;
        for (int i = 0; i < Buckets; i++)
        {
            int bucket = now - (Buckets - 1) + i;
            for (int lane = 0; lane < 2; lane++)
            {
                int v = stats.InBucket(lane, bucket);
                float h = plot.height * v / peak;
                if (v > 0) Fill(new Rect(plot.x + i * group + group * 0.12f + lane * group * 0.38f, plot.yMax - h, group * 0.34f, h), lane == 0 ? Orange : Cyan, 2f);
            }
            if (i % 3 == 0 || i == Buckets - 1)
            {
                float ago = (Buckets - 1 - i) * PortStats.BucketSeconds;
                Lbl(new Rect(plot.x + i * group - 8f, plot.yMax + 3f, group + 16f, 16f), i == Buckets - 1 ? "now" : "-" + (ago / 60f).ToString("0") + "m", tiny);
            }
        }
        Fill(new Rect(r.x + 90f, r.yMax - 22f, 10f, 10f), Orange, 2f);
        Lbl(new Rect(r.x + 104f, r.yMax - 26f, 70f, 16f), "Port A", tiny);
        Fill(new Rect(r.x + 170f, r.yMax - 22f, 10f, 10f), Cyan, 2f);
        Lbl(new Rect(r.x + 184f, r.yMax - 26f, 70f, 16f), "Port B", tiny);
    }

    void Mix(Rect r, PortStats stats)//donut chart
    {
        int total = 0;
        foreach (int c in stats.unloadedByType) total += c;
        Vector2 centre = new Vector2(r.x + 66f, r.y + 66f);
        Arc(centre, 52f, 16f, 0f, 360f, Track);
        float start = -90f;
        for (int i = 0; i < 4 && total > 0; i++)
        {
            float sweep = 360f * stats.unloadedByType[i] / total;
            if (sweep > 0f) Arc(centre, 52f, 16f, start, sweep, ContainerTransferManager.CargoColors[i]);
            start += sweep;
        }
        Lbl(new Rect(centre.x - 40f, centre.y - 14f, 80f, 28f), total.ToString(), kpiValue);
        for (int i = 0; i < 4; i++)
        {
            float y = r.y + 14f + i * 28f;
            Fill(new Rect(r.x + 146f, y + 4f, 12f, 12f), ContainerTransferManager.CargoColors[i], 3f);
            Lbl(new Rect(r.x + 164f, y, 130f, 20f), ContainerTransferManager.CargoNames[i], body);
            Lbl(new Rect(r.x + 280f, y, 100f, 20f), stats.unloadedByType[i] + (total > 0 ? "  (" + Mathf.RoundToInt(100f * stats.unloadedByType[i] / total) + "%)" : ""), value);
        }
    }

    void Equipment(Rect r, int row, PortObject info)
    {
        float y = r.y + row * 16.5f;
        Lbl(new Rect(r.x, y, 70f, 16.5f), info.assetID, tiny);
        Fill(new Rect(r.x + 74f, y + 4f, 8f, 8f), StatusColor(info.status), 4f);
        Lbl(new Rect(r.x + 88f, y, 150f, 16.5f), info.status, tiny);
        Lbl(new Rect(r.x + 236f, y, 146f, 16.5f), info.location, tiny);
    }

    static Color StatusColor(string status)
    {
        if (status.Contains("Unloading") || status.Contains("Lifting") || status.Contains("Storing") || status.Contains("Pushing") || status.Contains("Towing")) return Good;
        if (status.Contains("Arriving") || status.Contains("Moving") || status.Contains("Driving") || status.Contains("Sailing") || status.Contains("Returning") || status.Contains("Collecting") || status.Contains("Leaving")) return Cyan;
        if (status.Contains("Waiting for tug")) return Warn;
        return new Color(0.55f, 0.65f, 0.8f);
    }

    // Top-down map. Everything is drawn from the real object positions.
    void DrawMap(Rect area)
    {
        const float x0 = -27f, x1 = 31f, zTop = 27f, zBottom = -50f;//boundaries
        float sc = Mathf.Min(area.width / (x1 - x0), area.height / (zTop - zBottom));//scaling 2d objects
        float ox = (area.width - sc * (x1 - x0)) / 2f, oy = (area.height - sc * (zTop - zBottom)) / 2f;
        Vector2 P(Vector3 w) => new Vector2(ox + (w.x - x0) * sc, oy + (zTop - w.z) * sc);//3d object dimensions->2d object dimensions
        void Obj(Vector3 pos, Vector3 axis, float length, float width, Color c)
        {
            Vector2 q = P(pos);
            var saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(-axis.z, axis.x) * Mathf.Rad2Deg, q);
            Fill(new Rect(q.x - length * sc / 2f, q.y - width * sc / 2f, length * sc, width * sc), c, 0f);
            GUI.matrix = saved;
        }

        GUI.BeginClip(area);
        Fill(new Rect(0f, 0f, area.width, area.height), new Color(0.78f, 0.82f, 0.87f), 0f);
        Fill(new Rect(0f, 0f, area.width, P(new Vector3(0f, 0f, 8.5f)).y), new Color(0.13f, 0.42f, 0.72f), 0f);
        Fill(new Rect(0f, P(new Vector3(0f, 0f, 8.5f)).y, area.width, 5f * sc), new Color(0.5f, 0.55f, 0.62f), 0f);
        var lanes = port.Lanes;
        float pierX = (lanes[0].centreX + lanes[1].centreX) / 2f;
        Obj(new Vector3(pierX, 0f, 14.3f), Vector3.right, 5f, 20f, new Color(0.5f, 0.55f, 0.62f));

        foreach (var l in lanes)
            foreach (var d in l.depots)
            {
                Color tag = ContainerTransferManager.CargoColors[d.type];
                Obj(d.shed.position, Vector3.right, 11.4f, 9.4f, tag);
                Obj(d.shed.position, Vector3.right, 10.8f, 8.8f, new Color(0.92f, 0.94f, 0.97f));
                for (int n = 0; n < ContainerTransferManager.Positions; n++)
                    Obj(d.shed.position + new Vector3((n % 3 - 1) * 3.3f, 0f, -3.2f + 1.6f * (n / 3)), Vector3.right, 2.4f, 1.05f, new Color(tag.r, tag.g, tag.b, 0.18f));
            }

        foreach (var l in lanes)
        {
            Obj(new Vector3(l.crane.position.x, 0f, 7f), Vector3.forward, 18f, 1.2f, new Color(0.98f, 0.8f, 0.1f));
            Obj(l.trolley.position, Vector3.right, 1.8f, 1.8f, Color.white);
            Obj(l.ship.position + new Vector3(l.hullOff, 0f, 0f), Vector3.right, l.shipHalf * 2f, 4.2f, l == lanes[0] ? new Color(0.78f, 0.28f, 0.2f) : new Color(0.2f, 0.4f, 0.72f));
            Obj(l.tug.position, l.tug.forward, l.tugHalf * 2f, 2.4f, new Color(0.96f, 0.72f, 0.05f));
            Obj(l.truck.position + l.truck.forward, l.truck.forward, 5.8f, 3f, new Color(0.96f, 0.96f, 0.98f));
            foreach (var d in l.depots) Obj(d.rig.position, d.rig.forward, 3f, 1.6f, new Color(0.6f, 0.9f, 0.2f));

            foreach (var c in l.aboard) Container(c);
            if (l.held) Container(l.held);
            if (l.onTruck) Container(l.onTruck);
            foreach (var d in l.depots)
            {
                if (d.onFork) Container(d.onFork);
                foreach (var c in d.stored) Container(c);
            }
        }
        void Container(Transform c)
        {
            int type = System.Array.IndexOf(ContainerTransferManager.CargoNames, c.GetComponent<PortObject>().cargo);
            Obj(c.position, c.right, 2.4f, 1.05f, type >= 0 ? ContainerTransferManager.CargoColors[type] : Color.gray);
        }

        foreach (var l in lanes)
        {
            Vector2 q = P(l.ship.position);
            Rect tag = new Rect(q.x - 46f, q.y - 4.2f * sc - 16f, 92f, 14f);
            Fill(tag, new Color(0.04f, 0.12f, 0.28f, 0.85f), 7f);
            Lbl(tag, l.shipInfo.assetID + ": " + l.shipInfo.status, tiny, TextAnchor.MiddleCenter);
        }
        GUI.EndClip();
    }

    // ---- drawing helpers ----

    void Gauge(Rect area, float fraction, Color colour, string caption)
    {
        Vector2 centre = new Vector2(area.center.x, area.y + 78f);
        Arc(centre, 62f, 12f, 180f, 180f, Track);
        if (fraction > 0f) Arc(centre, 62f, 12f, 180f, 180f * Mathf.Clamp01(fraction), colour);
        Lbl(new Rect(centre.x - 50f, centre.y - 30f, 100f, 30f), Mathf.RoundToInt(fraction * 100f) + "%", kpiValue);
        Lbl(new Rect(area.x, centre.y + 4f, area.width, 16f), caption, tiny);
    }

    // Arc drawn from many small rotated rectangles (angles in degrees, clockwise from the right).
    void Arc(Vector2 centre, float radius, float thickness, float startDeg, float sweepDeg, Color colour)
    {
        const float Step = 3f;
        float length = radius * Step * Mathf.Deg2Rad * 1.3f + 1f;
        var saved = GUI.matrix;
        for (float a = 0f; a < sweepDeg; a += Step)
        {
            float angle = startDeg + a + Step / 2f;
            Vector2 pos = centre + new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * radius;
            GUI.matrix = saved;
            GUIUtility.RotateAroundPivot(angle, pos);
            Fill(new Rect(pos.x - thickness / 2f, pos.y - length / 2f, thickness, length), colour, 0f);
        }
        GUI.matrix = saved;
    }

    void Kpi(Rect r, string label, string valueText)
    {
        Fill(new Rect(r.x + 2f, r.y + 3f, r.width, r.height), new Color(0f, 0f, 0f, 0.18f), 10f);
        Fill(r, CardBg, 10f);
        Fill(new Rect(r.x + 12f, r.y + 9f, 3f, r.height - 18f), Cyan, 2f);
        Lbl(new Rect(r.x + 8f, r.y + 5f, r.width - 16f, 20f), label.ToUpper(), kpiLabel);
        Lbl(new Rect(r.x + 8f, r.y + 24f, r.width - 16f, 34f), valueText, kpiValue);
    }

    Rect Card(Rect r, string title)
    {
        Fill(new Rect(r.x + 2f, r.y + 3f, r.width, r.height), new Color(0f, 0f, 0f, 0.16f), 10f);
        Fill(r, CardBg, 10f);
        Lbl(new Rect(r.x + 14f, r.y + 5f, r.width - 28f, 22f), title.ToUpper(), cardTitle);
        Fill(new Rect(r.x + 12f, r.y + 29f, r.width - 24f, 1f), Rule, 0f);
        return new Rect(r.x + 12f, r.y + 34f, r.width - 24f, r.height - 40f);
    }

    void Row(Rect r, int index, string label, string valueText)
    {
        float y = r.y + index * 20f;
        Lbl(new Rect(r.x, y, r.width * 0.65f, 20f), label, body);
        Lbl(new Rect(r.x + r.width * 0.55f, y, r.width * 0.45f, 20f), valueText, value);
    }

    static string Seconds(float s) => s > 0f ? s.ToString("0") + " s" : "-";
    static string Duration(float s) => s > 0f ? Mathf.FloorToInt(s / 60f) + "m " + Mathf.FloorToInt(s % 60f).ToString("00") + "s" : "-";

    static void Fill(Rect r, Color c, float radius) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);

    static void Lbl(Rect r, string text, GUIStyle style) => GUI.Label(r, text, style);

    static void Lbl(Rect r, string text, GUIStyle style, TextAnchor anchor)
    {
        var old = style.alignment;
        style.alignment = anchor;
        GUI.Label(r, text, style);
        style.alignment = old;
    }

    static GUIStyle Style(int size, Color colour, FontStyle weight, TextAnchor anchor)
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, alignment = anchor, wordWrap = false, padding = new RectOffset() };
        s.normal.textColor = colour;
        return s;
    }

    void MakeStyles()
    {
        titleStyle = Style(27, Color.white, FontStyle.Bold, TextAnchor.UpperLeft);
        cardTitle = Style(14, new Color(0.62f, 0.82f, 1f), FontStyle.Bold, TextAnchor.UpperLeft);
        body = Style(14, Muted, FontStyle.Normal, TextAnchor.UpperLeft);
        value = Style(15, Color.white, FontStyle.Bold, TextAnchor.UpperRight);
        kpiValue = Style(28, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        kpiLabel = Style(13, Muted, FontStyle.Bold, TextAnchor.UpperCenter);
        tiny = Style(12, Muted, FontStyle.Normal, TextAnchor.UpperLeft);
        centred = Style(18, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
    }
}