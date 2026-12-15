using System.Collections.Generic;
using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Pets
{
    /// <summary>The animated parts of a pet, found by PetAnimator.</summary>
    public sealed class PetRig : MonoBehaviour
    {
        public PetCatalog.Species species;
        public Transform model, body, head, tail, legFL, legFR, legBL, legBR;
        public Vector3 bodyRest;
        public readonly List<Renderer> renderers = new List<Renderer>();
        public readonly Dictionary<string, List<Renderer>> byMaterial = new Dictionary<string, List<Renderer>>();
        public readonly Dictionary<Renderer, string[]> slots = new Dictionary<Renderer, string[]>();
    }

    /// <summary>
    /// Builds a pet from its Blender model (tools/make_pets.py): rigid parts on pivots,
    /// coloured by coat and collar, with a close and a distant level of detail.
    /// </summary>
    public static class PetModel
    {
        public const string Folder = "ElectricRide/Pets/";
        static readonly string[] Parts = { "body", "head", "tail", "leg_fl", "leg_fr", "leg_bl", "leg_br" };

        public static PetRig Build(Transform parent, PetCatalog.Species sp, PetCatalog.Coat coat, int collar, string name)
        {
            var root = new GameObject("Pet_" + (string.IsNullOrEmpty(name) ? sp.id : name));
            if (parent != null) root.transform.SetParent(parent, false);
            var rig = root.AddComponent<PetRig>();
            rig.species = sp;
            rig.model = new GameObject("Model").transform;
            rig.model.SetParent(root.transform, false);
            rig.model.localScale = Vector3.one * sp.scale;

            var asset = ScooterMeshAsset.LoadPath(Folder, sp.id);
            var nodes = new Dictionary<string, Transform>();
            rig.body = Node("Body", rig.model, Pivot(asset, "body"));
            nodes["body"] = rig.body;
            foreach (var part in Parts)
            {
                if (part == "body") continue;
                nodes[part] = Node(part, rig.body, Pivot(asset, part) - Pivot(asset, "body"));
            }
            rig.head = nodes["head"];
            rig.tail = nodes["tail"];
            rig.legFL = nodes["leg_fl"];
            rig.legFR = nodes["leg_fr"];
            rig.legBL = nodes["leg_bl"];
            rig.legBR = nodes["leg_br"];
            rig.bodyRest = rig.body.localPosition;

            var lod0 = new List<Renderer>();
            var lod1 = new List<Renderer>();
            if (asset != null)
            {
                foreach (var p in asset.parts)
                {
                    if (!nodes.TryGetValue(p.name, out var node)) continue;
                    var go = new GameObject(p.name + "_lod" + p.lod);
                    go.transform.SetParent(node, false);
                    go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    rig.slots[mr] = p.materials;
                    rig.renderers.Add(mr);
                    (p.lod == 0 ? lod0 : lod1).Add(mr);
                }
            }
            else
            {
                // no model file: a plain stand-in so nothing breaks
                var stand = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.Destroy(stand.GetComponent<Collider>());
                stand.transform.SetParent(rig.body, false);
                stand.transform.localScale = new Vector3(0.25f, 0.2f, 0.25f);
                stand.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                stand.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var mr = stand.GetComponent<MeshRenderer>();
                rig.slots[mr] = new[] { "fur" };
                rig.renderers.Add(mr);
                lod0.Add(mr);
            }
            Recolor(rig, coat, collar);
            if (lod1.Count > 0)
            {
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.06f, lod0.ToArray()), new LOD(0.006f, lod1.ToArray()) });
                group.RecalculateBounds();
            }
            return rig;
        }

        static Vector3 Pivot(ScooterMeshAsset asset, string part)
        {
            if (asset != null && asset.TryGetVector("pivot_" + part, out var v)) return v;
            return Vector3.zero;
        }

        static Transform Node(string name, Transform parent, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Applies a coat and a collar colour (shop preview, adoption).</summary>
        public static void Recolor(PetRig rig, PetCatalog.Coat coat, int collar)
        {
            Color collarColor = PetCatalog.Collars[Mathf.Clamp(collar, 0, PetCatalog.Collars.Length - 1)];
            foreach (var kv in rig.slots)
            {
                var names = kv.Value;
                var mats = new Material[names.Length];
                for (int i = 0; i < names.Length; i++) mats[i] = Material(names[i], coat, collarColor);
                kv.Key.sharedMaterials = mats;
            }
        }

        static Material Material(string slot, PetCatalog.Coat coat, Color collar)
        {
            switch (slot)
            {
                case "fur2": return MaterialLibrary.Lit("pet_fur_" + Hex(coat.fur2), coat.fur2, 0.22f);
                case "nose": return MaterialLibrary.Lit("pet_nose_" + Hex(coat.nose), coat.nose, 0.55f);
                case "eye": return MaterialLibrary.Lit("pet_eye", new Color(0.02f, 0.015f, 0.01f), 0.93f);
                case "inner": return MaterialLibrary.Lit("pet_inner", new Color(0.9f, 0.55f, 0.58f), 0.35f);
                case "collar": return MaterialLibrary.Lit("pet_collar_" + Hex(collar), collar, 0.5f);
                case "tag": return MaterialLibrary.Lit("pet_tag", new Color(0.85f, 0.65f, 0.2f), 0.75f, 1f);
                default: return MaterialLibrary.Lit("pet_fur_" + Hex(coat.fur), coat.fur, 0.22f);
            }
        }
    }
}
