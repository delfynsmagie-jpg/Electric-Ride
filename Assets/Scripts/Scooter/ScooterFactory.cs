using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// Builds a complete scooter: rigid body, colliders, physics controller, detailed
    /// procedural 3D model with separate moving parts, lights and sound.
    /// </summary>
    public static class ScooterFactory
    {
        public const float RakeDegrees = 14f;
        static PhysicsMaterial frictionless;

        public static ScooterController Create(ScooterSpec spec, Vector3 position, Quaternion rotation,
            bool withVisuals = true, bool withAudio = true)
        {
            var root = new GameObject("Scooter_" + spec.id) { layer = GameLayers.Actors };
            root.transform.SetPositionAndRotation(position, rotation);
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;

            if (frictionless == null)
            {
                frictionless = new PhysicsMaterial("Frictionless")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    bounciness = 0.05f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            float r = spec.wheelRadius;
            float wb = spec.wheelbase;
            // deck: only its top plate collides, kept above kerb height so the wheels can roll
            // onto pavements (the wheels are probed like discs by the controller)
            var deck = root.AddComponent<BoxCollider>();
            float deckBottom = Mathf.Max(spec.deckHeight - 0.03f, 0.1f);
            float deckTop = Mathf.Max(spec.deckHeight, deckBottom + 0.02f);
            deck.center = new Vector3(0f, (deckTop + deckBottom) * 0.5f, 0f);
            deck.size = new Vector3(spec.deckWidth, deckTop - deckBottom, spec.deckLength + 0.05f);
            deck.sharedMaterial = frictionless;
            // stem
            var stem = root.AddComponent<CapsuleCollider>();
            stem.direction = 1;
            stem.radius = 0.06f;
            float stemZ = wb * 0.5f - Mathf.Tan(RakeDegrees * Mathf.Deg2Rad) * (spec.handlebarHeight - r) * 0.5f;
            stem.center = new Vector3(0f, (spec.handlebarHeight + 2f * r) * 0.5f, stemZ);
            stem.height = spec.handlebarHeight - 2f * r + 0.12f;
            stem.sharedMaterial = frictionless;
            // small bumpers ahead of the front tyre and behind the rear one: they stop the
            // wheels from entering walls but stay above kerbs
            foreach (float sz in new[] { 1f, -1f })
            {
                var sphere = root.AddComponent<SphereCollider>();
                sphere.radius = 0.05f;
                sphere.center = new Vector3(0f, Mathf.Max(r + 0.02f, 0.16f), sz * (wb * 0.5f + r - 0.03f));
                sphere.sharedMaterial = frictionless;
            }
            // rider body, enabled while riding
            var riderCol = root.AddComponent<CapsuleCollider>();
            riderCol.direction = 1;
            riderCol.radius = 0.22f;
            riderCol.height = 1.45f;
            riderCol.center = new Vector3(0f, spec.deckHeight + 0.88f, -0.02f);
            riderCol.sharedMaterial = frictionless;
            riderCol.enabled = false;

            var ctrl = root.AddComponent<ScooterController>();
            CreateMountPoints(root.transform, spec, ctrl);
            ctrl.Initialize(spec, riderCol);

            if (withVisuals) ScooterModelBuilder.Build(root.transform, ctrl);
            if (withAudio) root.AddComponent<ScooterAudio>().controller = ctrl;
            // burns leave smoke and black marks (playable scooters, not the shop displays)
            if (withVisuals && withAudio) root.AddComponent<ScooterBurnoutFx>();
            return ctrl;
        }

        /// <summary>
        /// A scooter shown in a shop: same detailed model, no physics, no sound, lights and
        /// dashboard off. 'look' is its paint (null = the player's own customisation).
        /// </summary>
        public static ScooterController CreateDisplay(ScooterSpec spec, Vector3 position, Quaternion rotation,
            ScooterCustomization? look, bool upright)
        {
            ScooterLook.Override = look;
            ScooterController ctrl;
            try { ctrl = Create(spec, position, rotation, true, false); }
            finally { ScooterLook.Override = null; }
            ctrl.gameObject.name = "Display_" + spec.id;
            // Create() parks the scooter, which drops it onto the first floor found below:
            // a display stays exactly where the shop put it (repair stand, wall rack, lift)
            ctrl.transform.SetPositionAndRotation(position, rotation);
            if (ctrl.Body != null)
            {
                ctrl.Body.position = position;
                ctrl.Body.rotation = rotation;
            }
            var visuals = ctrl.GetComponent<ScooterVisuals>();
            if (visuals != null)
            {
                if (visuals.headlight != null) visuals.headlight.enabled = false;
                visuals.headlight = null;
                visuals.upright = upright;
                visuals.Evaluate(1f, true);
            }
            var dash = ctrl.GetComponent<ScooterDashboard>();
            if (dash != null) dash.enabled = false;
            foreach (var l in ctrl.GetComponentsInChildren<Light>(true)) l.enabled = false;
            ctrl.enabled = false;
            return ctrl;
        }

        static void CreateMountPoints(Transform root, ScooterSpec spec, ScooterController ctrl)
        {
            ctrl.riderAnchor = NewChild(root, "RiderAnchor", new Vector3(0f, spec.deckHeight, -0.03f));
            float frontFootZ = spec.deckLength * 0.5f - 0.13f;
            float rearFootZ = -spec.deckLength * 0.5f + 0.12f;
            ctrl.footFront = NewChild(root, "FootFront", new Vector3(0.035f, spec.deckHeight, frontFootZ));
            ctrl.footRear = NewChild(root, "FootRear", new Vector3(-0.035f, spec.deckHeight, rearFootZ));
            float rake = RakeDegrees * Mathf.Deg2Rad;
            float barZ = spec.wheelbase * 0.5f - Mathf.Tan(rake) * (spec.handlebarHeight - spec.wheelRadius);
            float half = spec.handlebarWidth * 0.5f - 0.055f;
            ctrl.gripLeft = NewChild(root, "GripLeft", new Vector3(-half, spec.handlebarHeight, barZ));
            ctrl.gripRight = NewChild(root, "GripRight", new Vector3(half, spec.handlebarHeight, barZ));
        }

        static Transform NewChild(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name) { layer = GameLayers.Actors }.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }
    }

    /// <summary>Collects geometry per material and emits one renderer per material.</summary>
    public sealed class PartBuilder
    {
        readonly Dictionary<Material, MeshData> parts = new Dictionary<Material, MeshData>();

        public MeshData this[Material m]
        {
            get
            {
                if (!parts.TryGetValue(m, out var d))
                {
                    d = new MeshData();
                    parts[m] = d;
                }
                return d;
            }
        }

        public void Emit(Transform parent, string name, bool castShadows = true)
        {
            foreach (var pair in parts)
            {
                if (pair.Value.VertexCount == 0) continue;
                var go = new GameObject(name + "_" + pair.Key.name) { layer = parent.gameObject.layer };
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = pair.Value.ToMesh(go.name);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = pair.Key;
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            parts.Clear();
        }
    }
}
