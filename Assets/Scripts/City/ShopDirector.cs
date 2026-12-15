using System;
using System.Collections.Generic;
using ElectricRide.CameraSystem;
using ElectricRide.Core;
using ElectricRide.Pets;
using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>
    /// Brings the walk-in shops to life: automatic sliding doors, interior lights, the staff
    /// behind the counter (they turn their head to the customer), workers and mannequins,
    /// scooters on display, the showroom turntable and the Custom Lab lift. Everything of a
    /// shop is switched off while the player is far away. Talking to the staff opens the
    /// shop's menu through the action registered for it.
    /// </summary>
    public sealed class ShopDirector : MonoBehaviour
    {
        public static ShopDirector Current { get; private set; }
        /// <summary>The player walked into a shop (name, who greets, what they say).</summary>
        public static event Action<ShopLayout> Entered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Entered = null; }

        public PlayerController player;
        public float activeRadius = 48f;

        public sealed class Shop
        {
            public ShopLayout layout;
            public GameObject root;           // everything switched off when far
            public Transform doorLeft, doorRight;
            public Vector3 doorLeftClosed, doorRightClosed, doorSlide;
            public float doorOpen;
            public readonly List<Light> lights = new List<Light>();
            public Transform stage;            // turntable disc / lift top
            public ScooterController onStage;
            public string stageId;
            public bool rotateStage;
            /// <summary>The player turns the turntable with a finger (no automatic rotation).</summary>
            public bool userControl;
            public RiderAnimator staff;
            public Interactable counter;
            public bool active;
        }

        readonly List<Shop> shops = new List<Shop>();
        readonly Dictionary<string, PetRig> petDisplays = new Dictionary<string, PetRig>();

        /// <summary>The animal of a species waiting for adoption in the pet shop pen.</summary>
        public PetRig PetDisplay(string species) => petDisplays.TryGetValue(species, out var r) ? r : null;
        readonly Dictionary<string, Action> actions = new Dictionary<string, Action>();
        ShopLayout inside;
        float checkTimer;

        public IReadOnlyList<Shop> Shops => shops;

        public static ShopDirector Create(List<ShopLayout> layouts, PlayerController player)
        {
            var d = new GameObject("Shops").AddComponent<ShopDirector>();
            d.player = player;
            Current = d;
            if (layouts != null)
                foreach (var L in layouts) d.shops.Add(d.Build(L));
            return d;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public Shop Get(string id)
        {
            foreach (var s in shops) if (s.layout.id == id) return s;
            return null;
        }

        /// <summary>Switches every shop on whatever the distance (editor captures).</summary>
        public void ActivateAll()
        {
            foreach (var s in shops)
            {
                s.active = true;
                s.root.SetActive(true);
            }
        }

        /// <summary>Opens (1) or closes (0) every door at once (tests, captures).</summary>
        public void SetDoors(float open)
        {
            foreach (var s in shops)
            {
                s.doorOpen = Mathf.Clamp01(open);
                float e = s.doorOpen * s.doorOpen * (3f - 2f * s.doorOpen);
                if (s.doorLeft != null) s.doorLeft.position = s.doorLeftClosed - s.doorSlide * e;
                if (s.doorRight != null) s.doorRight.position = s.doorRightClosed + s.doorSlide * e;
            }
        }

        /// <summary>What happens when the player talks to the staff of a shop.</summary>
        public void SetAction(string shopId, Action action)
        {
            actions[shopId] = action;
        }

        /// <summary>The shop the player stands in, or null.</summary>
        public ShopLayout Inside => inside;

        // ------------------------------------------------------------------ building

        Shop Build(ShopLayout L)
        {
            var s = new Shop { layout = L };
            s.root = new GameObject("Shop_" + L.id);
            s.root.transform.SetParent(transform, false);
            BuildDoor(s);
            for (int i = 0; i < L.lights.Count; i++)
            {
                var go = new GameObject("Light");
                go.transform.SetParent(s.root.transform, false);
                go.transform.position = L.lights[i];
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = L.lightRange;
                light.intensity = L.lightIntensity;
                light.color = i < L.lightColors.Count ? L.lightColors[i] : Color.white;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
                s.lights.Add(light);
            }

            // staff behind the counter, and the action when the customer talks to them
            s.staff = SpawnPerson(s.root.transform, "Staff_" + L.staffName, L.staff, StaffOutfit(L.id), true);
            string id = L.id;
            s.counter = Interactable.Create(s.root.transform, L.counter.position, L.counterLabel, 2.4f, () =>
            {
                if (actions.TryGetValue(id, out var a)) a?.Invoke();
            });
            int w = 0;
            foreach (var spot in L.workers) SpawnPerson(s.root.transform, "Worker", spot, WorkerOutfit(L.id, w++), true);
            int k = 0;
            foreach (var spot in L.mannequins) SpawnMannequin(s.root.transform, spot, k++);

            // scooters on display
            foreach (var spot in L.displays) SpawnDisplay(s.root.transform, spot);
            if (L.hasStage)
            {
                var disc = new GameObject("Stage").transform;
                disc.SetParent(s.root.transform, false);
                disc.SetPositionAndRotation(L.stage.position, L.stage.rotation);
                if (L.id == "showroom" || L.id == "custom")
                {
                    // the white turntable disc (the base is part of the city mesh); in the
                    // Custom Lab it sits on the lift
                    var md = new MeshData();
                    md.AddCylinder(Vector3.zero, L.stageRadius - (L.id == "custom" ? 0.12f : 0f), DiscHeight, 56, Quaternion.identity);
                    var go = new GameObject("Disc");
                    go.transform.SetParent(disc, false);
                    go.AddComponent<MeshFilter>().sharedMesh = md.ToMesh("TurntableDisc");
                    go.AddComponent<MeshRenderer>().sharedMaterial = TurntableMaterial;
                    s.rotateStage = true;
                }
                s.stage = disc;
                if (L.id == "showroom") ShowOnStage(s, "storm_gt", ScooterCustomization.Factory("storm_gt"));
                else if (L.id == "custom") ShowPlayersScooter(s);
            }
            s.root.SetActive(false);
            return s;
        }

        void BuildDoor(Shop s)
        {
            var L = s.layout;
            var glass = MaterialLibrary.Glass("door_glass", new Color(0.75f, 0.85f, 0.9f, 0.22f));
            float pw = L.doorWidth * 0.5f + 0.04f, ph = L.doorHeight - 0.04f;
            Vector3 right = L.rotation * Vector3.right;
            Vector3 inward = -L.Front * 0.12f;
            s.doorSlide = right * (L.doorWidth * 0.5f);
            for (int side = -1; side <= 1; side += 2)
            {
                var panel = new GameObject(side < 0 ? "DoorLeft" : "DoorRight");
                panel.transform.SetParent(s.root.transform, false);
                Vector3 closed = L.door + inward + right * (side * L.doorWidth * 0.25f) + Vector3.up * (ph * 0.5f + 0.02f);
                panel.transform.SetPositionAndRotation(closed, L.rotation);
                var md = new MeshData();
                md.AddBox(Vector3.zero, new Vector3(pw, ph, 0.02f), Quaternion.identity, Vector2.one);
                var glassGo = new GameObject("Glass");
                glassGo.transform.SetParent(panel.transform, false);
                glassGo.AddComponent<MeshFilter>().sharedMesh = md.ToMesh("DoorGlass");
                glassGo.AddComponent<MeshRenderer>().sharedMaterial = glass;
                var frame = new MeshData();
                frame.AddBox(new Vector3(0f, ph * 0.5f - 0.03f, 0f), new Vector3(pw, 0.06f, 0.05f), Quaternion.identity, Vector2.one);
                frame.AddBox(new Vector3(0f, -ph * 0.5f + 0.05f, 0f), new Vector3(pw, 0.1f, 0.05f), Quaternion.identity, Vector2.one);
                frame.AddBox(new Vector3(-pw * 0.5f + 0.03f, 0f, 0f), new Vector3(0.06f, ph, 0.05f), Quaternion.identity, Vector2.one);
                frame.AddBox(new Vector3(pw * 0.5f - 0.03f, 0f, 0f), new Vector3(0.06f, ph, 0.05f), Quaternion.identity, Vector2.one);
                frame.AddBox(new Vector3(side * -(pw * 0.5f - 0.12f), 0f, 0.04f), new Vector3(0.03f, 0.9f, 0.03f), Quaternion.identity, Vector2.one);
                var frameGo = new GameObject("Frame");
                frameGo.transform.SetParent(panel.transform, false);
                frameGo.AddComponent<MeshFilter>().sharedMesh = frame.ToMesh("DoorFrame");
                frameGo.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit("door_frame", new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.8f);
                panel.AddComponent<BoxCollider>().size = new Vector3(pw, ph, 0.06f);
                if (side < 0) { s.doorLeft = panel.transform; s.doorLeftClosed = closed; }
                else { s.doorRight = panel.transform; s.doorRightClosed = closed; }
            }
        }

        static Outfit StaffOutfit(string shop)
        {
            var o = StaffClothes(shop);
            // Inès (showroom), Zoé (Custom Lab) and Léa (pet shop) are women
            switch (shop)
            {
                case "showroom": o.female = true; o.hairStyle = 3; break;
                case "custom": o.female = true; o.hairStyle = 4; break;
                case "pets": o.female = true; o.hairStyle = 2; break;
                case "depot": o.hairStyle = 1; break;
                default: o.hairStyle = 0; break;
            }
            return o;
        }

        static Outfit StaffClothes(string shop)
        {
            switch (shop)
            {
                case "showroom": return Person(new Color(0.18f, 0.66f, 0.42f), new Color(0.06f, 0.06f, 0.07f), false, new Color(0.08f, 0.08f, 0.09f), new Color(0.78f, 0.62f, 0.52f), new Color(0.09f, 0.06f, 0.04f));
                case "atelier": return Person(new Color(0.07f, 0.11f, 0.24f), new Color(0.2f, 0.22f, 0.26f), false, new Color(0.08f, 0.08f, 0.09f), new Color(0.62f, 0.45f, 0.36f), new Color(0.03f, 0.03f, 0.03f));
                case "custom": return Person(new Color(0.32f, 0.15f, 0.48f), new Color(0.32f, 0.32f, 0.34f), true, new Color(0.93f, 0.93f, 0.91f), new Color(0.95f, 0.86f, 0.8f), new Color(0.55f, 0.18f, 0.55f));
                case "clothes": return Person(new Color(0.86f, 0.86f, 0.85f), new Color(0.32f, 0.32f, 0.34f), true, new Color(0.06f, 0.06f, 0.065f), new Color(0.48f, 0.34f, 0.27f), new Color(0.04f, 0.03f, 0.02f));
                case "depot": return Person(new Color(0.95f, 0.45f, 0.06f), new Color(0.3f, 0.31f, 0.2f), false, new Color(0.06f, 0.06f, 0.065f), new Color(0.85f, 0.7f, 0.6f), new Color(0.25f, 0.16f, 0.08f));
                default: return Person(new Color(0.12f, 0.3f, 0.6f), Color.white, true, new Color(0.93f, 0.93f, 0.91f), Color.white, new Color(0.07f, 0.05f, 0.035f));
            }
        }

        static Outfit WorkerOutfit(string shop, int index)
        {
            if (shop == "depot") return Person(new Color(0.95f, 0.78f, 0.1f), new Color(0.2f, 0.22f, 0.26f), false, new Color(0.06f, 0.06f, 0.065f), new Color(0.58f, 0.42f, 0.34f), new Color(0.03f, 0.03f, 0.03f));
            return Person(new Color(0.45f, 0.08f, 0.08f), new Color(0.07f, 0.11f, 0.24f), false, new Color(0.06f, 0.06f, 0.065f), new Color(0.92f, 0.8f, 0.72f), new Color(0.35f, 0.22f, 0.1f));
        }

        static Outfit Person(Color top, Color pants, bool denim, Color shoes, Color skin, Color hair)
        {
            return new Outfit { top = top, pants = pants, denim = denim, shoes = shoes, skin = skin, hair = hair, helmet = new Color(0.06f, 0.07f, 0.08f), topAccent = top };
        }

        RiderAnimator SpawnPerson(Transform parent, string name, Spot spot, Outfit outfit, bool look)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(spot.position, Quaternion.Euler(0f, spot.rotation.eulerAngles.y, 0f));
            if (!RiderAnimator.TryCreate(root.transform, outfit)) return null;
            var anim = root.GetComponentInChildren<RiderAnimator>();
            var animator = anim != null ? anim.GetComponent<Animator>() : null;
            // always animated: a shop's people are switched off with the shop when the player is far
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (anim != null && look && player != null) anim.lookTarget = player.transform;
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.28f;
            col.height = 1.75f;
            col.center = new Vector3(0f, 0.88f, 0f);
            return anim;
        }

        void SpawnMannequin(Transform parent, Spot spot, int index)
        {
            var tops = ClothesCatalog.Tops;
            var pants = ClothesCatalog.Pants;
            var top = tops[(index * 3 + 4) % tops.Length];
            var p = pants[(index * 2 + 3) % pants.Length];
            var outfit = new Outfit
            {
                mannequin = true, top = top.color, pants = p.color, denim = p.denim,
                shoes = ClothesCatalog.Shoes[(index + 1) % ClothesCatalog.Shoes.Length].color
            };
            var person = SpawnPerson(parent, "Mannequin", spot, outfit, false);
            if (person == null) return;
            // a mannequin holds one pose: let the idle settle on its first frame, then freeze
            var animator = person.GetComponent<Animator>();
            if (animator != null) person.gameObject.AddComponent<FreezePose>().animator = animator;
        }

        /// <summary>Stops a character's animation after its first frames (shop mannequins).</summary>
        sealed class FreezePose : MonoBehaviour
        {
            public Animator animator;
            int frames;

            void LateUpdate()
            {
                if (animator == null || ++frames < 3) return;
                animator.speed = 0f;
                enabled = false;
            }
        }

        void SpawnDisplay(Transform parent, Spot spot)
        {
            string id = spot.id ?? "";
            if (id.StartsWith("pet:"))
            {
                var sp = PetCatalog.Get(id.Substring(4));
                if (sp == null) return;
                var rig = PetModel.Build(parent, sp, sp.coats[0], 0, null);
                rig.transform.SetPositionAndRotation(spot.position, spot.rotation);
                var anim = rig.gameObject.AddComponent<PetAnimator>();
                anim.sit = sp.id != "rabbit";
                anim.happy = 0.8f;
                anim.useUnscaledTime = true;
                if (player != null) anim.lookTarget = player.transform;
                petDisplays[sp.id] = rig;
                return;
            }
            // "flag+flag:model" — repair (front wheel off), paint (primer), fleet (top box),
            // build (custom paint), wall (hung on a rack), tagwait / tagready (workshop tags)
            int colon = id.IndexOf(':');
            string specId = colon >= 0 ? id.Substring(colon + 1) : id;
            var flags = colon >= 0 ? id.Substring(0, colon).Split('+') : new string[0];
            bool repair = Has(flags, "repair"), paint = Has(flags, "paint"), fleet = Has(flags, "fleet"), build = Has(flags, "build"),
                wall = Has(flags, "wall"), tagWait = Has(flags, "tagwait"), tagReady = Has(flags, "tagready");
            var spec = ScooterCatalog.Get(specId);
            if (spec == null) return;
            var look = ScooterCustomization.Factory(spec.id);
            if (paint) look.body = 2; // grey primer in the paint booth
            if (build)
            {
                // finished Custom Lab builds: loud paint, coloured rims, neons on; one of four
                // recipes picked from the model so each build looks different
                int h = 0;
                foreach (char ch in spec.id) h = h * 31 + ch;
                int[,] recipes = { { 6, 0, 4, 1, 3, 6 }, { 3, 2, 7, 3, 4, 2 }, { 8, 1, 2, 2, 1, 4 }, { 5, 3, 5, 4, 2, 3 } };
                int r = spec.id == "vortex_11" ? 0 : spec.id == "pulse_10" ? 1 : (h & 0x7fffffff) % 4;
                look.body = recipes[r, 0];
                look.accent = recipes[r, 1];
                look.rims = recipes[r, 2];
                look.grips = recipes[r, 3];
                look.calipers = recipes[r, 4];
                look.underglow = true;
                look.led = recipes[r, 5];
                ClampLook(ref look);
            }
            // on a repair stand or a wall rack the deck rests on the arms (spot = top of the arms)
            Vector3 pos = spot.position;
            if (repair) pos.y += 0.05f - spec.deckHeight;
            if (wall) pos.y += 0.09f - spec.deckHeight;
            var s = ScooterFactory.CreateDisplay(spec, pos, spot.rotation, look, repair || paint || wall);
            s.transform.SetParent(parent, true);
            if (fleet) AddTopBox(s);
            if (tagWait || tagReady) AddTag(s, tagReady);
            if (repair)
            {
                // the front wheel is off for the repair
                var v = s.GetComponent<ScooterVisuals>();
                if (v != null && v.frontSpin != null)
                    foreach (var r in v.frontSpin.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
        }

        static bool Has(string[] flags, string f)
        {
            foreach (var x in flags) if (x == f) return true;
            return false;
        }

        /// <summary>Keeps a recipe inside the lists the game actually has.</summary>
        static void ClampLook(ref ScooterCustomization look)
        {
            look.body = Mathf.Clamp(look.body, 0, ScooterLook.BodyPaints.Length - 1);
            look.accent = Mathf.Clamp(look.accent, 0, ScooterLook.AccentPaints.Length - 1);
            look.rims = Mathf.Clamp(look.rims, 0, ScooterLook.RimFinishes.Length);
            look.grips = Mathf.Clamp(look.grips, 0, ScooterLook.GripColors.Length);
            look.calipers = Mathf.Clamp(look.calipers, 0, ScooterLook.CaliperColors.Length);
            look.led = Mathf.Clamp(look.led, 0, ScooterLook.LedColors.Length);
        }

        /// <summary>Workshop job tag hanging from the right grip: orange = waiting, green = ready.</summary>
        static void AddTag(ScooterController s, bool ready)
        {
            if (s.gripRight == null) return;
            var md = new MeshData();
            md.AddBox(new Vector3(0f, -0.012f, 0f), new Vector3(0.006f, 0.13f, 0.006f), Quaternion.identity, Vector2.one);
            md.AddBox(new Vector3(0f, -0.13f, 0f), new Vector3(0.075f, 0.11f, 0.004f), Quaternion.Euler(0f, 0f, 6f), Vector2.one);
            var go = new GameObject("JobTag");
            go.transform.SetParent(s.gripRight, false);
            go.transform.localPosition = new Vector3(0.03f, -0.02f, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 70f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = md.ToMesh("JobTag");
            go.AddComponent<MeshRenderer>().sharedMaterial = ready
                ? MaterialLibrary.Lit("job_tag_green", new Color(0.2f, 0.8f, 0.45f), 0.3f)
                : MaterialLibrary.Lit("job_tag_orange", new Color(1f, 0.55f, 0.1f), 0.3f);
        }

        /// <summary>Red delivery box above the rear wheel of the depot's fleet.</summary>
        static void AddTopBox(ScooterController s)
        {
            var v = s.GetComponent<ScooterVisuals>();
            Transform root = v != null && v.visualRoot != null ? v.visualRoot : s.transform;
            float r = s.spec.wheelRadius, wb = s.spec.wheelbase;
            var md = new MeshData();
            md.AddBox(new Vector3(0f, 2f * r + 0.2f, -wb * 0.5f), new Vector3(0.34f, 0.3f, 0.34f), Quaternion.identity, Vector2.one);
            md.AddBox(new Vector3(0f, 2f * r + 0.03f, -wb * 0.5f), new Vector3(0.06f, 0.06f, 0.3f), Quaternion.identity, Vector2.one);
            var go = new GameObject("TopBox");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = md.ToMesh("TopBox");
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit("delivery_box_red", new Color(0.78f, 0.1f, 0.08f), 0.45f);
            var stripe = new MeshData();
            stripe.AddBox(new Vector3(0f, 2f * r + 0.24f, -wb * 0.5f), new Vector3(0.35f, 0.05f, 0.35f), Quaternion.identity, Vector2.one, BoxFaces.Sides);
            var sg = new GameObject("TopBoxStripe");
            sg.transform.SetParent(root, false);
            sg.AddComponent<MeshFilter>().sharedMesh = stripe.ToMesh("TopBoxStripe");
            sg.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit("delivery_box_stripe", new Color(0.95f, 0.95f, 0.94f), 0.4f);
        }

        // ------------------------------------------------------------------ stage and lift

        static void Kill(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        /// <summary>Puts a model on the showroom turntable (shown with the given paint).</summary>
        public void ShowOnStage(string shopId, string specId) => ShowOnStage(Get(shopId), specId, ScooterCustomization.Factory(specId));

        void ShowOnStage(Shop s, string specId, ScooterCustomization? look)
        {
            if (s == null || s.stage == null) return;
            if (s.onStage != null && s.stageId == specId) return;
            var spec = ScooterCatalog.Get(specId);
            if (spec == null) return;
            if (s.onStage != null) Kill(s.onStage.gameObject);
            var display = ScooterFactory.CreateDisplay(spec, s.stage.position + Vector3.up * DiscHeight, s.stage.rotation, look, true);
            display.transform.SetParent(s.stage, true);
            s.onStage = display;
            s.stageId = specId;
        }

        /// <summary>Height of the turntable discs (the models stand on top).</summary>
        public const float DiscHeight = 0.06f;

        public static Material TurntableMaterial => MaterialLibrary.Lit("turntable_white", new Color(0.93f, 0.93f, 0.94f), 0.78f, 0.05f);

        /// <summary>Yaw of a stage (degrees), for the finger controls.</summary>
        public float StageYaw(string shopId)
        {
            var s = Get(shopId);
            return s != null && s.stage != null ? s.stage.eulerAngles.y : 0f;
        }

        /// <summary>Turns a stage by hand: the automatic rotation stops while the panel is open.</summary>
        public void SetStageYaw(string shopId, float yaw)
        {
            var s = Get(shopId);
            if (s == null || s.stage == null) return;
            s.userControl = true;
            if (presenting == s) presenting = null;
            s.stage.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>The Custom Lab lift shows the player's scooter in service, with its paint.</summary>
        public void ShowPlayersScooter(Shop s)
        {
            if (s == null || s.stage == null) return;
            var profile = PlayerProfile.Ensure();
            var spec = ScooterCatalog.Get(profile.currentScooter) ?? ScooterCatalog.Starter;
            if (s.onStage != null) Kill(s.onStage.gameObject);
            s.onStage = ScooterFactory.CreateDisplay(spec, s.stage.position + Vector3.up * DiscHeight, s.stage.rotation, null, true);
            s.onStage.transform.SetParent(s.stage, true);
            s.stageId = spec.id;
        }

        /// <summary>Shows another of the player's scooters on the lift.</summary>
        public void ShowOnLift(string specId)
        {
            var s = Get("custom");
            if (s == null || s.stage == null) return;
            var spec = ScooterCatalog.Get(specId);
            if (spec == null) return;
            if (s.onStage != null) Kill(s.onStage.gameObject);
            s.onStage = ScooterFactory.CreateDisplay(spec, s.stage.position + Vector3.up * DiscHeight, s.stage.rotation, null, true);
            s.onStage.transform.SetParent(s.stage, true);
            s.stageId = spec.id;
        }

        /// <summary>Repaints what stands on a stage after a change in the Custom Lab.</summary>
        public void RefreshStage(string shopId)
        {
            var s = Get(shopId);
            if (s != null && s.onStage != null) ScooterModelBuilder.ApplyLook(s.onStage);
        }

        /// <summary>Camera position to frame a stage (used by the shop menus).</summary>
        Shop presenting;
        float presentYaw, presentTime;

        /// <summary>
        /// Turns the showroom turntable so the model shows its side to the showcase camera,
        /// then swings it gently while the panel stays open.
        /// </summary>
        public void Present(string shopId, Vector3 cameraPos)
        {
            var s = Get(shopId);
            if (s == null || s.stage == null) return;
            Vector3 view = s.stage.position - cameraPos;
            view.y = 0f;
            if (view.sqrMagnitude < 1e-4f) return;
            // the scooter's forward across the view, nose a little towards the camera
            float viewYaw = Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg;
            presentYaw = viewYaw - 90f - 25f;
            presentTime = 0f;
            presenting = s;
            if (s.onStage != null)
            {
                // the display may sit at an angle on the disc: align the scooter, not the disc
                float local = s.onStage.transform.eulerAngles.y - s.stage.eulerAngles.y;
                presentYaw -= local;
            }
            s.stage.rotation = Quaternion.Euler(0f, presentYaw, 0f);
        }

        public bool StageView(string shopId, out Vector3 cameraPos, out Vector3 target)
        {
            cameraPos = target = Vector3.zero;
            var s = Get(shopId);
            if (s == null || s.stage == null) return false;
            var L = s.layout;
            if (shopId == "pets")
            {
                target = s.stage.position + Vector3.up * 0.3f;
                Vector3 side = (L.Front * 0.9f + (L.rotation * Vector3.right) * 0.45f).normalized;
                cameraPos = target + side * 4.2f + Vector3.up * 1.4f;
                return true;
            }
            target = s.stage.position + Vector3.up * 0.62f;
            // from the door side, a little to the right, slightly above: close enough for the
            // model to fill the free part of the screen
            Vector3 dir = (L.Front * 0.85f + (L.rotation * Vector3.right) * 0.55f).normalized;
            cameraPos = target + dir * 2.9f + Vector3.up * 0.55f;
            return true;
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (player == null) return;
            Vector3 p = player.CurrentScooter != null ? player.CurrentScooter.transform.position : player.transform.position;
            checkTimer -= Time.unscaledDeltaTime;
            if (checkTimer <= 0f)
            {
                checkTimer = 0.25f;
                ShopLayout now = null;
                foreach (var s in shops)
                {
                    bool near = (s.layout.center - p).sqrMagnitude < activeRadius * activeRadius;
                    if (near != s.active)
                    {
                        s.active = near;
                        s.root.SetActive(near);
                    }
                    if (s.layout.Contains(p)) now = s.layout;
                }
                if (now != inside)
                {
                    inside = now;
                    if (now != null) Entered?.Invoke(now);
                }
            }
            float dt = Time.deltaTime, udt = Time.unscaledDeltaTime;
            foreach (var s in shops)
            {
                if (!s.active) continue;
                // doors: open for the player on foot or riding, earlier when riding fast
                Vector3 d = p - s.layout.door;
                d.y = 0f;
                float reach = 3.2f + (player.CurrentScooter != null ? Mathf.Abs(player.CurrentScooter.ForwardSpeed) * 0.75f : 0f);
                float target = d.sqrMagnitude < reach * reach ? 1f : 0f;
                if (!Mathf.Approximately(s.doorOpen, target))
                {
                    s.doorOpen = Mathf.MoveTowards(s.doorOpen, target, dt * (target > 0.5f ? 2.6f : 1.4f));
                    float e = s.doorOpen * s.doorOpen * (3f - 2f * s.doorOpen);
                    if (s.doorLeft != null) s.doorLeft.position = s.doorLeftClosed - s.doorSlide * e;
                    if (s.doorRight != null) s.doorRight.position = s.doorRightClosed + s.doorSlide * e;
                }
                if (s.userControl && !ThirdPersonCamera.InShowcase) s.userControl = false;
                if (s.rotateStage && s.stage != null && !s.userControl)
                {
                    if (presenting == s && ThirdPersonCamera.InShowcase)
                    {
                        // while the buy panel is open: a slow swing around the side view
                        presentTime += udt;
                        float yaw = presentYaw + 32f * Mathf.Sin(presentTime * 0.45f);
                        s.stage.rotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                    else s.stage.Rotate(0f, 14f * udt, 0f, Space.World);
                }
            }
        }
    }
}
