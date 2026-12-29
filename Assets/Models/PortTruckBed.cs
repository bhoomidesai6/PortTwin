using UnityEngine;

// Put this on each truck that is already in the scene (the object named in ContainerTransferManager.truckNames).
// It does NOT scale, move or replace the truck. It only tells the simulation two things:
//   1. where the flatbed deck is, so a container is set ON it (never inside the truck), and
//   2. how high the truck's pivot is above its wheels, so the wheels sit on the ground while it drives.
//
// Deck position, in order of priority:
//   - Bed Marker: an empty child object you place at the middle of the deck surface (exact, always works), or
//   - automatic: the truck's own meshes are scanned from above along their length. The tall end is taken as the
//     cab, the deck is the long flat part behind it.
//
// Assumes the cab points along the truck's forward (blue Z) axis, the same direction the simulation drives it.
public class PortTruckBed : MonoBehaviour
{
    [Tooltip("Optional. An empty child placed on the middle of the flatbed surface. If set, nothing is measured.")]
    public Transform bedMarker;

    [Tooltip("Metres. Raise (+) or lower (-) the deck height found by the scan.")]
    public float heightTrim = 0f;

    [Tooltip("Keep the truck's pivot where the wheels touch the ground when it drives.")]
    public bool autoGround = true;
    [Tooltip("Metres. Positive sinks the tyres a little into the road.")]
    public float groundTrim = 0f;

    [Header("Result (read only)")]
    public float pivotHeight;        // pivot to the bottom of the wheels, world metres
    public float deckLength;         // world metres, 0 if a marker was used
    public float deckHeight;         // world metres above the wheels' lowest point

    const int Samples = 64;
    Vector3 bedLocal;
    bool measured;

    // Centre of the deck surface in world space (current pose of the truck).
    public Vector3 BedWorldPoint => bedMarker ? bedMarker.position + Vector3.up * heightTrim
                                              : transform.TransformPoint(bedLocal) + Vector3.up * heightTrim;

    // Called once by the simulation, with the container length, before the truck is placed.
    public void Measure(float containerLength)
    {
        if (measured) return;
        measured = true;

        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { Debug.LogWarning("PortTruckBed on '" + name + "': no renderers found."); return; }

        Bounds world = renderers[0].bounds;
        foreach (var r in renderers) world.Encapsulate(r.bounds);
        pivotHeight = autoGround ? transform.position.y - world.min.y + groundTrim : transform.position.y;

        if (bedMarker)
        {
            deckHeight = bedMarker.position.y - world.min.y;
            Debug.Log("Truck bed '" + name + "': using marker '" + bedMarker.name + "', deck " + deckHeight.ToString("0.00") + " m above the wheels");
            return;
        }

        // Bounds in the truck's own space.
        Bounds local = new Bounds();
        bool first = true;
        foreach (var r in renderers)
        {
            Vector3 c = r.bounds.center, e = r.bounds.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                Vector3 p = transform.InverseTransformPoint(corner);
                if (first) { local = new Bounds(p, Vector3.zero); first = false; } else local.Encapsulate(p);
            }
        }
        if (local.size.x > local.size.z)
            Debug.LogWarning("Truck bed '" + name + "': the truck looks longer sideways than front to back. The simulation drives along the blue Z axis, so the model's cab should point that way (put the model under an empty parent and rotate the child).");

        // Temporary colliders on this truck's own meshes, so nothing else can be hit.
        var temp = new System.Collections.Generic.List<MeshCollider>();
        foreach (var f in GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            var go = new GameObject("bed scan");
            go.transform.SetParent(f.transform, false);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = f.sharedMesh;
            temp.Add(mc);
        }
        Physics.SyncTransforms();

        float[] top = new float[Samples];
        bool scanned = temp.Count > 0;
        if (scanned)
        {
            float distance = (local.size.y + 1f) * Mathf.Abs(transform.lossyScale.y);
            for (int i = 0; i < Samples; i++)
            {
                float z = Mathf.Lerp(local.min.z, local.max.z, (i + 0.5f) / Samples);
                float best = local.min.y;
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 origin = transform.TransformPoint(new Vector3(local.center.x + k * 0.25f * local.size.x, local.max.y + 1f, z));
                    var ray = new Ray(origin, -transform.up);
                    foreach (var mc in temp)
                        if (mc.Raycast(ray, out RaycastHit hit, distance))
                            best = Mathf.Max(best, transform.InverseTransformPoint(hit.point).y);
                }
                top[i] = best - local.min.y;
            }
        }
        foreach (var mc in temp) { mc.enabled = false; Destroy(mc.gameObject); }

        // Which end is the cab? The taller one. Analyse rear (index 0) to front.
        bool flipped = false;
        if (scanned)
        {
            int quarter = Samples / 4;
            float a = 0f, b = 0f;
            for (int i = 0; i < quarter; i++) { a += top[i]; b += top[Samples - 1 - i]; }
            if (a > b)
            {
                flipped = true;
                System.Array.Reverse(top);
                Debug.LogWarning("Truck bed '" + name + "': the cab seems to be at the back (-Z). The truck will drive backwards. Rotate the model 180 degrees under an empty parent.");
            }
        }

        int rear = Mathf.RoundToInt(Samples * 0.04f);
        int front = Mathf.RoundToInt(Samples * 0.70f);
        float deck = local.size.y * 0.35f;
        bool found = false;
        if (scanned)
        {
            int from = Mathf.FloorToInt(Samples * 0.05f), to = Mathf.FloorToInt(Samples * 0.35f);
            var part = new float[to - from];
            System.Array.Copy(top, from, part, 0, part.Length);
            System.Array.Sort(part);
            deck = part[part.Length / 2];

            float tallest = 0f;
            foreach (float h in top) tallest = Mathf.Max(tallest, h);
            float cabLimit = deck + 0.3f * (tallest - deck);

            int foundFront = Samples;
            for (int i = from; i < Samples; i++) if (top[i] > cabLimit) { foundFront = i; break; }
            int foundRear = 0;
            for (int i = 0; i < Samples; i++) if (top[i] >= 0.85f * deck) { foundRear = i; break; }
            if (foundFront - foundRear >= Samples * 0.3f) { rear = foundRear; front = foundFront; found = true; }
        }

        float z0 = ZAt(local, flipped, rear / (float)Samples), z1 = ZAt(local, flipped, front / (float)Samples);
        bedLocal = new Vector3(local.center.x, local.min.y + deck, 0.5f * (z0 + z1));
        deckLength = Mathf.Abs(z1 - z0) * Mathf.Abs(transform.lossyScale.z);
        deckHeight = deck * Mathf.Abs(transform.lossyScale.y);

        Debug.Log("Truck bed '" + name + "': deck " + deckHeight.ToString("0.00") + " m above the wheels, deck length " + deckLength.ToString("0.0")
                  + " m, container " + containerLength.ToString("0.0") + " m, " + (found ? "deck found" : "deck NOT found, using an estimate: add a Bed Marker"));
        if (found && deckLength < containerLength * 0.9f)
            Debug.LogWarning("Truck bed '" + name + "': the deck is shorter than the container, so it will overhang. Make the truck a little bigger.");
    }

    static float ZAt(Bounds b, bool flipped, float t) => flipped ? Mathf.Lerp(b.max.z, b.min.z, t) : Mathf.Lerp(b.min.z, b.max.z, t);

    void OnDrawGizmosSelected()
    {
        Vector3 p = measured || bedMarker ? BedWorldPoint : transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(p, new Vector3(1f, 0.05f, 2.4f));
    }
}
