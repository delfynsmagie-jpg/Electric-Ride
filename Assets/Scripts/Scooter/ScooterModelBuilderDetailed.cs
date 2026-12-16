using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElectricRide.Scooter
{
    public static partial class ScooterModelBuilder
    {
        /// <summary>
        /// Assembles the detailed Blender model: every part goes under the same moving
        /// transforms as the procedural model, so ScooterVisuals animates both the same way.
        /// Two levels of detail are combined in a LODGroup.
        /// </summary>
        static bool BuildDetailed(Transform root, ScooterController ctrl, ScooterMeshAsset asset)
        {
            foreach (var required in new[] { "body", "steer", "front_wheel", "rear_wheel" })
                if (!asset.Has(required)) return false;

            var s = ctrl.spec;
            var look = ScooterLook.For(s);
            float r = s.wheelRadius, wb = s.wheelbase, rake = ScooterFactory.RakeDegrees;
            var mats = new DetailedMaterials(s, look, null, null, null, null);
            var lod0 = new List<Renderer>();
            var lod1 = new List<Renderer>();
            var slots = root.gameObject.AddComponent<ScooterPaintSlots>();

            var vis = NewNode("Visual", root, Vector3.zero, Quaternion.identity);
            var visuals = root.gameObject.AddComponent<ScooterVisuals>();
            visuals.controller = ctrl;
            visuals.visualRoot = vis;
            visuals.rakeDegrees = rake;
            visuals.headlightMat = mats.head;
            visuals.tailLightMat = mats.tail;
            visuals.displayMat = mats.screen;
            visuals.stemLedMat = mats.stemLed;
            visuals.stemLedColor = look.led;

            var parts = new PartAttacher(asset, mats, lod0, lod1, slots);
            parts.Attach("body", vis);

            // kickstand
            if (asset.TryGetVector("kickstand", out var kickPos))
            {
                var kick = NewNode("Kickstand", vis, kickPos, Quaternion.identity);
                parts.Attach("kickstand", kick);
                visuals.kickstand = kick;
            }

            // steering: pivot on the front axle, raked like the steering axis
            Vector3 hub = new Vector3(0f, r, wb * 0.5f);
            var pivot = NewNode("SteerPivot", vis, hub, Quaternion.Euler(-rake, 0f, 0f));
            var steer = NewNode("Steer", pivot, Vector3.zero, Quaternion.identity);
            visuals.steer = steer;
            parts.Attach("steer", steer);
            var fHolder = NewNode("FrontHolder", steer, Vector3.zero, Quaternion.identity);
            visuals.frontHolder = fHolder;
            parts.Attach("fork_lower", fHolder);
            var fUpright = NewNode("FrontUpright", fHolder, Vector3.zero, Quaternion.Euler(rake, 0f, 0f));
            parts.Attach("front_static", fUpright);
            var fSpin = NewNode("FrontSpin", fUpright, Vector3.zero, Quaternion.identity);
            visuals.frontSpin = fSpin;
            parts.Attach("front_wheel", fSpin);

            // live dashboard on the display surface (found from the screen's 0..1 UVs)
            var display = steer.gameObject.AddComponent<ScooterDashboard>();
            display.controller = ctrl;
            display.screenMaterial = mats.screen;
            foreach (var p in asset.PartsNamed("steer"))
                if (p.lod == 0 && FindScreen(p, out var c0, out var right, out var up))
                {
                    display.center = c0;
                    display.right = right;
                    display.up = up;
                }
            visuals.displayOnColor = new Color(0.02f, 0.03f, 0.04f);
            if (look.warmLight) visuals.headlightOnColor = new Color(5f, 4.1f, 2.6f);

            // headlight beam (night only)
            var lightGo = new GameObject("HeadlightBeam");
            lightGo.transform.SetParent(steer, false);
            lightGo.transform.localPosition = asset.TryGetVector("headlight", out var hl) ? hl : new Vector3(0f, 0.8f, 0.05f);
            lightGo.transform.localRotation = Quaternion.Euler(rake + 8f, 0f, 0f);
            var beam = lightGo.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.range = 22f;
            beam.spotAngle = 65f;
            beam.intensity = 2.5f;
            beam.color = new Color(1f, 0.97f, 0.9f);
            beam.enabled = false;
            visuals.headlight = beam;

            // grips follow the handlebar
            float barY = (s.handlebarHeight - r) / Mathf.Cos(rake * Mathf.Deg2Rad);
            float half = s.handlebarWidth * 0.5f;
            ctrl.gripLeft.SetParent(steer, true);
            ctrl.gripRight.SetParent(steer, true);
            ctrl.gripLeft.localPosition = new Vector3(-(half - 0.055f), barY, 0f);
            ctrl.gripRight.localPosition = new Vector3(half - 0.055f, barY, 0f);

            // rear wheel, swing arm and shock
            Vector3 rearHub = new Vector3(0f, r, -wb * 0.5f);
            var rHolder = NewNode("RearHolder", vis, rearHub, Quaternion.identity);
            visuals.rearHolder = rHolder;
            parts.Attach("rear_static", rHolder);
            var rSpin = NewNode("RearSpin", rHolder, Vector3.zero, Quaternion.identity);
            visuals.rearSpin = rSpin;
            parts.Attach("rear_wheel", rSpin);
            if (asset.Has("rear_arm") && asset.TryGetVector("arm_pivot", out var armPivot))
            {
                var arm = NewNode("RearArm", vis, armPivot, Quaternion.identity);
                parts.Attach("rear_arm", arm);
                visuals.rearArm = arm;
                visuals.rearArmLength = new Vector2(rearHub.y - armPivot.y, rearHub.z - armPivot.z).magnitude;
            }
            if (asset.Has("rear_shock") && asset.TryGetVector("spring_top", out var springTop))
            {
                var top = NewNode("RearSpringTop", vis, springTop, Quaternion.identity);
                var spring = NewNode("RearSpring", vis, Vector3.zero, Quaternion.identity);
                parts.Attach("rear_shock", spring);
                visuals.rearSpring = spring;
                visuals.rearSpringTop = top;
                if (asset.TryGetVector("spring_bottom", out var bottom)) visuals.rearSpringBottomOffset = bottom;
                visuals.rearSpringLength = 0.12f;
            }

            // Custom Lab parts: every variant is built, the chosen one is shown
            var partSlots = root.gameObject.AddComponent<ScooterPartSlots>();
            AttachVariants(parts, asset, partSlots, "front_spokes_", fSpin);
            AttachVariants(parts, asset, partSlots, "rear_spokes_", rSpin);
            AttachVariants(parts, asset, partSlots, "acc_mirrors_", steer);
            AttachVariants(parts, asset, partSlots, "acc_screen_", steer);
            AttachVariants(parts, asset, partSlots, "acc_phone_", steer);
            AttachVariants(parts, asset, partSlots, "acc_rear_", vis);
            partSlots.Apply(look);

            // close-up detail and a lighter distant version
            var group = vis.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(0.16f, lod0.ToArray()),
                new LOD(0.012f, lod1.ToArray())
            });
            group.RecalculateBounds();

            // feet / rider anchor follow the leaning visual root
            ctrl.riderAnchor.SetParent(vis, true);
            ctrl.footFront.SetParent(vis, true);
            ctrl.footRear.SetParent(vis, true);
            visuals.riderAnchor = ctrl.riderAnchor;
            visuals.gripLeft = ctrl.gripLeft;
            visuals.gripRight = ctrl.gripRight;
            visuals.footFront = ctrl.footFront;
            visuals.footRear = ctrl.footRear;
            return true;
        }

        static void AttachVariants(PartAttacher parts, ScooterMeshAsset asset, ScooterPartSlots slots, string prefix, Transform parent)
        {
            for (int k = 0; k < 8; k++)
            {
                string name = prefix + k;
                if (!asset.Has(name) || !ScooterParts.ParseVariant(name, out var slot, out var index)) continue;
                var holder = NewNode(name, parent, Vector3.zero, Quaternion.identity);
                parts.Attach(name, holder);
                slots.entries.Add(new ScooterPartSlots.Entry { slot = slot, index = index, node = holder.gameObject });
            }
        }

        /// <summary>
        /// Repaints a detailed scooter with the garage choices (colours, LEDs, headlight tint)
        /// without rebuilding it, so a rider can stay on board.
        /// </summary>
        public static void ApplyLook(ScooterController ctrl)
        {
            if (ctrl == null) return;
            var slots = ctrl.GetComponent<ScooterPaintSlots>();
            var visuals = ctrl.GetComponent<ScooterVisuals>();
            if (slots == null || visuals == null) return;
            var look = ScooterLook.For(ctrl.spec);
            var mats = new DetailedMaterials(ctrl.spec, look, visuals.headlightMat, visuals.tailLightMat, visuals.displayMat, visuals.stemLedMat);
            visuals.stemLedMat = mats.stemLed;
            visuals.stemLedColor = look.led;
            visuals.RefreshLights();
            for (int i = 0; i < slots.renderers.Count; i++)
            {
                var r = slots.renderers[i];
                if (r == null) continue;
                var names = slots.names[i].materials;
                var list = new Material[names.Length];
                for (int k = 0; k < list.Length; k++) list[k] = mats.Get(names[k]);
                r.sharedMaterials = list;
            }
            visuals.headlightOnColor = look.warmLight ? new Color(5f, 4.1f, 2.6f) : new Color(5f, 5f, 4.6f);
            var partSlots = ctrl.GetComponent<ScooterPartSlots>();
            if (partSlots != null) partSlots.Apply(look);
            visuals.Evaluate(0f, true);
        }

        /// <summary>Finds the display rectangle: corner (0,0), u and v edges, from the screen submesh.</summary>
        static bool FindScreen(ScooterMeshAsset.Part part, out Vector3 center, out Vector3 right, out Vector3 up)
        {
            center = right = up = Vector3.zero;
            int sub = System.Array.IndexOf(part.materials, "screen");
            if (sub < 0) return false;
            var verts = part.mesh.vertices;
            var uvs = new List<Vector2>();
            part.mesh.GetUVs(0, uvs);
            var tris = part.mesh.GetTriangles(sub);
            Vector3? p00 = null, p10 = null, p01 = null, p11 = null;
            foreach (int i in tris)
            {
                Vector2 uv = uvs[i];
                if (uv.x < 0.5f && uv.y < 0.5f) p00 = verts[i];
                else if (uv.x > 0.5f && uv.y < 0.5f) p10 = verts[i];
                else if (uv.x < 0.5f && uv.y > 0.5f) p01 = verts[i];
                else p11 = verts[i];
            }
            if (!p00.HasValue || !p10.HasValue || !p01.HasValue || !p11.HasValue) return false;
            right = p10.Value - p00.Value;
            up = p01.Value - p00.Value;
            center = (p00.Value + p10.Value + p01.Value + p11.Value) * 0.25f;
            return true;
        }

        /// <summary>Instantiates every LOD of a named part under a transform.</summary>
        sealed class PartAttacher
        {
            readonly ScooterMeshAsset asset;
            readonly DetailedMaterials mats;
            readonly List<Renderer> lod0, lod1;
            readonly ScooterPaintSlots slots;

            public PartAttacher(ScooterMeshAsset asset, DetailedMaterials mats, List<Renderer> lod0, List<Renderer> lod1, ScooterPaintSlots slots)
            {
                this.asset = asset;
                this.mats = mats;
                this.lod0 = lod0;
                this.lod1 = lod1;
                this.slots = slots;
            }

            public void Attach(string part, Transform parent)
            {
                foreach (var p in asset.PartsNamed(part))
                {
                    var go = new GameObject(part + "_LOD" + p.lod) { layer = GameLayers.Actors };
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    var list = new Material[p.materials.Length];
                    for (int i = 0; i < list.Length; i++) list[i] = mats.Get(p.materials[i]);
                    mr.sharedMaterials = list;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    (p.lod == 0 ? lod0 : lod1).Add(mr);
                    slots.renderers.Add(mr);
                    slots.names.Add(new ScooterPaintSlots.Names { materials = p.materials });
                }
            }
        }

        static Transform NewNode(string name, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            var t = new GameObject(name) { layer = GameLayers.Actors }.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = localRot;
            return t;
        }

        /// <summary>Material set of one scooter, by the material names used in Blender.</summary>
        sealed class DetailedMaterials
        {
            public readonly Material head, tail, screen, signal, stemLed;
            readonly Dictionary<string, Material> map = new Dictionary<string, Material>();

            public DetailedMaterials(ScooterSpec s, ScooterLook look, Material keepHead, Material keepTail, Material keepScreen, Material keepStemLed)
            {
                string body = Hex(look.body), accent = Hex(look.accent);
                map["paint"] = MaterialLibrary.Lit("scd_paint_" + body, look.body, 0.66f, 0.3f);
                map["accent"] = MaterialLibrary.Lit("scd_accent_" + accent, look.accent, 0.6f, 0.2f);
                map["deck_grip"] = MaterialLibrary.Lit("scd_grip_" + Hex(look.deck), look.deck * 1.6f + new Color(0.02f, 0.02f, 0.02f), 0.06f, 0f,
                    ProceduralTextures.DeckGrip(), new Vector2(0.5f, 0.5f));
                map["rubber"] = MaterialLibrary.Lit("scd_rubber", new Color(0.035f, 0.035f, 0.038f), 0.32f);
                map["tire"] = MaterialLibrary.Lit("scd_tire", new Color(0.03f, 0.03f, 0.033f), 0.18f);
                map["alu"] = MaterialLibrary.Lit("scd_alu", new Color(0.64f, 0.65f, 0.68f), 0.68f, 0.9f);
                map["steel"] = MaterialLibrary.Lit("scd_steel", new Color(0.74f, 0.74f, 0.76f), 0.78f, 0.95f);
                map["black"] = MaterialLibrary.Lit("scd_black", new Color(0.03f, 0.03f, 0.034f), 0.6f, 0.55f);
                map["plastic"] = MaterialLibrary.Lit("scd_plastic", new Color(0.045f, 0.045f, 0.05f), 0.45f);
                map["disc"] = MaterialLibrary.Lit("scd_disc", new Color(0.78f, 0.78f, 0.8f), 0.82f, 0.95f);
                map["chrome"] = MaterialLibrary.Lit("scd_chrome", new Color(0.86f, 0.86f, 0.88f), 0.93f, 1f);
                map["cable"] = MaterialLibrary.Lit("scd_cable", new Color(0.02f, 0.02f, 0.022f), 0.45f);
                map["gold"] = MaterialLibrary.Lit("scd_gold", new Color(0.83f, 0.6f, 0.2f), 0.82f, 1f);
                map["carbon"] = MaterialLibrary.Lit("scd_carbon", new Color(1f, 1f, 1f), 0.78f, 0.2f, ProceduralTextures.Carbon(), new Vector2(6f, 6f));
                map["visor"] = MaterialLibrary.Glass("scd_visor", new Color(0.1f, 0.12f, 0.15f, 0.42f));
                map["mirror"] = map["chrome"];
                map["phone_screen"] = MaterialLibrary.Emissive("scd_phone", new Color(0.03f, 0.05f, 0.08f), new Color(0.05f, 0.11f, 0.2f));
                map["caliper"] = look.caliper.HasValue
                    ? MaterialLibrary.Lit("scd_caliper_" + Hex(look.caliper.Value.color), look.caliper.Value.color, 0.62f, 0.35f)
                    : s.category >= 3 ? map["accent"] : MaterialLibrary.Lit("scd_caliper", new Color(0.06f, 0.06f, 0.065f), 0.5f, 0.4f);
                Color springCol = look.spring.HasValue ? look.spring.Value.color : look.accent;
                map["spring"] = MaterialLibrary.Lit("scd_spring_" + Hex(springCol), springCol, 0.62f, 0.4f);
                string led = Hex(look.led);
                map["glow"] = MaterialLibrary.Emissive("scd_glow_" + led + (look.underglow ? "_on" : "_off"), look.led, look.underglow ? look.led * 2.2f : Color.black);
                // wheels: factory alu on city models, black on the fast ones
                if (look.rim.HasValue)
                {
                    var rc = look.rim.Value.color;
                    bool shiny = look.rim.Value.name == "Chrome";
                    map["rim"] = MaterialLibrary.Lit("scd_rim_" + Hex(rc), rc, shiny ? 0.93f : 0.72f, 0.9f);
                }
                else map["rim"] = s.adminOnly ? map["gold"] : s.category <= 2 ? map["alu"] : map["black"];
                map["grip"] = look.grip.HasValue
                    ? MaterialLibrary.Lit("scd_gripc_" + Hex(look.grip.Value.color), look.grip.Value.color, look.grip.Value.name.StartsWith("Cuir") ? 0.42f : 0.3f)
                    : map["rubber"];
                map["reflector"] = MaterialLibrary.Emissive("scd_reflector", new Color(1f, 0.45f, 0.05f), new Color(0.35f, 0.12f, 0f));
                // per-scooter instances: the lights are switched on and off individually
                head = keepHead != null ? keepHead : MaterialLibrary.CreateEmissiveInstance("scd_headlight", new Color(0.92f, 0.94f, 0.97f), Color.black);
                tail = keepTail != null ? keepTail : MaterialLibrary.CreateEmissiveInstance("scd_taillight", new Color(0.45f, 0.02f, 0.02f), Color.black);
                signal = MaterialLibrary.Emissive("scd_signal", new Color(0.9f, 0.45f, 0.02f), new Color(0.25f, 0.1f, 0f));
                screen = keepScreen != null ? keepScreen : MaterialLibrary.CreateEmissiveInstance("scd_screen", new Color(0.01f, 0.012f, 0.015f), Color.black);
                map["light_head"] = head;
                map["light_tail"] = tail;
                map["light_signal"] = signal;
                map["screen"] = screen;
                // stem LED strips: diffuser tinted with the LED colour, lit by ScooterVisuals
                stemLed = keepStemLed != null ? keepStemLed : MaterialLibrary.CreateEmissiveInstance("scd_stemled", Color.Lerp(look.led, Color.white, 0.55f) * 0.55f, Color.black);
                if (keepStemLed != null) keepStemLed.SetColor("_BaseColor", Color.Lerp(look.led, Color.white, 0.55f) * 0.55f);
                map["stem_led"] = stemLed;
            }

            public Material Get(string name)
            {
                return map.TryGetValue(name, out var m) ? m : map["paint"];
            }
        }
    }
}
