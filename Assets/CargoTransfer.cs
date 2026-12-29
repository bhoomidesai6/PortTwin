using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Runs two ports (A in the west, B in the east). Each has a ship, tugboat, crane, truck,
// two cargo-specific warehouses and a forklift per warehouse. Ports never share a road or channel.
public class ContainerTransferManager : MonoBehaviour
{
    [Header("Scene object names (port A first)")]
    public string[] shipNames = { "Ship (1)", "Ship" };
    public string[] craneNames = { "crane", "crane (1)" };
    public string[] truckNames = { "truck (1)", "truck" };
    public string[] tugNames = { "tugboat", "tugboat (1)" };
    public string[] warehouseNames = { "Warehouse", "Warehouse3", "Warehouse2", "Warehouse4" };
    public string containerModelName = "cargo";

    [Header("Forklift model (copied once per warehouse)")]
    public Transform forkliftModel;
    public Transform forks;
    public float forkliftLength = 3.2f, forkliftModelYaw = 0f, forkReachTrim = 0f;

    [Header("Tugboat")]
    public float tugLength = 5.5f, tugModelYaw = -90f, tugDraft = 0.3f, waterLevel = 0.3f;

    [Header("Tuning")]
    public float shipSpeed = 9f, shipCruiseSpeed = 18f, driveSpeed = 8f, liftSpeed = 4f, forkliftSpeed = 5f;
    public float containerLength = 2.4f, carryHeight = 6.5f, shipYawOffset = 0f, offshoreDistance = 105f;
    public int shipSlotsAlong = 3, shipSlotsAcross = 2;
    public Vector3 truckBedOffset = new Vector3(-0.8f, 0.15f, -0.6f);
    public float westRoadX = -2f, eastRoadX = 7f;
    public float truckClearance = 7f;                // trucks of different ports never come closer than this
    public float truckBedGap = 0.12f;                // a container rests this far above the flatbed (see PortTruckBed), so the forks can slide under it
    public float forkCarryYaw = 0f;                  // turn of a carried container relative to the forklift (it was 90, which made the box snap round)
    public bool frameCamera = true;

    [Header("Cranes")]
    public TrolleyAxis craneTrolleyAxis = TrolleyAxis.Auto;   // which way the trolley runs: along the girder (Auto measures it)
    public bool hideModelWires = true;                        // hides the model's fixed wires. The simulation draws a live cable instead

    [Header("Container yards")]
    public float startFill = 0.5f;                   // share of each yard already stacked when the simulation starts (0 to 1)

    public static readonly string[] CargoNames = { "Electronics", "Automobile Parts", "Textiles", "Food & Beverage" };
    public static readonly Color[] CargoColors =
    {
        new Color(0.12f, 0.34f, 0.66f), new Color(0.74f, 0.14f, 0.11f),
        new Color(0.16f, 0.46f, 0.26f), new Color(0.92f, 0.50f, 0.07f)
    };

    public const int Columns = 3, Rows = 4, Layers = 3;                  // piles per yard (3 by 4), each up to 3 containers high
    public const int Positions = Columns * Rows, Capacity = Positions * Layers;
    const float TruckY = 0.46f, BayZ = 0f;
    public enum TugMode { Idle, Push, Tow }
    public enum TrolleyAxis { Auto, AlongZ, AlongX }
    Transform[] cranes;                                // found from the trolleys, whatever the crane objects are called

    int nextContainer = 1;
    Transform containerTemplate;
    readonly List<Lane> lanes = new List<Lane>();
    public readonly PortStats stats = new PortStats();      // running totals the dashboard reads
    public IReadOnlyList<Lane> Lanes => lanes;//readonly list to read from the lane list 
    readonly Dictionary<int, Material[]> tinted = new Dictionary<int, Material[]>();// dictionary stores key:value pairs like 0: red container

    public class Depot//nested class
    {//everything that warehouse needs
        public Transform shed, rig, forks, onFork;//all components
        public PortObject info, forkInfo;//info for ui
        public List<Transform> stored = new List<Transform>();//list to
        public int dispatched, type;
        public float reach, forkRest, forkY;//forklift mavement parameters
    }

    public class Lane//port's operational information
    {
        public int index;//port no.
        public string name;//port name
        public float side, centreX, roadX;               // side: +1 port A, -1 port B (points to the middle)
        public Transform ship, crane, trolley, spreader, truck, tug, cable, rope, anchor, held, onTruck;// all crane operations and parts
        public PortObject shipInfo, craneInfo, truckInfo, tugInfo;
        public Vector3 berth, offshore, truckHome, park;
        public List<Vector3> slots = new List<Vector3>();
        public List<Transform> aboard = new List<Transform>();
        public Depot[] depots = new Depot[2];//2 warehouses per lane
        public TugMode mode = TugMode.Idle;//current tugbooat mode
        public bool tugParked;
        public float hullOff, shipHalf, tugHalf, tugY;
        public float berthTime;
        public Vector3 hookOffset, cableTopOffset;      // pivot to centre of the spreader, and pivot to the trolley body
        public Vector3 bedPoint;                        // centre of the flatbed surface, in the truck's own space (from PortTruckBed)
        public bool hasBed;                             // true when the truck has a PortTruckBed component
        public float truckY = TruckY;                   // height of the truck's pivot above the road (from PortTruckBed, else the old constant)
        public bool trolleyAlongX;                      // true if the crane's girder (and trolley) runs along x
        public int trips, lifts, visits, assists;
    }

    void Start()
    {

        var template = GameObject.Find(containerModelName);//finds cargo gameobject
        if (template) { containerTemplate = template.transform; template.SetActive(false); }//saving it as a template(copying its size) and disabling the containers

        cranes = FindCranes();
        for (int i = 0; i < 2; i++)//builds portA and portB
        {
            var lane = BuildLane(i);
            if (lane == null) return;
            lanes.Add(lane);
        }
        if (forkliftModel && forkliftModel.gameObject.scene.IsValid()) forkliftModel.gameObject.SetActive(false);

        // One pier between the ports, so no ship has to pass through a jetty.
        var pier = GameObject.Find("Dock (1)");
        if (pier) pier.transform.position = new Vector3((lanes[0].centreX + lanes[1].centreX) / 2f, pier.transform.position.y, pier.transform.position.z);

        if (frameCamera && Camera.main)
            Camera.main.transform.SetPositionAndRotation(new Vector3(3f, 44f, -72f), Quaternion.Euler(32f, 0f, 0f));
        gameObject.AddComponent<PortInspector>().port = this;
        gameObject.AddComponent<PortDashboard>().port = this;
        for (int i = 0; i < lanes.Count; i++) StartCoroutine(Run(lanes[i], i * 8f));//starting the simulation
    }

    static Transform Required(string objectName)
    {
        var found = GameObject.Find(objectName);
        if (!found) Debug.LogError("Port setup: no active object named '" + objectName + "'");
        return found ? found.transform : null;
    }

    // If the truck carries a PortTruckBed component, use its measured deck and wheel height.
    void ReadTruckBed(Lane l)
    {
        var bed = l.truck.GetComponentInChildren<PortTruckBed>();
        if (!bed) return;
        bed.Measure(containerLength);
        l.truckY = bed.pivotHeight;
        l.bedPoint = l.truck.InverseTransformPoint(bed.BedWorldPoint);
        l.hasBed = true;
    }

    Lane BuildLane(int i)
    {
        var l = new Lane { index = i, name = i == 0 ? "A" : "B", side = i == 0 ? 1f : -1f, roadX = i == 0 ? westRoadX : eastRoadX };
        l.ship = Required(shipNames[i]);
        l.crane = cranes != null ? cranes[i] : Required(craneNames[i]);
        l.truck = Required(truckNames[i]);
        l.tug = Required(tugNames[i]);
        var near = Required(warehouseNames[i * 2]);//two warehouses per port
        var far = Required(warehouseNames[i * 2 + 1]);
        if (!l.ship || !l.crane || !l.truck || !l.tug || !near || !far) return null;
        ReadTruckBed(l);

        // The trolley and spreader can sit anywhere inside the crane object, so search all its children.
        l.trolley = FindDeep(l.crane, "CraneTrolley", false);
        l.spreader = l.trolley ? FindDeep(l.trolley, "CraneSpread", true) : null;
        var bay = l.ship.Find("CargoBay");
        if (!l.spreader) { Debug.LogError("Port setup: crane '" + l.crane.name + "' needs a child CraneTrolley with a child CraneSpreader inside it."); return null; }

        if (hideModelWires) { var wires = FindDeep(l.crane, "wires", false); if (wires) wires.gameObject.SetActive(false); }
        FixBrokenMaterials(l.crane);
        // Which way does the trolley run? Along the girder, the longer horizontal beam.
        var girder = FindDeep(l.crane, "Girder_Subsystem", false);
        Bounds girderBounds = BoundsOf(girder ? girder : l.crane);
        l.trolleyAlongX = craneTrolleyAxis == TrolleyAxis.AlongX || (craneTrolleyAxis == TrolleyAxis.Auto && girderBounds.size.x > girderBounds.size.z);
        // Model pivots are rarely at the centre, so remember where the spreader and trolley body really are.
        l.hookOffset = BoundsOf(l.spreader).center - l.spreader.position;
        if (l.hookOffset.magnitude > 8f)
        {
            Debug.LogWarning("Port setup: the spreader of '" + l.crane.name + "' looks stretched (offset " + l.hookOffset + "). Ignoring the offset.");
            l.hookOffset = Vector3.zero;
        }
        var body = FindDeep(l.trolley, "Trolley_Body", false);
        l.cableTopOffset = (body ? BoundsOf(body) : BoundsOf(l.trolley)).center - l.trolley.position;

        // Old cube containers only tell us where the deck is.
        float deck = l.ship.position.y + 0.1f;
        if (bay && bay.childCount > 0)
        {
            deck = float.MaxValue;
            foreach (Transform c in bay) { deck = Mathf.Min(deck, c.GetComponent<Renderer>().bounds.min.y); c.gameObject.SetActive(false); }
        }

        l.ship.rotation = Quaternion.Euler(0f, shipYawOffset + (i == 0 ? 0f : 180f), 0f) * l.ship.rotation;
        Bounds hull = BoundsOf(l.ship);
        l.hullOff = hull.center.x - l.ship.position.x;
        l.shipHalf = hull.extents.x;
        float hullZ = hull.center.z - l.ship.position.z;
        float deckOff = deck - l.ship.position.y;
        for (int a = 0; a < shipSlotsAlong; a++)
            for (int c = 0; c < shipSlotsAcross; c++)
                l.slots.Add(new Vector3(l.hullOff + (a - (shipSlotsAlong - 1) / 2f) * (containerLength + 0.6f),
                                        deckOff, hullZ + (c - (shipSlotsAcross - 1) / 2f) * 1.3f));

        l.centreX = CraneCentreX(l.crane);                    // the ship berths in line with the middle of the crane
        l.berth = new Vector3(l.centreX, l.ship.position.y, l.ship.position.z);
        l.offshore = l.berth - Vector3.right * l.side * offshoreDistance;
        l.ship.position = l.offshore;
        l.anchor = new GameObject("Deck " + l.name).transform;   // unscaled parent that follows the ship

        l.truckHome = new Vector3(l.centreX - l.side * 0.6f, l.truckY, BayZ);
        l.truck.SetPositionAndRotation(l.truckHome, Quaternion.LookRotation(Vector3.left * l.side));

        Debug.Log("Port " + l.name + ": crane '" + l.crane.name + "' pivot x " + l.crane.position.x.ToString("0.0") + ", centre x " + l.centreX.ToString("0.0")
                  + ", trolley runs along " + (l.trolleyAlongX ? "x" : "z") + ", berth " + l.berth + ", truck bay " + l.truckHome);
        l.park = new Vector3(l.tug.position.x, 0f, l.tug.position.z);
        WrapTug(l);

        MakeTappable(l.ship); MakeTappable(l.truck); MakeTappable(l.crane); MakeTappable(l.tug);
        l.shipInfo = Info(l.ship, "SHIP-" + l.name, "Ship");
        l.truckInfo = Info(l.truck, "TRK-" + l.name, "Truck");
        l.craneInfo = Info(l.crane, "CRN-" + l.name, "Crane");
        l.tugInfo = Info(l.tug, "TUG-" + l.name, "Tugboat");
        Set(l.shipInfo, "Waiting", "Open sea");
        Set(l.truckInfo, "Waiting", "Port " + l.name);
        Set(l.craneInfo, "Idle", "Port " + l.name);
        l.depots[0] = BuildDepot(near, l.name + "1", l.side, i * 2);
        l.depots[1] = BuildDepot(far, l.name + "2", l.side, i * 2 + 1);

        l.cable = Box("CraneCable", null, Vector3.zero, Vector3.one, Color.black);
        Destroy(l.cable.GetComponent<Collider>());
        l.rope = Box("TowRope", null, Vector3.zero, Vector3.one, new Color(0.25f, 0.2f, 0.12f));
        Destroy(l.rope.GetComponent<Collider>());
        l.rope.gameObject.SetActive(false);
        return l;
    }

    // Wraps the tugboat so its bow points along the pivot's forward axis whatever the model's own axes.
    void WrapTug(Lane l)
    {
        Transform model = l.tug;
        model.rotation = Quaternion.Euler(0f, tugModelYaw, 0f) * model.rotation;
        Bounds b = BoundsOf(model);
        model.localScale *= tugLength / Mathf.Max(b.size.x, b.size.z);
        b = BoundsOf(model);
        var rig = new GameObject("TugRig " + l.name).transform;
        rig.position = new Vector3(b.center.x, b.min.y, b.center.z);
        model.SetParent(rig, true);
        l.tug = rig;
        l.tugHalf = b.extents.z;
        l.tugY = waterLevel - tugDraft;
        rig.position = new Vector3(l.park.x, l.tugY, l.park.z);
        rig.rotation = Quaternion.LookRotation(Vector3.right * l.side);
    }

    IEnumerator Run(Lane l, float delay)
    {
        yield return new WaitForSeconds(delay);
        while (true)
        {
            l.visits++;
            l.ship.position = l.offshore;
            LoadShip(l);//creates containers
            l.mode = TugMode.Push;
            Set(l.shipInfo, "Arriving", "Channel");
            Set(l.tugInfo, "Pushing ship in", "Channel");
            yield return Move(l.ship, l.berth, shipSpeed, shipCruiseSpeed - shipSpeed);
            l.berthTime = Time.time;
            StartCoroutine(TugToMooring(l));
            Set(l.shipInfo, "Unloading", "Port " + l.name + " berth");

            Coroutine leaving = null;
            while (l.aboard.Count > 0)
            {
                var cargo = l.aboard[0];
                yield return CraneToTruck(l, cargo);
                l.aboard.RemoveAt(0);
                if (l.aboard.Count == 0) leaving = StartCoroutine(Depart(l));
                var type = System.Array.IndexOf(CargoNames, cargo.GetComponent<PortObject>().cargo);
                yield return Deliver(l, l.depots[Mathf.Clamp(type - l.index * 2, 0, 1)], cargo);
            }
            yield return leaving;
            yield return new WaitForSeconds(2f);
        }
    }

    IEnumerator TugToMooring(Lane l)
    {
        l.mode = TugMode.Idle;
        l.tugParked = false;
        Set(l.tugInfo, "Returning to mooring", "Channel");
        yield return TugGo(l, l.tug.position.x, l.park.z);
        yield return TugGo(l, l.park.x, l.park.z);
        yield return Turn(l.tug, Vector3.right * l.side, 120f);
        Set(l.tugInfo, "Moored", "Port " + l.name + " mooring");
        l.tugParked = true;
    }

    // The tug runs out ahead of the ship, ties on, and pulls it out; the ship backs out the way it came.
    IEnumerator Depart(Lane l)
    {
        Set(l.shipInfo, "Waiting for tug", "Port " + l.name + " berth");
        while (!l.tugParked) yield return null;
        Set(l.tugInfo, "Sailing to ship", "Channel");
        float towX = l.berth.x + l.hullOff - l.side * (l.shipHalf + l.tugHalf + 2.5f);
        yield return TugGo(l, towX, l.park.z);
        yield return TugGo(l, towX, l.berth.z);
        yield return Turn(l.tug, Vector3.left * l.side, 120f);
        l.mode = TugMode.Tow;
        stats.shipTurnaround.Add(Time.time - l.berthTime);
        Set(l.tugInfo, "Towing ship out", "Channel");
        Set(l.shipInfo, "Leaving", "Channel");
        yield return Move(l.ship, l.offshore, shipSpeed, shipCruiseSpeed - shipSpeed);
        l.assists++;
        Set(l.shipInfo, "Departed", "Open sea");
    }

    IEnumerator TugGo(Lane l, float x, float z)
    {
        var target = new Vector3(x, l.tugY, z);
        if ((target - l.tug.position).sqrMagnitude < 0.01f) yield break;
        yield return Turn(l.tug, target - l.tug.position, 120f);
        yield return Move(l.tug, target, driveSpeed * 0.75f);
    }

    void LoadShip(Lane l)
    {
        l.anchor.position = l.ship.position;
        for (int k = 0; k < l.slots.Count; k++)
        {
            int type = l.index * 2 + (k + l.visits) % 2;// each port handles two cargo types
            var c = MakeContainer(type);
            c.SetParent(l.anchor, false);
            c.localPosition = l.slots[k] + Vector3.up * HalfHeight(c);
            c.localRotation = Quaternion.identity;
            var info = Info(c, "CNT-" + nextContainer.ToString("000"), "Container");
            info.cargo = CargoNames[type];
            Set(info, "On board", l.shipInfo.assetID);
            c.name = "Container " + nextContainer++;
            l.aboard.Add(c);
        }
    }

    // Builds one container (your cargo model, or a box), sized and tinted for its cargo type.
    Transform MakeContainer(int type)
    {
        var root = new GameObject("Container").transform;//makes gameobject
        Transform model;
        if (containerTemplate)
        {
            model = Instantiate(containerTemplate.gameObject).transform;//creates copy of og model
            model.gameObject.SetActive(true);
            model.SetParent(null);
            model.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 90f, 0f));   // long side along x ??
        }
        else
        {
            model = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;//creates a cube
            Destroy(model.GetComponent<Collider>());
            model.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.localScale = new Vector3(containerLength, containerLength / 2.4f, containerLength / 2.4f);
        }
        Bounds b = BoundsOf(model);
        model.localScale *= containerLength / b.size.x;
        model.position -= BoundsOf(model).center;
        model.SetParent(root, true);
        MakeTappable(root);
        Tint(root, type);
        return root;
    }

    // Keeps the model's own shading variation but swaps its hue for the cargo colour.
    void Tint(Transform root, int type)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var source = r.sharedMaterials;
            int key = type * 100 + source.Length;
            if (!tinted.TryGetValue(key, out var mats))
            {
                mats = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    float lum = source[i] ? source[i].color.grayscale : 0.8f;
                    mats[i] = new Material(source[i] ? source[i] : r.sharedMaterial);
                    Color c = CargoColors[type] * Mathf.Lerp(0.55f, 1.1f, lum);
                    c.a = 1f;
                    mats[i].color = c;
                    if (mats[i].HasProperty("_Metallic")) mats[i].SetFloat("_Metallic", 0.3f);
                    if (mats[i].HasProperty("_Glossiness")) mats[i].SetFloat("_Glossiness", 0.38f);
                }
                tinted[key] = mats;
            }
            r.sharedMaterials = mats;
        }
    }

    IEnumerator CraneToTruck(Lane l, Transform cargo)
    {
        var info = cargo.GetComponent<PortObject>();
        float started = Time.time;
        float grip = HalfHeight(l.spreader) + HalfHeight(cargo);
        Set(l.craneInfo, "Moving to ship", "Port " + l.name + " berth");
        yield return CraneTo(l, cargo.position + Vector3.up * grip);

        l.held = cargo;
        cargo.SetParent(null, true);
        l.lifts++;
        stats.unloadedByType[Mathf.Max(0, System.Array.IndexOf(CargoNames, info.cargo))]++;
        stats.CountUnloaded(l.index, Time.time);
        Set(l.craneInfo, "Lifting", "Port " + l.name + " berth");
        Set(info, "Being lifted", l.craneInfo.assetID);

        Vector3 target;
        if (l.hasBed)
        {
            // measured flatbed: the container's underside rests on the deck (plus a small gap for the forks)
            target = l.truck.TransformPoint(l.bedPoint) + Vector3.up * (HalfHeight(cargo) + truckBedGap);
        }
        else
        {
            Vector3 offset = truckBedOffset;
            offset.x *= l.side;            // bed spot sits on the side the forklift approaches from
            target = l.truck.position + l.truck.rotation * offset + Vector3.up * HalfHeight(cargo);
        }
        yield return CraneTo(l, target + Vector3.up * grip, cargo, l.truck.rotation * Quaternion.Euler(0f, 90f, 0f));

        l.held = null;
        cargo.position = target;
        cargo.SetParent(l.truck, true);
        l.onTruck = cargo;
        Set(l.craneInfo, "Idle", "Port " + l.name + " berth");
        Set(info, "On truck", l.truckInfo.assetID);
        stats.craneCycle.Add(Time.time - started);
        yield return Hoist(l, carryHeight);
    }

    IEnumerator CraneTo(Lane l, Vector3 target, Transform turn = null, Quaternion facing = default)
    {
        yield return Hoist(l, carryHeight);
        while (true)
        {
            Vector3 d = target - Hook(l);
            d.y = 0f;
            if (d.magnitude < 0.02f) break;
            Vector3 step = Vector3.ClampMagnitude(d, liftSpeed * 1.5f * Time.deltaTime);
            if (l.trolleyAlongX) { l.trolley.position += Vector3.right * step.x; l.crane.position += Vector3.forward * step.z; }
            else { l.crane.position += Vector3.right * step.x; l.trolley.position += Vector3.forward * step.z; }
            if (turn) turn.rotation = Quaternion.RotateTowards(turn.rotation, facing, 60f * Time.deltaTime);
            Carry(l);
            yield return null;
        }
        if (turn) turn.rotation = facing;
        yield return Hoist(l, target.y);
    }

    IEnumerator Hoist(Lane l, float y)
    {
        while (Mathf.Abs(Hook(l).y - y) > 0.001f)
        {
            var p = l.spreader.position;
            p.y = Mathf.MoveTowards(p.y, y - l.hookOffset.y, liftSpeed * Time.deltaTime);
            l.spreader.position = p;
            Carry(l);
            yield return null;
        }
    }

    static void Carry(Lane l)
    {
        if (l.held) l.held.position = Hook(l) - Vector3.up * (HalfHeight(l.spreader) + HalfHeight(l.held));
    }

    IEnumerator Deliver(Lane l, Depot d, Transform cargo)
    {
        if (d.stored.Count >= Capacity)
        {
            foreach (var old in d.stored) Destroy(old.gameObject);
            d.dispatched += d.stored.Count;
            d.stored.Clear();
        }

        var info = cargo.GetComponent<PortObject>();
        Vector3 w = d.shed.position;
        float tripStart = Time.time, forkStart = 0f;
        bool isFar = d == l.depots[1];
        float stopZ = w.z + 10.9f;
        float crossZ = isFar ? stopZ + 3.5f : BayZ;

        Set(l.truckInfo, "Driving to " + d.info.assetID, "Port road");
        if (isFar)
        {
            yield return Drive(l, l.roadX, BayZ);
            yield return Drive(l, l.roadX, crossZ);
        }
        yield return Drive(l, w.x, crossZ);
        yield return Drive(l, w.x, stopZ);
        Set(l.truckInfo, "Unloading", d.info.assetID);

        float h = HalfHeight(cargo);
        int n = d.stored.Count;
        Vector3 slot = SlotPosition(d, n, h);
        int layer = n % Layers;                              // 0 = ground, 1 and 2 = on top of the pile
        float aisle = w.z + 5.4f;
        Vector3 pick = cargo.position;
        float bed = pick.y - h - d.forkRest;
        Vector3 beside = new Vector3(pick.x + l.side * (d.reach + 2.2f), 0f, pick.z);

        Set(d.forkInfo, "Collecting", d.info.assetID);
        forkStart = Time.time;
        yield return Go(d, new Vector3(beside.x, 0f, aisle));
        yield return Go(d, beside);
        yield return Lift(d, bed);
        yield return Go(d, new Vector3(pick.x + l.side * d.reach, 0f, pick.z));
        cargo.SetParent(null, true);
        l.onTruck = null;
        d.onFork = cargo;
        Set(info, "Being stored", d.forkInfo.assetID);
        yield return Lift(d, bed + 0.35f);
        yield return Reverse(d, beside);
        yield return Lift(d, 0.2f);

        Set(d.forkInfo, "Storing", d.info.assetID);
        yield return Go(d, new Vector3(beside.x, 0f, aisle));
        yield return Go(d, new Vector3(slot.x, 0f, aisle));
        float stackFork = Mathf.Max(0f, slot.y - h - d.forkRest);   // fork height that puts the box on top of its pile
        if (layer > 0) yield return Lift(d, stackFork + 0.3f);       // raise first, so the load clears the pile
        yield return Go(d, new Vector3(slot.x, 0f, slot.z + d.reach));
        yield return Lift(d, stackFork);
        d.onFork = null;
        cargo.position = slot;
        cargo.rotation = Quaternion.identity;
        d.stored.Add(cargo);
        Set(info, "Stored", d.info.assetID + ", slot " + d.stored.Count);
        stats.forkCycle.Add(Time.time - forkStart);
        stats.storedByType[Mathf.Max(0, System.Array.IndexOf(CargoNames, info.cargo))]++;
        yield return Lift(d, Mathf.Max(0f, stackFork - 0.15f));      // drop the forks clear of the box
        yield return Reverse(d, new Vector3(slot.x, 0f, aisle));
        yield return Lift(d, 0f);
        yield return Go(d, new Vector3(w.x + l.side * 6f, 0f, aisle));
        Set(d.forkInfo, "Parked", d.info.assetID);

        Set(l.truckInfo, "Returning", "Port road");
        yield return Drive(l, l.roadX, stopZ);
        yield return Drive(l, l.roadX, BayZ);
        yield return Drive(l, l.truckHome.x, BayZ);
        yield return Turn(l.truck, Vector3.left * l.side, 150f);
        l.trips++;
        stats.truckTrip.Add(Time.time - tripStart);
        Set(l.truckInfo, "Waiting", "Port " + l.name + " loading bay");
    }

    // Piles are filled back row first, and each pile is built up before the next one starts.
    // That keeps the forklift's way in free, because the piles in front of it are still empty.
    Vector3 SlotPosition(Depot d, int n, float halfHeight)
    {
        int pile = n / Layers;
        float y = 0.05f;
        for (int k = pile * Layers; k < n; k++) y += 2f * HalfHeight(d.stored[k]) + 0.02f;   // sit on the boxes already below
        Vector3 s = d.shed.position;
        return new Vector3(s.x + (pile % Columns - 1) * 3.3f, y + halfHeight, s.z - 3.2f + 1.6f * (pile / Columns));
    }

    IEnumerator Drive(Lane l, float x, float z)
    {
        var target = new Vector3(x, l.truckY, z);
        if ((target - l.truck.position).sqrMagnitude < 0.01f) yield break;
        yield return Turn(l.truck, target - l.truck.position, 150f);
        yield return MoveTruck(l, target);
    }

    // Like Move, but a truck waits rather than drive into another truck. Port A has right of way,
    // so one of the two always keeps moving and they can never block each other for good.
    IEnumerator MoveTruck(Lane l, Vector3 target)
    {
        while (Vector3.Distance(l.truck.position, target) > 0.001f)
        {
            float distance = Vector3.Distance(l.truck.position, target);
            float ease = Mathf.Clamp(distance / 4f, 0.25f, 1f);
            Vector3 next = Vector3.MoveTowards(l.truck.position, target, driveSpeed * ease * Time.deltaTime);
            if (l.index > 0 && ClosingOnOtherTruck(l, next)) { yield return null; continue; }
            l.truck.position = next;
            yield return null;
        }
        l.truck.position = target;
    }

    bool ClosingOnOtherTruck(Lane l, Vector3 next)
    {
        foreach (var other in lanes)
        {
            if (other == l) continue;
            float after = Vector3.Distance(next, other.truck.position);
            if (after < truckClearance && after < Vector3.Distance(l.truck.position, other.truck.position)) return true;
        }
        return false;
    }

    static IEnumerator Turn(Transform t, Vector3 direction, float degrees)
    {
        direction.y = 0f;
        Quaternion facing = Quaternion.LookRotation(direction);
        while (Quaternion.Angle(t.rotation, facing) > 0.5f)
        {
            t.rotation = Quaternion.RotateTowards(t.rotation, facing, degrees * Time.deltaTime);
            yield return null;
        }
        t.rotation = facing;
    }

    IEnumerator Go(Depot d, Vector3 target)
    {
        Vector3 dir = target - d.rig.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion facing = Quaternion.LookRotation(dir);
            while (Quaternion.Angle(d.rig.rotation, facing) > 0.5f)
            {
                d.rig.rotation = Quaternion.RotateTowards(d.rig.rotation, facing, 180f * Time.deltaTime);
                Hold(d);
                yield return null;
            }
            d.rig.rotation = facing;
        }
        yield return Reverse(d, target);
    }

    IEnumerator Reverse(Depot d, Vector3 target)
    {
        target.y = d.rig.position.y;
        while (Vector3.Distance(d.rig.position, target) > 0.001f)
        {
            d.rig.position = Vector3.MoveTowards(d.rig.position, target, forkliftSpeed * Time.deltaTime);
            Hold(d);
            yield return null;
        }
    }

    IEnumerator Lift(Depot d, float height)
    {
        height = Mathf.Max(0f, height);
        while (Mathf.Abs(d.forkY - height) > 0.001f)
        {
            float next = Mathf.MoveTowards(d.forkY, height, 1.5f * Time.deltaTime);
            if (d.forks) d.forks.position += Vector3.up * (next - d.forkY);
            d.forkY = next;
            Hold(d);
            yield return null;
        }
    }

    void Hold(Depot d)
    {
        if (!d.onFork) return;
        d.onFork.position = d.rig.position + d.rig.forward * d.reach + Vector3.up * (d.forkRest + d.forkY + HalfHeight(d.onFork));
        d.onFork.rotation = d.rig.rotation * Quaternion.Euler(0f, forkCarryYaw, 0f);
    }

    // boost adds speed while far from the target, so ships cross open water quickly and ease in near the quay.
    IEnumerator Move(Transform t, Vector3 target, float speed, float boost = 0f)
    {
        while (Vector3.Distance(t.position, target) > 0.001f)
        {
            float distance = Vector3.Distance(t.position, target);
            float ease = Mathf.Clamp(distance / 4f, 0.25f, 1f);
            float fast = boost * Mathf.Clamp01((distance - 20f) / 30f);
            t.position = Vector3.MoveTowards(t.position, target, (speed * ease + fast) * Time.deltaTime);
            yield return null;
        }
        t.position = target;
    }

    void LateUpdate()
    {
        foreach (var l in lanes)
        {
            Vector3 a = l.trolley.position + l.cableTopOffset, b = Hook(l) + Vector3.up * HalfHeight(l.spreader);
            l.cable.position = (a + b) / 2f;
            l.cable.localScale = new Vector3(0.08f, Vector3.Distance(a, b), 0.08f);
            l.cable.up = a - b;

            l.anchor.position = l.ship.position;
            l.rope.gameObject.SetActive(l.mode == TugMode.Tow);
            if (l.mode == TugMode.Idle) continue;
            // The tug works at the offshore end of the ship: pushing on arrival, towing on departure.
            float end = l.ship.position.x + l.hullOff - l.side * l.shipHalf;
            if (l.mode == TugMode.Push)
            {
                l.tug.position = new Vector3(end - l.side * l.tugHalf, l.tugY, l.ship.position.z);
                l.tug.rotation = Quaternion.LookRotation(Vector3.right * l.side);
            }
            else
            {
                l.tug.position = new Vector3(end - l.side * (l.tugHalf + 2.5f), l.tugY, l.ship.position.z);
                l.tug.rotation = Quaternion.LookRotation(Vector3.left * l.side);
                var from = new Vector3(end, l.tugY + 1f, l.ship.position.z);
                var to = new Vector3(end - l.side * 2.5f, l.tugY + 1f, l.ship.position.z);
                l.rope.position = (from + to) / 2f;
                l.rope.localScale = new Vector3(0.12f, 0.12f, 2.5f);
                l.rope.rotation = Quaternion.LookRotation(Vector3.right);
            }
        }
    }

    // Fills the inspector rows. Returns the badge text; 'active' decides its colour.
    public string Describe(PortObject p, List<KeyValuePair<string, string>> rows, out bool active)
    {
        void Row(string label, object value) => rows.Add(new KeyValuePair<string, string>(label, value.ToString()));
        foreach (var l in lanes)
        {
            if (p == l.shipInfo) { Row("Containers aboard", l.aboard.Count + " / " + l.slots.Count); Row("Port calls", l.visits); return Badge(l.aboard.Count > 0, out active); }
            if (p == l.truckInfo) { Row("Carrying", Id(l.onTruck)); Row("Cargo", CargoOf(l.onTruck)); Row("Trips completed", l.trips); return Badge(l.onTruck != null, out active); }
            if (p == l.craneInfo) { Row("Holding", Id(l.held)); Row("Cargo", CargoOf(l.held)); Row("Total lifts", l.lifts); return Badge(l.held != null, out active); }
            if (p == l.tugInfo)
            {
                Row("Task", l.mode == TugMode.Push ? "Pushing ship in" : l.mode == TugMode.Tow ? "Towing ship out" : "Standing by");
                Row("Ships assisted", l.assists);
                active = l.mode != TugMode.Idle;
                return active ? "ASSISTING" : "IDLE";
            }
            foreach (var d in l.depots)
            {
                if (p == d.info)
                {
                    Row("Cargo type", CargoNames[d.type]); Row("Stored", d.stored.Count + " / " + Capacity); Row("Sent onward", d.dispatched);
                    active = d.stored.Count > 0;
                    return active ? "STOCKED" : "EMPTY";
                }
                if (p == d.forkInfo) { Row("Carrying", Id(d.onFork)); Row("Cargo", CargoOf(d.onFork)); Row("Assigned to", d.info.assetID); return Badge(d.onFork != null, out active); }
            }
        }
        bool empty = string.IsNullOrEmpty(p.cargo) || p.cargo.ToLower() == "none";
        Row("Cargo", empty ? "Nothing" : p.cargo);
        return Badge(!empty, out active);
    }

    static string Badge(bool loaded, out bool active) { active = loaded; return loaded ? "LOADED" : "EMPTY"; }

    // Colour strip on the card: the cargo colour for containers and warehouses.
    public Color Accent(PortObject p)
    {
        foreach (var l in lanes)
            foreach (var d in l.depots)
                if (p == d.info) return CargoColors[d.type];
        int i = System.Array.IndexOf(CargoNames, p.cargo);
        return i >= 0 ? CargoColors[i] : new Color(0.45f, 0.55f, 0.7f);
    }

    // The x position of the middle of a crane. Uses the portal frame (the legs), because the bounds of the whole
    // model can be stretched by far-reaching parts. Falls back to the crane's own position if the numbers look wrong.
    static float CraneCentreX(Transform crane)
    {
        var frame = FindDeep(crane, "Portal_Frame", false);
        float centre = frame && frame.GetComponentInChildren<Renderer>() ? BoundsOf(frame).center.x : crane.position.x;
        if (Mathf.Abs(centre - crane.position.x) > 20f)
        {
            Debug.LogWarning("Port setup: crane '" + crane.name + "' parts are far from its pivot (" + centre.ToString("0.0") + " against " + crane.position.x.ToString("0.0") + "). Using the pivot.");
            centre = crane.position.x;
        }
        return centre;
    }

    // Centre of the spreader in the world.
    static Vector3 Hook(Lane l) => l.spreader.position + l.hookOffset;

    // Finds a child at any depth by name (or by the start of its name).
    static Transform FindDeep(Transform root, string childName, bool prefix)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t != root && (prefix ? t.name.StartsWith(childName) : t.name == childName)) return t;
        return null;
    }

    static int CountNamed(Transform root, string childName)
    {
        int n = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>()) if (t.name == childName) n++;
        return n;
    }

    // Finds the two cranes from their trolleys, so they can be called anything. Returns them west first,
    // or null to fall back to the names in craneNames.
    Transform[] FindCranes()
    {
        var trolleys = new List<Transform>();
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name == "CraneTrolley") trolleys.Add(t);
        if (trolleys.Count != 2)
        {
            Debug.LogWarning("Port setup: found " + trolleys.Count + " active CraneTrolley objects, expected 2. Disable any old cranes, or use craneNames.");
            return null;
        }
        var roots = new List<Transform>();
        foreach (var t in trolleys)
        {
            var node = t;                                    // climb until the parent also holds the other crane
            while (node.parent != null && CountNamed(node.parent, "CraneTrolley") == 1) node = node.parent;
            roots.Add(node);
        }
        roots.Sort((a, b) => CraneCentreX(a).CompareTo(CraneCentreX(b)));
        return roots.ToArray();
    }

    // Materials made for another render pipeline show up pink. Swap them for Standard so the crane is visible.
    static void FixBrokenMaterials(Transform root)
    {
        var standard = Shader.Find("Standard");
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m != null && m.shader != null && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader") continue;
                string n = r.name.ToLower();
                Color c = n.Contains("wheel") ? new Color(0.08f, 0.08f, 0.09f) : n.Contains("spread") ? new Color(0.85f, 0.55f, 0.05f)
                        : n.Contains("trolley") ? new Color(0.3f, 0.32f, 0.36f) : new Color(0.95f, 0.74f, 0.08f);
                mats[i] = new Material(standard) { color = c };
                mats[i].SetFloat("_Metallic", 0.35f);
                mats[i].SetFloat("_Glossiness", 0.4f);
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    static string Id(Transform t) => t ? t.GetComponent<PortObject>().assetID : "Nothing";
    static string CargoOf(Transform t) => t ? t.GetComponent<PortObject>().cargo : "-";
    static float HalfHeight(Transform t) => BoundsOf(t).extents.y;
    static void Set(PortObject p, string status, string location) { p.status = status; p.location = location; }

    static PortObject Info(Transform t, string id, string type)
    {
        var p = t.GetComponent<PortObject>();
        if (!p) p = t.gameObject.AddComponent<PortObject>();
        p.assetID = id; p.assetType = type;
        return p;
    }

    static void MakeTappable(Transform root)
    {
        var own = root.GetComponent<BoxCollider>();
        if (own) own.enabled = false;
        foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            if (!f.GetComponent<Collider>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
    }

    static Transform Box(string name, Transform parent, Vector3 pos, Vector3 size, Color color)
    {
        var t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        t.name = name;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localScale = size;
        t.GetComponent<Renderer>().material.color = color;
        return t;
    }

    // Turns a solid warehouse block into an open yard for one cargo type, with its own forklift.
    Depot BuildDepot(Transform block, string label, float side, int type)
    {
        var d = new Depot { type = type, shed = new GameObject("Yard " + label).transform };
        d.shed.position = new Vector3(block.position.x, 0f, block.position.z);
        block.gameObject.SetActive(false);
        Color tag = CargoColors[type];
        Color concrete = new Color(0.40f, 0.41f, 0.43f), paint = new Color(0.92f, 0.92f, 0.88f);
        // Open paved pad with painted edges and a stripe in the cargo colour. No walls: the piles are the yard.
        Box("Pad", d.shed, new Vector3(0f, 0.02f, 0f), new Vector3(11.6f, 0.04f, 9.6f), concrete);
        Box("Edge front", d.shed, new Vector3(0f, 0.05f, 4.7f), new Vector3(11.6f, 0.02f, 0.18f), paint);
        Box("Edge back", d.shed, new Vector3(0f, 0.05f, -4.7f), new Vector3(11.6f, 0.02f, 0.18f), paint);
        Box("Edge left", d.shed, new Vector3(-5.7f, 0.05f, 0f), new Vector3(0.18f, 0.02f, 9.6f), paint);
        Box("Edge right", d.shed, new Vector3(5.7f, 0.05f, 0f), new Vector3(0.18f, 0.02f, 9.6f), paint);
        Box("Type stripe", d.shed, new Vector3(0f, 0.06f, 4.35f), new Vector3(11.2f, 0.02f, 0.4f), tag);
        Box("Sign post", d.shed, new Vector3(-5.9f, 1.1f, 4.7f), new Vector3(0.15f, 2.2f, 0.15f), new Color(0.25f, 0.27f, 0.3f));
        Box("Sign", d.shed, new Vector3(-5.9f, 2.2f, 4.7f), new Vector3(0.1f, 0.7f, 1.6f), tag);
        Color plate = Color.Lerp(concrete, tag, 0.28f);
        for (int pile = 0; pile < Positions; pile++)         // one painted bay under each pile
        {
            var bay = Box("Bay " + pile, d.shed, new Vector3((pile % Columns - 1) * 3.3f, 0.05f, -3.2f + 1.6f * (pile / Columns)), new Vector3(2.9f, 0.02f, 1.3f), plate);
            Destroy(bay.GetComponent<Collider>());
        }
        d.info = Info(d.shed, "YD-" + label, "Container Yard");
        Set(d.info, "Receiving " + CargoNames[type], "Port " + label.Substring(0, 1));
        MakeTappable(d.shed);

        Transform model = forkliftModel ? Instantiate(forkliftModel.gameObject).transform : PlaceholderForklift();
        model.gameObject.SetActive(true);
        model.rotation = Quaternion.Euler(0f, forkliftModelYaw, 0f) * model.rotation;
        Bounds b = BoundsOf(model);
        model.localScale *= forkliftLength / Mathf.Max(b.size.x, b.size.z);
        b = BoundsOf(model);
        d.rig = new GameObject("ForkliftRig " + label).transform;
        d.rig.position = new Vector3(b.center.x, b.min.y, b.center.z);
        model.SetParent(d.rig, true);
        d.rig.position = d.shed.position + new Vector3(side * 6f, 0f, 5.4f);
        d.reach = b.extents.z - 0.45f + forkReachTrim;

        if (forks)
            foreach (var child in model.GetComponentsInChildren<Transform>())
                if (child.name == forks.name) d.forks = child;
        if (!forkliftModel) d.forks = model.Find("Forks");
        d.forkRest = d.forks ? d.forks.position.y : 0f;

        MakeTappable(d.rig);
        d.forkInfo = Info(d.rig, "FLT-" + label, "Forklift");
        Set(d.forkInfo, "Parked", d.info.assetID);
        PreFill(d);
        return d;
    }

    // Starts each yard part-full, so it looks like a working terminal from the first frame.
    void PreFill(Depot d)
    {
        int count = Mathf.RoundToInt(Capacity * Mathf.Clamp01(startFill));
        for (int n = 0; n < count; n++)
        {
            var c = MakeContainer(d.type);
            c.position = SlotPosition(d, n, HalfHeight(c));
            c.rotation = Quaternion.identity;
            var info = Info(c, "CNT-" + nextContainer.ToString("000"), "Container");
            info.cargo = CargoNames[d.type];
            Set(info, "Stored", d.info.assetID + ", slot " + (n + 1));
            c.name = "Container " + nextContainer++;
            d.stored.Add(c);
        }
    }

    Transform PlaceholderForklift()
    {
        var root = new GameObject("PlaceholderForklift").transform;
        var yellow = new Color(0.95f, 0.7f, 0.1f);
        Box("Body", root, new Vector3(0f, 0.55f, -0.2f), new Vector3(1f, 0.8f, 1.2f), yellow);
        Box("Mast", root, new Vector3(0f, 1.1f, 0.5f), new Vector3(0.8f, 2f, 0.12f), Color.black);
        Box("Forks", root, new Vector3(0f, 0.2f, 1.3f), new Vector3(0.7f, 0.08f, 1.4f), Color.black);
        return root;
    }

    static Bounds BoundsOf(Transform t)
    {
        var all = t.GetComponentsInChildren<Renderer>();
        Bounds b = all[0].bounds;
        foreach (var r in all) b.Encapsulate(r.bounds);
        return b;
    }
}

// Running totals recorded by the simulation, read live by the dashboard.
public class PortStats
{
    public const float BucketSeconds = 60f;
    public readonly int[] unloadedByType = new int[4], storedByType = new int[4];
    public readonly List<float> shipTurnaround = new List<float>(), craneCycle = new List<float>(),
                                truckTrip = new List<float>(), forkCycle = new List<float>();
    readonly List<int>[] buckets = { new List<int>(), new List<int>() };

    public static int BucketOf(float time) => (int)(time / BucketSeconds);

    public void CountUnloaded(int lane, float time)
    {
        var list = buckets[lane];
        int b = BucketOf(time);
        while (list.Count <= b) list.Add(0);
        list[b]++;
    }

    public int InBucket(int lane, int bucket) => bucket >= 0 && bucket < buckets[lane].Count ? buckets[lane][bucket] : 0;

    public static float Average(List<float> values)
    {
        if (values.Count == 0) return 0f;
        float sum = 0f;
        foreach (var v in values) sum += v;
        return sum / values.Count;
    }
}