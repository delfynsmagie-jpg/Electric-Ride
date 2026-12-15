using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Player
{
    [System.Serializable]
    public struct Outfit
    {
        public Color skin, hair, top, topAccent, pants, shoes, helmet;
        /// <summary>Trousers drawn with the jeans fabric (tinted by 'pants').</summary>
        public bool denim;
        /// <summary>Shop mannequin: white plastic skin, no hair, no eyes.</summary>
        public bool mannequin;
        public bool helmetChrome;
        /// <summary>Woman's body (RiderF model) instead of the man's.</summary>
        public bool female;
        /// <summary>CharacterLooks.HairStyleNames index.</summary>
        public int hairStyle;

        public static Outfit Default => new Outfit
        {
            skin = new Color(0.86f, 0.66f, 0.52f),
            hair = new Color(0.12f, 0.08f, 0.05f),
            top = new Color(0.1f, 0.1f, 0.11f),
            topAccent = new Color(0.98f, 0.8f, 0.15f),
            pants = new Color(0.16f, 0.19f, 0.27f),
            shoes = new Color(0.92f, 0.92f, 0.9f),
            helmet = new Color(0.08f, 0.08f, 0.09f)
        };
    }

    /// <summary>
    /// Procedural humanoid made of separate bone transforms (no skinning), animated by
    /// HumanoidAnimator. It is the v0.1 stand-in until a rigged, redistributable
    /// character model is imported in phase 2; the animator API stays the same.
    /// </summary>
    public sealed class HumanoidRig : MonoBehaviour
    {
        public const float HipHeight = 0.95f;
        public const float UpperArm = 0.29f, LowerArm = 0.26f, HandLen = 0.09f;
        public const float UpperLeg = 0.43f, LowerLeg = 0.42f, AnkleHeight = 0.075f;

        public Transform hips, spine, chest, neck, head;
        public Transform upperArmL, lowerArmL, handL, upperArmR, lowerArmR, handR;
        public Transform upperLegL, lowerLegL, footL, upperLegR, lowerLegR, footR;
        public GameObject helmet, hair;

        public static HumanoidRig Build(Transform root, Outfit o)
        {
            var rig = root.gameObject.AddComponent<HumanoidRig>();
            var skin = MaterialLibrary.Lit("ch_skin_" + ColorUtility.ToHtmlStringRGB(o.skin), o.skin, 0.38f);
            var hairM = MaterialLibrary.Lit("ch_hair_" + ColorUtility.ToHtmlStringRGB(o.hair), o.hair, 0.3f);
            var top = MaterialLibrary.Lit("ch_top_" + ColorUtility.ToHtmlStringRGB(o.top), o.top, 0.18f);
            var accent = MaterialLibrary.Lit("ch_acc_" + ColorUtility.ToHtmlStringRGB(o.topAccent), o.topAccent, 0.25f);
            var pants = MaterialLibrary.Lit("ch_pants_" + ColorUtility.ToHtmlStringRGB(o.pants), o.pants, 0.15f);
            var shoes = MaterialLibrary.Lit("ch_shoes_" + ColorUtility.ToHtmlStringRGB(o.shoes), o.shoes, 0.35f);
            var dark = MaterialLibrary.Lit("ch_dark", new Color(0.05f, 0.05f, 0.06f), 0.5f);
            var helmetM = MaterialLibrary.Lit("ch_helmet_" + ColorUtility.ToHtmlStringRGB(o.helmet), o.helmet, 0.85f, 0.2f);
            var visor = MaterialLibrary.Lit("ch_visor", new Color(0.05f, 0.07f, 0.1f), 0.95f, 0.6f);

            rig.hips = Bone(root, "Hips", new Vector3(0f, HipHeight, 0f));
            rig.spine = Bone(rig.hips, "Spine", new Vector3(0f, 0.08f, 0f));
            rig.chest = Bone(rig.spine, "Chest", new Vector3(0f, 0.16f, 0f));
            rig.neck = Bone(rig.chest, "Neck", new Vector3(0f, 0.25f, 0f));
            rig.head = Bone(rig.neck, "Head", new Vector3(0f, 0.09f, 0f));
            rig.upperArmL = Bone(rig.chest, "UpperArmL", new Vector3(-0.19f, 0.205f, 0f));
            rig.lowerArmL = Bone(rig.upperArmL, "LowerArmL", new Vector3(0f, -UpperArm, 0f));
            rig.handL = Bone(rig.lowerArmL, "HandL", new Vector3(0f, -LowerArm, 0f));
            rig.upperArmR = Bone(rig.chest, "UpperArmR", new Vector3(0.19f, 0.205f, 0f));
            rig.lowerArmR = Bone(rig.upperArmR, "LowerArmR", new Vector3(0f, -UpperArm, 0f));
            rig.handR = Bone(rig.lowerArmR, "HandR", new Vector3(0f, -LowerArm, 0f));
            rig.upperLegL = Bone(rig.hips, "UpperLegL", new Vector3(-0.095f, -0.04f, 0f));
            rig.lowerLegL = Bone(rig.upperLegL, "LowerLegL", new Vector3(0f, -UpperLeg, 0f));
            rig.footL = Bone(rig.lowerLegL, "FootL", new Vector3(0f, -LowerLeg, 0f));
            rig.upperLegR = Bone(rig.hips, "UpperLegR", new Vector3(0.095f, -0.04f, 0f));
            rig.lowerLegR = Bone(rig.upperLegR, "LowerLegR", new Vector3(0f, -UpperLeg, 0f));
            rig.footR = Bone(rig.lowerLegR, "FootR", new Vector3(0f, -LowerLeg, 0f));

            var id = Quaternion.identity;

            // pelvis
            var pb = new PartBuilder();
            pb[pants].AddSphere(new Vector3(0f, -0.02f, 0f), 0.155f, 14, 8, 1f, 0.72f, 0.72f);
            pb[dark].AddBox(new Vector3(0f, 0.045f, 0f), new Vector3(0.3f, 0.035f, 0.2f), 1f); // belt
            pb.Emit(rig.hips, "Pelvis");

            // abdomen
            pb[top].AddLathe(Vector3.zero, id, new[] { new Vector2(0.135f, -0.02f), new Vector2(0.14f, 0.08f), new Vector2(0.138f, 0.18f) }, 14, 1f, 0.7f);
            pb.Emit(rig.spine, "Abdomen");

            // chest / shoulders, with a jacket zip and accent stripes
            pb[top].AddLathe(Vector3.zero, id, new[]
            {
                new Vector2(0.138f, -0.02f), new Vector2(0.15f, 0.08f), new Vector2(0.17f, 0.17f),
                new Vector2(0.15f, 0.225f), new Vector2(0.06f, 0.26f), new Vector2(0.04f, 0.265f)
            }, 16, 1.02f, 0.66f);
            pb[accent].AddBox(new Vector3(0f, 0.1f, 0.112f), new Vector3(0.012f, 0.24f, 0.01f), 1f);
            foreach (float sx in new[] { -1f, 1f })
                pb[accent].AddBox(new Vector3(sx * 0.155f, 0.12f, 0.0f), new Vector3(0.012f, 0.16f, 0.16f), 1f);
            pb.Emit(rig.chest, "Chest");

            pb[skin].AddCylinder(new Vector3(0f, -0.02f, 0f), 0.046f, 0.12f, 10, id);
            pb.Emit(rig.neck, "NeckMesh");

            // head
            pb[skin].AddSphere(new Vector3(0f, 0.11f, 0.005f), 0.1f, 16, 10, 0.92f, 1.16f, 1f);
            pb[skin].AddSphere(new Vector3(0f, 0.095f, 0.098f), 0.017f, 8, 6);                 // nose
            foreach (float sx in new[] { -1f, 1f })
            {
                pb[skin].AddSphere(new Vector3(sx * 0.093f, 0.105f, 0f), 0.022f, 8, 6, 0.5f, 1f, 1f); // ears
                pb[dark].AddSphere(new Vector3(sx * 0.034f, 0.128f, 0.087f), 0.011f, 8, 6);          // eyes
                pb[hairM].AddBox(new Vector3(sx * 0.034f, 0.152f, 0.088f), new Vector3(0.035f, 0.008f, 0.01f), 1f); // brows
            }
            pb[dark].AddBox(new Vector3(0f, 0.058f, 0.093f), new Vector3(0.035f, 0.006f, 0.008f), 1f); // mouth
            pb.Emit(rig.head, "HeadMesh");

            var hairGo = new GameObject("Hair") { layer = root.gameObject.layer };
            hairGo.transform.SetParent(rig.head, false);
            var hairProfile = new[]
            {
                new Vector2(0.105f, 0.09f), new Vector2(0.112f, 0.14f), new Vector2(0.095f, 0.2f),
                new Vector2(0.05f, 0.235f), new Vector2(0.0f, 0.243f)
            };
            pb[hairM].AddLathe(new Vector3(0f, 0f, -0.008f), id, hairProfile, 16, 0.95f, 1.05f);
            pb.Emit(hairGo.transform, "Hair");
            rig.hair = hairGo;

            var helmetGo = new GameObject("Helmet") { layer = root.gameObject.layer };
            helmetGo.transform.SetParent(rig.head, false);
            var helmetProfile = new[]
            {
                new Vector2(0.128f, 0.06f), new Vector2(0.135f, 0.12f), new Vector2(0.12f, 0.19f),
                new Vector2(0.075f, 0.24f), new Vector2(0.0f, 0.258f)
            };
            pb[helmetM].AddLathe(new Vector3(0f, 0f, -0.005f), id, helmetProfile, 18, 0.95f, 1.08f);
            pb[visor].AddBox(new Vector3(0f, 0.155f, 0.128f), new Vector3(0.17f, 0.05f, 0.012f), Quaternion.Euler(-12f, 0f, 0f), Vector2.one);
            pb.Emit(helmetGo.transform, "Helmet");
            rig.helmet = helmetGo;
            helmetGo.SetActive(false);

            // arms (sleeves + skin)
            foreach (var side in new[] { -1f, 1f })
            {
                var ua = side < 0 ? rig.upperArmL : rig.upperArmR;
                var la = side < 0 ? rig.lowerArmL : rig.lowerArmR;
                var hd = side < 0 ? rig.handL : rig.handR;
                pb[top].AddLimb(Vector3.zero, id, UpperArm + 0.02f, 0.058f, 0.047f, 12);
                pb.Emit(ua, "UpperArm");
                pb[top].AddLimb(Vector3.zero, id, LowerArm * 0.8f, 0.046f, 0.04f, 12);
                pb[skin].AddLimb(new Vector3(0f, -LowerArm * 0.6f, 0f), id, LowerArm * 0.42f, 0.036f, 0.032f, 10);
                pb.Emit(la, "LowerArm");
                pb[skin].AddLimb(Vector3.zero, id, HandLen, 0.036f, 0.032f, 10, 0.55f);
                pb[skin].AddLimb(new Vector3(side * -0.03f, -0.02f, 0.015f), Quaternion.Euler(0f, 0f, side * 30f), 0.05f, 0.012f, 0.01f, 6);
                pb.Emit(hd, "Hand");
            }

            // legs
            foreach (var side in new[] { -1f, 1f })
            {
                var ul = side < 0 ? rig.upperLegL : rig.upperLegR;
                var ll = side < 0 ? rig.lowerLegL : rig.lowerLegR;
                var ft = side < 0 ? rig.footL : rig.footR;
                pb[pants].AddLimb(Vector3.zero, id, UpperLeg + 0.03f, 0.078f, 0.06f, 12);
                pb.Emit(ul, "UpperLeg");
                pb[pants].AddLimb(Vector3.zero, id, LowerLeg + 0.01f, 0.06f, 0.047f, 12);
                pb.Emit(ll, "LowerLeg");
                pb[shoes].AddSphere(new Vector3(0f, -0.035f, 0.045f), 0.05f, 12, 8, 1f, 0.85f, 2.4f);
                pb[dark].AddBox(new Vector3(0f, -0.072f, 0.045f), new Vector3(0.095f, 0.016f, 0.25f), 1f);
                pb.Emit(ft, "Shoe");
            }
            return rig;
        }

        static Transform Bone(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name) { layer = parent.gameObject.layer }.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        public void SetHelmet(bool on)
        {
            if (helmet != null) helmet.SetActive(on);
            if (hair != null) hair.SetActive(!on);
        }
    }
}
