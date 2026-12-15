using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// Procedural, fully original scooter model built from the spec. Moving parts are
    /// separate transforms: steering column, front wheel (suspension + spin), rear wheel,
    /// swing arm, spring, kickstand. Proportions follow real scooter families
    /// (urban folding, dual suspension, dual motor "V-bar" performance models).
    /// </summary>
    public static partial class ScooterModelBuilder
    {
        struct Mats
        {
            public Material body, accent, grip, rubber, tire, alu, disc, dark, reflector, head, tail, display, glow, cable;
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        static Mats CreateMaterials(ScooterSpec s)
        {
            Mats m;
            m.body = MaterialLibrary.Lit("sc_body_" + Hex(s.bodyColor), s.bodyColor, 0.62f, 0.35f);
            m.accent = MaterialLibrary.Lit("sc_accent_" + Hex(s.accentColor), s.accentColor, 0.55f, 0.15f);
            m.grip = MaterialLibrary.Lit("sc_grip", Color.white, 0.08f, 0f, ProceduralTextures.DeckGrip(), new Vector2(3f, 3f));
            m.rubber = MaterialLibrary.Lit("sc_rubber", new Color(0.06f, 0.06f, 0.065f), 0.25f);
            m.tire = MaterialLibrary.Lit(s.offroadTires ? "sc_tire_off" : "sc_tire", Color.white, 0.2f, 0f,
                ProceduralTextures.TireTread(s.offroadTires));
            m.alu = MaterialLibrary.Lit("sc_alu", new Color(0.66f, 0.68f, 0.71f), 0.72f, 0.85f);
            m.disc = MaterialLibrary.Lit("sc_disc", new Color(0.8f, 0.8f, 0.82f), 0.85f, 0.9f);
            m.dark = MaterialLibrary.Lit("sc_dark", new Color(0.07f, 0.07f, 0.08f), 0.45f, 0.5f);
            m.reflector = MaterialLibrary.Emissive("sc_reflector", new Color(1f, 0.45f, 0.05f), new Color(0.4f, 0.15f, 0f));
            m.head = MaterialLibrary.CreateEmissiveInstance("sc_headlight", new Color(0.9f, 0.92f, 0.95f), Color.black);
            m.tail = MaterialLibrary.CreateEmissiveInstance("sc_taillight", new Color(0.5f, 0.02f, 0.02f), Color.black);
            m.display = MaterialLibrary.CreateEmissiveInstance("sc_display", new Color(0.02f, 0.05f, 0.04f), Color.black);
            m.glow = MaterialLibrary.Emissive("sc_glow_" + Hex(s.accentColor), s.accentColor, s.accentColor * 1.6f);
            m.cable = MaterialLibrary.Lit("sc_cable", new Color(0.03f, 0.03f, 0.035f), 0.5f);
            return m;
        }

        public static void Build(Transform root, ScooterController ctrl)
        {
            // detailed Blender model when available, procedural model otherwise
            var asset = ScooterMeshAsset.Load(ctrl.spec.id);
            if (asset != null && BuildDetailed(root, ctrl, asset)) return;
            BuildProcedural(root, ctrl);
        }

        static void BuildProcedural(Transform root, ScooterController ctrl)
        {
            var s = ctrl.spec;
            var m = CreateMaterials(s);
            float r = s.wheelRadius;
            float wb = s.wheelbase;
            float rake = ScooterFactory.RakeDegrees;
            float cosR = Mathf.Cos(rake * Mathf.Deg2Rad), tanR = Mathf.Tan(rake * Mathf.Deg2Rad);
            int cat = s.category;
            float tube = Mathf.Lerp(0.017f, 0.03f, (cat - 1) / 4f);

            var vis = new GameObject("Visual") { layer = GameLayers.Actors }.transform;
            vis.SetParent(root, false);
            var visuals = root.gameObject.AddComponent<ScooterVisuals>();
            visuals.controller = ctrl;
            visuals.visualRoot = vis;
            visuals.rakeDegrees = rake;
            visuals.headlightMat = m.head;
            visuals.tailLightMat = m.tail;
            visuals.displayMat = m.display;

            // =============================================================== body
            var body = new PartBuilder();
            float deckTop = s.deckHeight;
            float th = s.deckThickness;
            float deckFront = s.deckLength * 0.5f;
            float deckRear = -s.deckLength * 0.5f;
            // deck shell
            body[m.body].AddBox(new Vector3(0f, deckTop - th * 0.5f, 0f), new Vector3(s.deckWidth, th, s.deckLength), 1f);
            // rounded nose and tail of the deck
            body[m.body].AddCylinder(new Vector3(s.deckWidth * 0.5f, deckTop - th * 0.5f, deckFront), th * 0.5f, s.deckWidth, 10,
                Quaternion.Euler(0f, 0f, 90f));
            // grip tape
            body[m.grip].AddBox(new Vector3(0f, deckTop + 0.002f, 0f), new Vector3(s.deckWidth - 0.022f, 0.004f, s.deckLength - 0.04f), 0.3f);
            // accent strips
            foreach (float sx in new[] { -1f, 1f })
                body[m.accent].AddBox(new Vector3(sx * (s.deckWidth * 0.5f + 0.002f), deckTop - th * 0.45f, 0f),
                    new Vector3(0.005f, th * 0.35f, s.deckLength * 0.92f), 1f);
            // battery belly on bigger models
            if (cat >= 2)
                body[m.dark].AddBox(new Vector3(0f, deckTop - th - 0.018f, -0.01f),
                    new Vector3(s.deckWidth * 0.8f, 0.036f, s.deckLength * 0.78f), 1f);
            // side reflectors
            foreach (float sx in new[] { -1f, 1f })
                body[m.reflector].AddBox(new Vector3(sx * (s.deckWidth * 0.5f + 0.004f), deckTop - th * 0.5f, deckRear + 0.05f),
                    new Vector3(0.004f, 0.012f, 0.05f), 1f);

            // neck + head tube, fixed to the deck, around the steering axis
            Vector3 hub = new Vector3(0f, r, wb * 0.5f);
            Vector3 axis = new Vector3(0f, cosR, -Mathf.Sin(rake * Mathf.Deg2Rad));
            float headLow = (r + 0.035f) / cosR, headHigh = (r + 0.035f + Mathf.Lerp(0.1f, 0.16f, (cat - 1) / 4f)) / cosR;
            Vector3 headBottom = hub + axis * headLow;
            Vector3 headTop = hub + axis * headHigh;
            body[m.body].AddTube(headBottom, headTop, tube * 1.55f, 12);
            Vector3 neckStart = new Vector3(0f, deckTop - th * 0.5f, deckFront - 0.02f);
            body[m.body].AddTube(neckStart, headBottom + axis * 0.01f, Mathf.Lerp(0.024f, 0.045f, (cat - 1) / 4f), 10);
            if (cat >= 3)
            {
                // reinforcement plates on performance models
                foreach (float sx in new[] { -1f, 1f })
                    body[m.accent].AddTube(neckStart + new Vector3(sx * 0.03f, -0.01f, -0.04f), headBottom + new Vector3(sx * 0.03f, 0.02f, 0f), 0.008f, 6);
            }

            // rear section
            bool rearSusp = s.HasRearSuspension;
            Vector3 rearHub = new Vector3(0f, r, -wb * 0.5f);
            float fenderR = r + 0.018f + (rearSusp ? s.rearTravel : 0f);
            body[m.body].AddArcStrip(rearHub + new Vector3(0f, rearSusp ? s.rearTravel * 0.6f : 0f, 0f), fenderR, 65f, 172f,
                s.tireWidth + 0.03f, 0.006f, 8);
            // tail light at the end of the fender
            float tailA = 158f * Mathf.Deg2Rad;
            Vector3 tailPos = rearHub + new Vector3(0f, Mathf.Sin(tailA), Mathf.Cos(tailA)) * (fenderR + 0.008f);
            body[m.tail].AddBox(tailPos, new Vector3(Mathf.Max(0.05f, s.tireWidth), 0.022f, 0.012f),
                Quaternion.Euler(-(158f - 90f), 0f, 0f), Vector2.one);
            // rear deck support / dropout bridge
            body[m.body].AddBox(new Vector3(0f, deckTop - th * 0.5f, deckRear - 0.015f), new Vector3(s.deckWidth * 0.85f, th, 0.04f), 1f);
            // LED strip under the deck (glows on the ground with the bloom)
            float bellyY = deckTop - th - (cat >= 2 ? 0.038f : 0.002f);
            foreach (float sx in new[] { -1f, 1f })
                body[m.glow].AddBox(new Vector3(sx * s.deckWidth * 0.36f, bellyY, 0f), new Vector3(0.006f, 0.004f, s.deckLength * 0.7f), 1f);
            // rubber mudflap at the end of the rear fender
            float flapA = 170f * Mathf.Deg2Rad;
            Vector3 flapPos = rearHub + new Vector3(0f, Mathf.Sin(flapA), Mathf.Cos(flapA)) * fenderR + new Vector3(0f, -0.03f, -0.004f);
            body[m.rubber].AddBox(flapPos, new Vector3(s.tireWidth + 0.02f, 0.06f, 0.004f), 1f);
            // charging port cover and screws on the deck sides
            body[m.dark].AddBox(new Vector3(s.deckWidth * 0.5f + 0.003f, deckTop - th * 0.5f, deckRear + 0.12f), new Vector3(0.004f, th * 0.5f, 0.03f), 1f);
            for (int i = 0; i < 4; i++)
                foreach (float sx in new[] { -1f, 1f })
                    body[m.alu].AddCylinder(new Vector3(sx * (s.deckWidth * 0.5f + 0.001f), deckTop - th * 0.25f, deckRear + 0.06f + i * (s.deckLength - 0.12f) / 3f),
                        0.004f, 0.003f, 6, Quaternion.Euler(0f, 0f, sx * -90f));

            body.Emit(vis, "Body");

            // =============================================================== kickstand
            var kick = new GameObject("Kickstand") { layer = GameLayers.Actors }.transform;
            kick.SetParent(vis, false);
            kick.localPosition = new Vector3(-s.deckWidth * 0.5f - 0.006f, deckTop - th, -0.04f);
            var kb = new PartBuilder();
            float kLen = deckTop - th + 0.03f;
            kb[m.dark].AddBox(new Vector3(0f, -kLen * 0.5f, 0f), new Vector3(0.012f, kLen, 0.016f), 1f);
            kb[m.dark].AddBox(new Vector3(0f, -kLen, 0f), new Vector3(0.02f, 0.008f, 0.035f), 1f);
            kb.Emit(kick, "Kick");
            visuals.kickstand = kick;

            // =============================================================== steering
            var pivot = new GameObject("SteerPivot") { layer = GameLayers.Actors }.transform;
            pivot.SetParent(vis, false);
            pivot.localPosition = hub;
            pivot.localRotation = Quaternion.Euler(-rake, 0f, 0f);
            var steer = new GameObject("Steer") { layer = GameLayers.Actors }.transform;
            steer.SetParent(pivot, false);
            visuals.steer = steer;

            var st = new PartBuilder();
            float crown = (r + 0.03f) / cosR;
            float barY = (s.handlebarHeight - r) / cosR;
            float legX = s.tireWidth * 0.5f + 0.014f;
            // upper fork tubes (fixed to the steering column)
            float upperFrom = s.HasFrontSuspension ? r * 0.55f : 0.02f;
            foreach (float sx in new[] { -1f, 1f })
                st[s.HasFrontSuspension ? m.alu : m.body].AddTube(new Vector3(sx * legX, upperFrom, 0f), new Vector3(sx * legX, crown, 0f), tube * 0.6f, 8);
            st[m.body].AddBox(new Vector3(0f, crown, 0f), new Vector3(legX * 2f + tube * 1.4f, 0.03f, 0.045f), 1f);
            if (s.visibleFrontSpring)
                foreach (float sx in new[] { -1f, 1f })
                    AddHelix(st[m.accent], new Vector3(sx * legX, crown - 0.09f, 0f), tube * 0.85f, 0.075f, 5, 0.0035f);
            // stem
            st[m.body].AddTube(new Vector3(0f, crown, 0f), new Vector3(0f, barY - (s.stemStyle == StemStyle.VBar ? 0.12f : 0.01f), 0f), tube, 12);
            // folding clamp
            st[m.dark].AddBox(new Vector3(0f, crown + 0.12f, -0.005f), new Vector3(tube * 2.6f, 0.05f, tube * 2.8f), 1f);
            float half = s.handlebarWidth * 0.5f;
            if (s.stemStyle == StemStyle.VBar)
            {
                foreach (float sx in new[] { -1f, 1f })
                    st[m.body].AddTube(new Vector3(0f, barY - 0.13f, 0f), new Vector3(sx * half * 0.55f, barY, 0f), tube * 0.75f, 8);
            }
            // handlebar
            st[s.stemStyle == StemStyle.Sport ? m.dark : m.body].AddTube(new Vector3(-half, barY, 0f), new Vector3(half, barY, 0f), 0.012f, 10);
            // grips
            foreach (float sx in new[] { -1f, 1f })
            {
                st[m.rubber].AddTube(new Vector3(sx * (half - 0.115f), barY, 0f), new Vector3(sx * (half + 0.004f), barY, 0f), 0.017f, 10);
                // brake lever
                st[m.dark].AddBox(new Vector3(sx * (half - 0.07f), barY - 0.012f, 0.055f), new Vector3(0.1f, 0.008f, 0.014f),
                    Quaternion.Euler(0f, sx * -12f, 0f), Vector2.one);
                st[m.dark].AddBox(new Vector3(sx * (half - 0.13f), barY, 0.012f), new Vector3(0.022f, 0.026f, 0.034f), 1f);
            }
            // throttle trigger
            st[m.dark].AddBox(new Vector3(half - 0.14f, barY + 0.012f, 0.03f), new Vector3(0.02f, 0.01f, 0.045f), 1f);
            // display housing + screen facing the rider
            var dispRot = Quaternion.Euler(-30f, 0f, 0f);
            st[m.dark].AddBox(new Vector3(0f, barY + 0.022f, -0.01f), new Vector3(0.1f, 0.022f, 0.065f), dispRot, Vector2.one);
            st[m.display].AddBox(new Vector3(0f, barY + 0.034f, -0.016f), new Vector3(0.082f, 0.003f, 0.048f), dispRot, Vector2.one);
            // headlights
            if (s.dualHeadlights)
            {
                foreach (float sx in new[] { -1f, 1f })
                    AddLamp(st, m, new Vector3(sx * half * 0.42f, barY - 0.05f, 0.03f), 0.026f);
            }
            else
            {
                AddLamp(st, m, new Vector3(0f, crown + 0.2f, tube + 0.012f), 0.024f);
            }
            // bell
            st[m.alu].AddCylinder(new Vector3(-half + 0.16f, barY + 0.012f, 0f), 0.018f, 0.012f, 10, Quaternion.identity);
            // brake and throttle cables: from the levers, looping in front of the stem, down to the crown
            var cableEnd = new Vector3(0f, crown + 0.16f, tube + 0.006f);
            foreach (float sx in new[] { -1f, 1f, 0.6f })
            {
                Vector3 a = new Vector3(sx * (half - 0.13f), barY - 0.006f, 0.02f);
                Vector3 c1 = a + new Vector3(0f, -0.02f, 0.09f);
                Vector3 c2 = new Vector3(sx * 0.03f, barY - 0.18f, tube + 0.08f);
                AddCable(st[m.cable], a, c1, c2, new Vector3(sx * 0.006f, barY - 0.26f, tube + 0.008f), 0.0028f);
            }
            st[m.cable].AddTube(new Vector3(0f, barY - 0.26f, tube + 0.008f), cableEnd, 0.005f, 6);
            for (int i = 0; i < 3; i++)
                st[m.dark].AddCylinder(new Vector3(0f, Mathf.Lerp(cableEnd.y, barY - 0.26f, (i + 0.5f) / 3f), 0f), tube + 0.008f, 0.012f, 10, Quaternion.identity);
            st.Emit(steer, "Steer");

            // live speed on the display, facing the rider
            var dispText = new GameObject("DisplaySpeed") { layer = GameLayers.Actors };
            dispText.transform.SetParent(steer, false);
            dispText.transform.localPosition = new Vector3(0f, barY + 0.0365f, -0.016f);
            dispText.transform.localRotation = Quaternion.Euler(60f, 0f, 0f); // readable by the rider, lying on the tilted screen
            var tm = dispText.AddComponent<TextMesh>();
            var font = ElectricRide.UI.UIFactory.Bold;
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = 0.0042f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.55f, 1f, 0.78f);
            tm.text = "";
            var tmr = dispText.GetComponent<MeshRenderer>();
            if (tmr != null && font != null) tmr.sharedMaterial = font.material;
            visuals.speedText = tm;

            // grips follow the handlebar
            ctrl.gripLeft.SetParent(steer, true);
            ctrl.gripRight.SetParent(steer, true);
            ctrl.gripLeft.localPosition = new Vector3(-(half - 0.055f), barY, 0f);
            ctrl.gripRight.localPosition = new Vector3(half - 0.055f, barY, 0f);

            // headlight beam (only used at night)
            var lightGo = new GameObject("HeadlightBeam");
            lightGo.transform.SetParent(steer, false);
            lightGo.transform.localPosition = new Vector3(0f, crown + 0.2f, 0.05f);
            lightGo.transform.localRotation = Quaternion.Euler(rake + 8f, 0f, 0f);
            var beam = lightGo.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.range = 22f;
            beam.spotAngle = 65f;
            beam.intensity = 2.5f;
            beam.color = new Color(1f, 0.97f, 0.9f);
            beam.enabled = false;
            visuals.headlight = beam;

            // front wheel holder (suspension slides along the axis), wheel kept upright
            var fHolder = new GameObject("FrontHolder") { layer = GameLayers.Actors }.transform;
            fHolder.SetParent(steer, false);
            var fUpright = new GameObject("FrontUpright") { layer = GameLayers.Actors }.transform;
            fUpright.SetParent(fHolder, false);
            fUpright.localRotation = Quaternion.Euler(rake, 0f, 0f);
            visuals.frontHolder = fHolder;
            var lower = new PartBuilder();
            // fork lowers / dropouts
            foreach (float sx in new[] { -1f, 1f })
            {
                if (s.HasFrontSuspension)
                    lower[m.body].AddTube(new Vector3(sx * legX, -0.01f, 0f), new Vector3(sx * legX, r * 0.75f, 0f), tube * 0.85f, 8);
                else
                    lower[m.body].AddTube(new Vector3(sx * legX, -0.005f, 0f), new Vector3(sx * legX, 0.03f, 0f), tube * 0.6f, 8);
            }
            lower.Emit(fHolder, "ForkLower");
            var fUp = new PartBuilder();
            // front fender and caliper (do not spin)
            fUp[m.body].AddArcStrip(Vector3.zero, r + 0.02f, 35f, 150f, s.tireWidth + 0.025f, 0.005f, 7);
            AddCaliper(fUp, m, s);
            fUp.Emit(fUpright, "FrontStatic");
            var fSpin = new GameObject("FrontSpin") { layer = GameLayers.Actors }.transform;
            fSpin.SetParent(fUpright, false);
            visuals.frontSpin = fSpin;
            BuildWheel(fSpin, s, m, s.drive != DriveLayout.Rear);

            // =============================================================== rear wheel
            var rHolder = new GameObject("RearHolder") { layer = GameLayers.Actors }.transform;
            rHolder.SetParent(vis, false);
            rHolder.localPosition = rearHub;
            visuals.rearHolder = rHolder;
            var rStatic = new PartBuilder();
            AddCaliper(rStatic, m, s);
            if (!rearSusp)
            {
                // fixed dropouts from the deck to the axle
                foreach (float sx in new[] { -1f, 1f })
                    rStatic[m.body].AddTube(new Vector3(sx * legX, 0f, 0f), new Vector3(sx * legX, deckTop - th * 0.5f - r, r * 0.9f), tube * 0.6f, 8);
            }
            rStatic.Emit(rHolder, "RearStatic");
            var rSpin = new GameObject("RearSpin") { layer = GameLayers.Actors }.transform;
            rSpin.SetParent(rHolder, false);
            visuals.rearSpin = rSpin;
            BuildWheel(rSpin, s, m, s.drive != DriveLayout.Front);

            if (rearSusp)
            {
                // swing arm from under the deck to the axle
                Vector3 armPivot = new Vector3(0f, deckTop - th - 0.005f, deckRear + 0.06f);
                var arm = new GameObject("RearArm") { layer = GameLayers.Actors }.transform;
                arm.SetParent(vis, false);
                arm.localPosition = armPivot;
                Vector3 toHub = rearHub - armPivot;
                var ab = new PartBuilder();
                foreach (float sx in new[] { -1f, 1f })
                    ab[m.body].AddTube(new Vector3(sx * legX, 0f, 0f), new Vector3(sx * legX, toHub.y, toHub.z), tube * 0.9f, 8);
                ab[m.dark].AddCylinder(new Vector3(legX + 0.01f, 0f, 0f), 0.018f, legX * 2f + 0.02f, 10, Quaternion.Euler(0f, 0f, 90f));
                ab.Emit(arm, "Arm");
                visuals.rearArm = arm;
                visuals.rearArmLength = new Vector2(toHub.y, toHub.z).magnitude;

                // coil-over shock between the arm and the rear of the deck
                var springTop = new GameObject("RearSpringTop") { layer = GameLayers.Actors }.transform;
                springTop.SetParent(vis, false);
                springTop.localPosition = new Vector3(0f, deckTop + 0.07f, deckRear - 0.01f);
                var spring = new GameObject("RearSpring") { layer = GameLayers.Actors }.transform;
                spring.SetParent(vis, false);
                var sb = new PartBuilder();
                AddHelix(sb[m.accent], Vector3.zero, 0.022f, 0.12f, 6, 0.004f);
                sb[m.dark].AddCylinder(Vector3.zero, 0.011f, 0.12f, 8, Quaternion.identity);
                sb.Emit(spring, "Shock");
                visuals.rearSpring = spring;
                visuals.rearSpringTop = springTop;
                // shock mount bracket on the deck
                var bracket = new PartBuilder();
                bracket[m.body].AddBox(springTop.localPosition + new Vector3(0f, -0.02f, 0.02f), new Vector3(0.05f, 0.06f, 0.05f), 1f);
                bracket.Emit(vis, "ShockMount");
            }

            // feet / rider anchor follow the leaning visual root
            ctrl.riderAnchor.SetParent(vis, true);
            ctrl.footFront.SetParent(vis, true);
            ctrl.footRear.SetParent(vis, true);
            visuals.riderAnchor = ctrl.riderAnchor;
            visuals.gripLeft = ctrl.gripLeft;
            visuals.gripRight = ctrl.gripRight;
            visuals.footFront = ctrl.footFront;
            visuals.footRear = ctrl.footRear;
        }

        static void AddLamp(PartBuilder pb, Mats m, Vector3 pos, float radius)
        {
            var rot = Quaternion.Euler(90f, 0f, 0f); // cylinder Y axis -> forward (+Z)
            pb[m.dark].AddCylinder(pos - new Vector3(0f, 0f, 0.03f), radius * 1.15f, 0.03f, 12, rot);
            pb[m.head].AddCylinder(pos, radius, 0.006f, 12, rot);
        }

        static void AddCaliper(PartBuilder pb, Mats m, ScooterSpec s)
        {
            float rimR = s.wheelRadius * (s.offroadTires ? 0.55f : 0.62f);
            Vector3 c = new Vector3(-(s.tireWidth * 0.5f + 0.016f), rimR * 0.55f, -rimR * 0.45f);
            pb[s.category >= 3 ? m.accent : m.dark].AddBox(c, new Vector3(0.022f, 0.045f, 0.032f), Quaternion.Euler(-40f, 0f, 0f), Vector2.one);
        }

        /// <summary>Tyre, rim, spokes, hub motor and brake disc, axle along local X.</summary>
        static void BuildWheel(Transform parent, ScooterSpec s, Mats m, bool hubMotor)
        {
            var pb = new PartBuilder();
            float R = s.wheelRadius;
            float w = s.tireWidth;
            float hgt = R * (s.offroadTires ? 0.45f : 0.38f);
            float rimR = R - hgt;
            var axleRot = Quaternion.Euler(0f, 0f, 90f); // lathe/cylinder Y axis -> X
            var profile = new List<Vector2>
            {
                new Vector2(rimR, -w * 0.4f),
                new Vector2(R - hgt * 0.45f, -w * 0.5f),
                new Vector2(R - hgt * 0.12f, -w * 0.46f),
                new Vector2(R, -w * 0.3f),
                new Vector2(R, w * 0.3f),
                new Vector2(R - hgt * 0.12f, w * 0.46f),
                new Vector2(R - hgt * 0.45f, w * 0.5f),
                new Vector2(rimR, w * 0.4f)
            };
            pb[m.tire].AddLathe(Vector3.zero, axleRot, profile, 28, 1f, 1f, 14f);
            // rim barrel with its faces
            pb[m.alu].AddCylinder(new Vector3(w * 0.4f, 0f, 0f), rimR, w * 0.8f, 24, axleRot);
            // hub (motor or bearing hub)
            float hubR = hubMotor ? rimR * 0.62f : rimR * 0.28f;
            pb[m.dark].AddCylinder(new Vector3(w * 0.46f, 0f, 0f), hubR, w * 0.92f, 18, axleRot);
            // spokes on both faces
            for (int i = 0; i < 5; i++)
            {
                var rot = Quaternion.Euler(i * 72f, 0f, 0f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 c = rot * new Vector3(0f, (hubR + rimR) * 0.5f, 0f) + new Vector3(sx * w * 0.405f, 0f, 0f);
                    pb[m.alu].AddBox(c, new Vector3(0.006f, rimR - hubR, Mathf.Max(0.012f, rimR * 0.16f)), rot, Vector2.one);
                }
            }
            // brake disc on the left side
            float discR = Mathf.Min(rimR * 0.92f, R * 0.62f);
            pb[m.disc].AddCylinder(new Vector3(-(w * 0.5f + 0.004f), 0f, 0f), discR, 0.004f, 20, axleRot);
            pb[m.dark].AddCylinder(new Vector3(-(w * 0.5f + 0.003f), 0f, 0f), discR * 0.45f, 0.006f, 12, axleRot);
            pb.Emit(parent, "Wheel");
        }

        /// <summary>Thin cable along a cubic Bézier curve.</summary>
        static void AddCable(MeshData d, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float radius)
        {
            const int steps = 8;
            Vector3 prev = p0;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                d.AddTube(prev, p, radius, 5, false);
                prev = p;
            }
        }

        /// <summary>Coil spring along local +Y starting at base.</summary>
        static void AddHelix(MeshData d, Vector3 basePos, float radius, float height, int turns, float wire)
        {
            int steps = turns * 10;
            Vector3 prev = basePos + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= steps; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                Vector3 p = basePos + new Vector3(Mathf.Cos(a) * radius, height * i / steps, Mathf.Sin(a) * radius);
                d.AddTube(prev, p, wire, 5, false);
                prev = p;
            }
        }
    }
}
