using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Player
{
    /// <summary>
    /// The realistic character: a human body built from the MakeHuman base mesh (CC0)
    /// animated with motion capture from the CMU database (idle, walk, run) through a
    /// Humanoid Animator. On the scooter, Unity's humanoid IK places the feet on the deck
    /// and the hands on the grips, bends the knees, leans the body with the acceleration,
    /// back in a wheelie and slightly against the scooter in turns; the fingers close on
    /// the grips. A helmet is worn while riding.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [ExecuteAlways] // so the riding IK also applies when the editor tools pose the character
    public sealed class RiderAnimator : CharacterAnimator
    {
        public const string ModelPath = "ElectricRide/Characters/Rider";
        public const string ControllerPath = "ElectricRide/Characters/RiderController";
        public const string ModelPathF = "ElectricRide/Characters/RiderF";
        public const string ControllerPathF = "ElectricRide/Characters/RiderControllerF";
        static readonly int AirborneId = Animator.StringToHash("Airborne");
        bool hasAirborne, airborneKnown;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int RidingId = Animator.StringToHash("Riding");
        static readonly int CrashId = Animator.StringToHash("Crash");
        float braking;

        Animator animator;
        /// <summary>The woman's body is loaded (changing it needs a new model, not new materials).</summary>
        public bool female;
        GameObject helmet;
        MeshRenderer helmetShell;
        Outfit outfit;
        /// <summary>Someone to look at when on foot (the staff look at the customer).</summary>
        public Transform lookTarget;
        float lookWeight;
        float riderLean, ankleHeight = 0.085f, curl;
        bool editInit, evaluating;

        readonly List<Transform[]> fingersL = new List<Transform[]>(), fingersR = new List<Transform[]>();

        /// <summary>Adds the motion-captured character under 'root'; false when it is not in the build.</summary>
        public static bool TryCreate(Transform root) => TryCreate(root, ClothesCatalog.For(PlayerProfile.Current));

        /// <summary>Same, dressed with the given clothes (the player, the shop staff, mannequins).</summary>
        public static bool TryCreate(Transform root, Outfit outfit)
        {
            GameObject prefab = null;
            RuntimeAnimatorController controller = null;
            if (outfit.female)
            {
                prefab = Resources.Load<GameObject>(ModelPathF);
                controller = Resources.Load<RuntimeAnimatorController>(ControllerPathF);
                if (prefab == null || controller == null)
                {
                    Debug.LogWarning("[Rider] no woman's model in the build, using the man's");
                    outfit.female = false;
                }
            }
            if (!outfit.female)
            {
                prefab = Resources.Load<GameObject>(ModelPath);
                controller = Resources.Load<RuntimeAnimatorController>(ControllerPath);
            }
            if (prefab == null || controller == null) return false;
            var model = Instantiate(prefab, root, false);
            model.name = "Model";
            // the character controller keeps a small skin above the ground: compensate it
            model.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            model.transform.localRotation = Quaternion.identity;
            SetLayer(model.transform, GameLayers.Actors);
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            if (animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogWarning("[Rider] the character has no humanoid avatar, using the procedural fallback");
                DestroyNow(model);
                return false;
            }
            // the character must face +Z like the player: its left foot on the -X side
            var lf = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (lf != null && rf != null && root.InverseTransformPoint(lf.position).x > root.InverseTransformPoint(rf.position).x)
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var rider = model.AddComponent<RiderAnimator>();
            rider.outfit = outfit;
            rider.female = outfit.female;
            ApplyMaterials(model, outfit);
            rider.Setup(animator);
            return true;
        }

        static void DestroyNow(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        static Texture2D Tex(string name) => Resources.Load<Texture2D>("ElectricRide/Characters/" + name);

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>
        /// URP materials for the parts exported from Blender (Body, Shirt, Pants, Shoes, Hair,
        /// Eyes), coloured by the outfit. Materials are shared between identical colours.
        /// </summary>
        static bool IsFemaleModel(GameObject model)
        {
            var ra = model.GetComponent<RiderAnimator>();
            return ra != null && ra.female;
        }

        static void ApplyMaterials(GameObject model, Outfit o)
        {
            // textures of the body actually loaded (the woman's model has its own)
            string tp = IsFemaleModel(model) ? "riderf" : "rider";
            if (Tex(tp + "_skin") == null) tp = "rider";
            Color skinCol = o.skin == default ? Color.white : o.skin;
            Material skin = o.mannequin
                ? MaterialLibrary.Lit("mannequin_skin", new Color(0.9f, 0.9f, 0.88f), 0.55f)
                : MaterialLibrary.Lit(tp + "_skin_" + Hex(skinCol), skinCol, 0.38f, 0f, Tex(tp + "_skin"));
            Color topCol = o.top == default ? new Color(0.09f, 0.1f, 0.11f) : o.top;
            var shirt = MaterialLibrary.Lit("rider_shirt_" + Hex(topCol), topCol, 0.18f);
            Material jeans = o.denim || o.pants == default
                ? MaterialLibrary.Lit("rider_jeans_" + Hex(o.pants == default ? Color.white : o.pants), o.pants == default ? Color.white : o.pants, 0.12f, 0f, Tex("rider_denim"))
                : MaterialLibrary.Lit("rider_pants_" + Hex(o.pants), o.pants, 0.16f);
            Color shoeCol = o.shoes == default ? new Color(0.93f, 0.93f, 0.91f) : o.shoes;
            var shoe = MaterialLibrary.Lit("rider_shoe_" + Hex(shoeCol), shoeCol, 0.35f);
            var sole = MaterialLibrary.Lit("rider_sole", new Color(0.12f, 0.12f, 0.13f), 0.2f);
            Color hairCol = o.hair == default ? new Color(0.07f, 0.05f, 0.035f) : o.hair;
            // strands with their own sheen (the models carry UVs running from the roots to the tips)
            ProceduralTextures.HairStrands(out var strands, out var strandsN);
            var hair = MaterialLibrary.LitNormal("rider_hair_" + Hex(hairCol), hairCol * 1.25f, strands, strandsN, 0.42f, 1f);
            var eyeL = MaterialLibrary.Lit(tp + "_eye_l", Color.white, 0.85f, 0f, Tex(tp + "_eye_l"));
            var eyeR = MaterialLibrary.Lit(tp + "_eye_r", Color.white, 0.85f, 0f, Tex(tp + "_eye_r"));
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (o.mannequin && (n.StartsWith("Hair") || n.StartsWith("Eyes"))) { r.enabled = false; continue; }
                // only the meshes of the chosen hair style
                if (n.StartsWith("Hair")) r.enabled = CharacterLooks.ShowsHairMesh(o.hairStyle, n);
                Material[] mats;
                if (n.StartsWith("Body")) mats = new[] { skin };
                else if (n.StartsWith("Shirt")) mats = new[] { shirt };
                else if (n.StartsWith("Pants")) mats = new[] { jeans };
                else if (n.StartsWith("Shoes")) mats = new[] { shoe, sole };
                else if (n.StartsWith("Hair")) mats = new[] { hair };
                else if (n.StartsWith("Eyes")) mats = new[] { eyeL, eyeR };
                else continue;
                int slots = Mathf.Max(1, r.sharedMaterials.Length);
                var result = new Material[slots];
                for (int i = 0; i < slots; i++) result[i] = mats[Mathf.Min(i, mats.Length - 1)];
                r.sharedMaterials = result;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
            }
        }

        void Setup(Animator a)
        {
            animator = a;
            airborneKnown = false;
            var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (foot != null) ankleHeight = Mathf.Clamp(foot.position.y - transform.position.y, 0.04f, 0.14f);
            BuildHelmet();
            CollectFingers();
        }

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
        }

        // ------------------------------------------------------------------ helmet

        void BuildHelmet()
        {
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) return;
            // built in the bind pose (T-pose, model upright) then attached to the head bone
            // top of the skull measured on the skinned body itself (renderer bounds are padded)
            float headTop = head.position.y + 0.19f;
            Vector3 centre = head.position;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.gameObject.name.StartsWith("Body")) continue;
                var baked = new Mesh();
                r.BakeMesh(baked, true);
                var verts = baked.vertices;
                float best = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 w = r.transform.TransformPoint(verts[i]);
                    // only the head: within 15 cm of the head bone horizontally
                    if (new Vector2(w.x - head.position.x, w.z - head.position.z).sqrMagnitude > 0.0225f) continue;
                    if (w.y > best) best = w.y;
                }
                if (best > head.position.y && best < head.position.y + 0.35f) headTop = best;
                if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
            }
            var shell = new MeshData();
            var prof = new List<Vector2>();
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-0.12f, Mathf.PI * 0.5f, i / 8f);
                prof.Add(new Vector2(Mathf.Cos(a) * 0.145f, Mathf.Sin(a) * 0.15f));
            }
            shell.AddLathe(Vector3.zero, Quaternion.identity, prof, 20, 0.92f, 1.12f);
            var visor = new MeshData();
            visor.AddBox(new Vector3(0f, 0.035f, 0.16f), new Vector3(0.2f, 0.018f, 0.06f), Quaternion.Euler(-12f, 0f, 0f), Vector2.one);
            var strap = new MeshData();
            foreach (float sx in new[] { -1f, 1f })
                strap.AddBox(new Vector3(sx * 0.115f, -0.09f, 0.015f), new Vector3(0.012f, 0.09f, 0.02f), 1f);
            helmet = new GameObject("Helmet") { layer = GameLayers.Actors };
            helmet.transform.position = new Vector3(centre.x, headTop - 0.13f, centre.z) + transform.forward * 0.005f;
            helmet.transform.rotation = transform.rotation;
            var shellMat = MaterialLibrary.Lit("helmet_shell", new Color(0.06f, 0.07f, 0.08f), 0.82f, 0.2f);
            var accent = MaterialLibrary.Lit("helmet_accent", UIAccent, 0.6f);
            AddPart(helmet.transform, "Shell", shell, shellMat);
            AddPart(helmet.transform, "Visor", visor, accent);
            AddPart(helmet.transform, "Straps", strap, MaterialLibrary.Lit("helmet_strap", new Color(0.05f, 0.05f, 0.05f), 0.2f));
            helmet.transform.SetParent(head, true);
            helmet.SetActive(false);
            helmetShell = helmet.transform.Find("Shell") != null ? helmet.transform.Find("Shell").GetComponent<MeshRenderer>() : null;
            ColorHelmet();
        }

        void ColorHelmet()
        {
            if (helmetShell == null) return;
            Color c = outfit.helmet == default ? new Color(0.06f, 0.07f, 0.08f) : outfit.helmet;
            helmetShell.sharedMaterial = outfit.helmetChrome
                ? MaterialLibrary.Lit("helmet_chrome", c, 0.95f, 1f)
                : MaterialLibrary.Lit("helmet_shell_" + Hex(c), c, 0.82f, 0.2f);
        }

        /// <summary>Puts other clothes on (Urban Wear, live while trying them).</summary>
        public void ApplyOutfit(Outfit o)
        {
            outfit = o;
            ApplyMaterials(gameObject, o);
            ColorHelmet();
        }

        static readonly Color UIAccent = new Color(0.24f, 0.86f, 0.52f);

        static void AddPart(Transform parent, string name, MeshData data, Material mat)
        {
            var go = new GameObject(name) { layer = GameLayers.Actors };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = data.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public override void SetHelmet(bool on)
        {
            if (helmet != null) helmet.SetActive(on);
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.gameObject.name.StartsWith("HairBun")) r.enabled = !on && CharacterLooks.ShowsHairMesh(outfit.hairStyle, r.gameObject.name);
        }

        // ------------------------------------------------------------------ fingers

        void CollectFingers()
        {
            HumanBodyBones[][] chains =
            {
                new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
                new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
                new[] { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
                new[] { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
                new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
                new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
                new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
                new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal }
            };
            for (int c = 0; c < chains.Length; c++)
            {
                var t = new Transform[3];
                bool ok = true;
                for (int k = 0; k < 3; k++)
                {
                    t[k] = animator.GetBoneTransform(chains[c][k]);
                    ok &= t[k] != null;
                }
                if (ok) (c < 4 ? fingersL : fingersR).Add(t);
            }
        }

        /// <summary>
        /// Curls the fingers towards the palm (relaxed on foot, closed on the grips). For a
        /// left hand, flexion turns the fingers around the index-to-little axis; for a right
        /// hand, around the opposite axis.
        /// </summary>
        void CurlFingers(List<Transform[]> chains, bool left, float degrees)
        {
            if (chains.Count < 2) return;
            Vector3 across = chains[0][0].position - chains[chains.Count - 1][0].position; // index -> little
            if (across.sqrMagnitude < 1e-8f) return;
            Vector3 axis = across.normalized * (left ? 1f : -1f);
            foreach (var chain in chains)
                for (int k = 0; k < chain.Length; k++)
                    chain[k].rotation = Quaternion.AngleAxis(degrees * (k == 0 ? 0.8f : 1f), axis) * chain[k].rotation;
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (Application.isPlaying) Feed(Time.deltaTime);
        }

        void Feed(float dt)
        {
            if (animator == null) return;
            rideWeight = Mathf.MoveTowards(rideWeight, riding ? 1f : 0f, dt / 0.45f);
            animator.SetFloat(SpeedId, riding ? 0f : speed, 0.12f, Mathf.Max(dt, 1e-4f));
            animator.SetBool(RidingId, riding);
            if (!airborneKnown && animator.parameterCount > 0)
            {
                // older controllers have no jump: look once
                airborneKnown = true;
                foreach (var p in animator.parameters) if (p.nameHash == AirborneId) hasAirborne = true;
            }
            if (hasAirborne) animator.SetBool(AirborneId, airborne && !riding);
        }

        public override void Evaluate(float dt)
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator == null) return;
            if (!Application.isPlaying)
            {
                if (!editInit) { animator.Rebind(); editInit = true; }
                Feed(dt);
                evaluating = true;
                animator.Update(dt);
                LateUpdate();
                evaluating = false;
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        void OnAnimatorIK(int layer)
        {
            float w = scooter != null && scooter.footFront != null ? Smooth(rideWeight) : 0f;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, w);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, w);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, w);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, w);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, w * 0.75f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, w * 0.75f);
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, w);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w);
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, w);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightKnee, w);
            animator.SetLookAtWeight(w * 0.5f, 0.1f, 0.6f, 0f, 0.5f);
            if (w <= 0.001f)
            {
                // on foot: turn the head (and a little the chest) towards someone close by, in front
                float wanted = 0f;
                Vector3 eye = transform.position + Vector3.up * 1.55f;
                if (lookTarget != null)
                {
                    Vector3 d = lookTarget.position + Vector3.up * 1.5f - eye;
                    Vector3 flat = new Vector3(d.x, 0f, d.z);
                    if (flat.magnitude < 5.5f && Vector3.Dot(flat.normalized, transform.forward) > -0.1f) wanted = 1f;
                }
                float ldt = Application.isPlaying ? Time.unscaledDeltaTime : 0.05f;
                lookWeight = Mathf.MoveTowards(lookWeight, wanted, ldt * 1.5f);
                if (lookWeight > 0.001f && lookTarget != null)
                {
                    animator.SetLookAtWeight(Smooth(lookWeight) * 0.85f, 0.15f, 0.75f, 0.4f, 0.5f);
                    animator.SetLookAtPosition(lookTarget.position + Vector3.up * 1.5f);
                }
                return;
            }

            var anchor = scooter.riderAnchor != null ? scooter.riderAnchor : scooter.transform;
            Vector3 up = anchor.up, fwd = anchor.forward, right = Vector3.Cross(up, fwd);
            float wheelie = scooter.WheelieAmount;
            float dt = Application.isPlaying ? Time.deltaTime : 0.05f;
            float targetLean = Mathf.Clamp(scooter.LongitudinalAcceleration * 1.3f, -8f, 9f);
            // braking: weight back, arms braced, knees a little more bent
            float brakeTarget = scooter.IsBraking ? Mathf.Clamp01(scooter.SpeedKmh / 12f) : 0f;
            braking = Mathf.MoveTowards(braking, brakeTarget, dt * 4f);
            // in a manual the torso stays close to vertical (a little behind it) while the deck tilts
            targetLean = Mathf.Lerp(targetLean, -16f + scooter.PitchDegrees * 0.9f, wheelie);
            riderLean = Mathf.Lerp(riderLean, targetLean, Mathf.Clamp01(dt * 5f));

            // body: knees bent, weight slightly back, stance turned towards the front foot,
            // leaning forward to the bars, back in a wheelie, and into the turn with the
            // scooter (a bit further than it, hips towards the inside, like a motorbike)
            Quaternion stance = Quaternion.LookRotation(Quaternion.AngleAxis(-8f, up) * fwd, up);
            Quaternion pitch = Quaternion.AngleAxis(10f + riderLean, right);
            Quaternion counter = Quaternion.AngleAxis(scooter.RollDegrees * 0.35f, fwd);
            animator.bodyRotation = Quaternion.Slerp(animator.bodyRotation, counter * pitch * stance, w);
            Vector3 deckMid = (scooter.footFront.position + scooter.footRear.position) * 0.5f;
            Vector3 body = animator.bodyPosition;
            Vector3 along = Vector3.Project(body - deckMid, up);
            Vector3 target = deckMid + along - up * (0.07f + 0.05f * wheelie + 0.035f * braking) - fwd * (0.02f + 0.08f * wheelie + 0.06f * braking)
                - right * Mathf.Clamp(scooter.RollDegrees / 25f, -1f, 1f) * 0.05f;
            animator.bodyPosition = Vector3.Lerp(body, target, w);

            // feet on the deck, front foot straight, rear foot turned out
            animator.SetIKPosition(AvatarIKGoal.RightFoot, scooter.footFront.position + up * ankleHeight);
            animator.SetIKRotation(AvatarIKGoal.RightFoot, Quaternion.LookRotation(Quaternion.AngleAxis(6f, up) * fwd, up));
            animator.SetIKPosition(AvatarIKGoal.LeftFoot, scooter.footRear.position + up * ankleHeight);
            animator.SetIKRotation(AvatarIKGoal.LeftFoot, Quaternion.LookRotation(Quaternion.AngleAxis(-38f, up) * fwd, up));
            animator.SetIKHintPosition(AvatarIKHint.RightKnee, scooter.footFront.position + up * 0.5f + fwd * 0.35f);
            animator.SetIKHintPosition(AvatarIKHint.LeftKnee, scooter.footRear.position + up * 0.5f + fwd * 0.3f - right * 0.12f);

            // hands on the grips: wrists just behind and above the bar, fingers forward and down
            if (scooter.gripLeft != null && scooter.gripRight != null)
            {
                Quaternion bars = Quaternion.LookRotation(fwd, up);
                animator.SetIKPosition(AvatarIKGoal.LeftHand, scooter.gripLeft.position - fwd * 0.055f + up * 0.03f + right * 0.01f);
                animator.SetIKPosition(AvatarIKGoal.RightHand, scooter.gripRight.position - fwd * 0.055f + up * 0.03f - right * 0.01f);
                animator.SetIKRotation(AvatarIKGoal.LeftHand, bars * Quaternion.Euler(25f, 90f, 0f));
                animator.SetIKRotation(AvatarIKGoal.RightHand, bars * Quaternion.Euler(25f, -90f, 0f));
                Vector3 chest = animator.bodyPosition + up * 0.45f;
                animator.SetIKHintPosition(AvatarIKHint.LeftElbow, chest - right * 0.5f - up * 0.25f - fwd * 0.1f);
                animator.SetIKHintPosition(AvatarIKHint.RightElbow, chest + right * 0.5f - up * 0.25f - fwd * 0.1f);
            }
            // the eyes go where the scooter turns
            float steer = scooter.spec != null ? Mathf.Clamp(scooter.SteerAngle / Mathf.Max(1f, scooter.spec.maxSteerAngle), -1f, 1f) : 0f;
            animator.SetLookAtPosition(animator.bodyPosition + up * 0.6f + fwd * 8f + right * steer * 4f);
        }

        public override float PlayCrash()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return 1.2f;
            float fall = 0f, getUp = 0f;
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip == null) continue;
                if (clip.name == "Fall") fall = clip.length;
                else if (clip.name == "GetUp") getUp = clip.length;
            }
            if (fall <= 0f) return 1.2f;
            riding = false;
            rideWeight = 0f;
            animator.SetBool(RidingId, false);
            animator.SetTrigger(CrashId);
            return fall + getUp / 1.35f;
        }

        void LateUpdate()
        {
            if (animator == null || (!Application.isPlaying && !evaluating)) return;
            float dt = Application.isPlaying ? Time.deltaTime : 0.05f;
            curl = Mathf.MoveTowards(curl, Mathf.Lerp(18f, 62f, Smooth(rideWeight)), dt * 200f);
            CurlFingers(fingersL, true, curl);
            CurlFingers(fingersR, false, curl);
        }
    }
}
