using ElectricRide.CameraSystem;
using ElectricRide.Core;
using ElectricRide.Player;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// Character creation, shown at the first launch and from the profile: first name or
    /// nickname, man or woman, skin tone, hair style and hair colour. The character stands
    /// facing the camera on the left of the panel and changes live. Clothes are not chosen
    /// here: everybody starts in a plain T-shirt, jeans and white trainers, the rest is sold
    /// at Urban Wear.
    /// </summary>
    public sealed partial class MenuManager
    {
        /// <summary>Last values typed but not yet validated (the panel is rebuilt on every change).</summary>
        string creatorName;
        bool creatorFirstTime, creatorOpen;

        public static event System.Action CharacterValidated;

        public void OpenCreator(bool firstTime)
        {
            var profile = PlayerProfile.Ensure();
            creatorFirstTime = firstTime;
            // a change rebuilds the panel: that is not a validation
            if (creatorOpen) onClose = null;
            if (creatorName == null) creatorName = firstTime && profile.playerName == "Rider" ? "" : profile.playerName;
            var c = OpenSide(firstTime ? "TON PERSONNAGE" : "MODIFIER MON PERSONNAGE",
                firstTime ? "Vêtements en vente chez Urban Wear" : "Tes vêtements ne changent pas");
            FramePlayerFace();
            ApplyLook(profile);
            creatorOpen = true;
            onClose = () =>
            {
                // closing the panel keeps what is shown (a first launch is then done too)
                Commit(profile);
            };

            float y = -4f;
            StepTitle(c, 1, "PRÉNOM OU PSEUDO", y);
            var field = Widgets.TextField(c, creatorName, "Ex. : Leandro, Inès, Speedy…", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 40f),
                new Vector2(720f, 66f), 16, v => { creatorName = v; });
            field.onValueChanged.AddListener(v => creatorName = v);

            y -= 126f;
            StepTitle(c, 2, "CORPS", y);
            for (int i = 0; i < 2; i++)
            {
                bool female = i == 1;
                BodyCard(c, female, profile.female == female, new Vector2((i - 0.5f) * 364f, y - 40f), () =>
                {
                    if (female == profile.female) return;
                    profile.female = female;
                    // a matching default haircut when switching (any style stays available)
                    if (female && (profile.hairStyle == 0 || profile.hairStyle == 1)) profile.hairStyle = CharacterLooks.DefaultHairWoman;
                    if (!female && (profile.hairStyle == 2 || profile.hairStyle == 4)) profile.hairStyle = CharacterLooks.DefaultHairMan;
                    OpenCreator(creatorFirstTime);
                });
            }

            y -= 176f;
            StepTitle(c, 3, "COULEUR DE PEAU", y);
            Dots(c, y - 40f, CharacterLooks.SkinTones, profile.skinTone, i => { profile.skinTone = i; OpenCreator(creatorFirstTime); });

            y -= 148f;
            StepTitle(c, 4, "COIFFURE", y);
            var styles = new string[CharacterLooks.HairStyleNames.Length];
            for (int i = 0; i < styles.Length; i++) styles[i] = CharacterLooks.HairStyleNames[i].ToUpperInvariant();
            new Widgets.Segmented(c, styles, profile.hairStyle, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 40f), 720f, 62f, i =>
            {
                profile.hairStyle = i;
                OpenCreator(creatorFirstTime);
            }, 18);

            y -= 120f;
            StepTitle(c, 5, "COULEUR DES CHEVEUX", y);
            Dots(c, y - 40f, CharacterLooks.HairColors, profile.hairColor, i => { profile.hairColor = i; OpenCreator(creatorFirstTime); });

            // random look, then validate
            var dice = Widgets.Button(c, "", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-290f, 26f), new Vector2(140f, 88f),
                new Color(0.16f, 0.18f, 0.23f, 1f), () =>
                {
                    var rnd = new System.Random();
                    profile.female = rnd.Next(2) == 1;
                    profile.skinTone = rnd.Next(CharacterLooks.SkinTones.Length);
                    profile.hairStyle = rnd.Next(CharacterLooks.HairStyleNames.Length);
                    profile.hairColor = rnd.Next(CharacterLooks.HairColors.Length);
                    OpenCreator(creatorFirstTime);
                });
            var diceIcon = UIFactory.NewRect("Dice", (RectTransform)dice.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(40f, 40f));
            diceIcon.gameObject.AddComponent<RawImage>().texture = Widgets.Icon("dice");
            diceIcon.GetComponent<RawImage>().raycastTarget = false;
            Line((RectTransform)dice.transform, "HASARD", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(130f, 24f), 15,
                UIFactory.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            Widgets.Button(c, firstTime ? "C'EST PARTI  ›" : "VALIDER  ›", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(76f, 26f), new Vector2(568f, 88f),
                ButtonGreen, Close, 30);
        }

        /// <summary>Numbered step title: a green disc with the number, then the label.</summary>
        void StepTitle(RectTransform c, int number, string text, float y)
        {
            var row = UIFactory.NewRect("Step" + number, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 32f));
            var disc = UIFactory.NewRect("Number", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            UIFactory.AddImage(disc, UIFactory.Circle, UIFactory.Accent, false);
            UIFactory.Label(disc, number.ToString(), 17, new Color(0.02f, 0.08f, 0.05f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Line(row, text, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(660f, 30f), 19, Color.white,
                TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        /// <summary>Big man / woman card with a silhouette; the chosen one is outlined in green with a tick.</summary>
        void BodyCard(RectTransform c, bool female, bool on, Vector2 pos, System.Action pick)
        {
            var card = UIFactory.NewRect(female ? "Woman" : "Man", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(352f, 124f));
            if (on)
            {
                var edge = UIFactory.Stretch("Edge", card);
                edge.offsetMin = new Vector2(-3f, -3f);
                edge.offsetMax = new Vector2(3f, 3f);
                UIFactory.AddImage(edge, UIFactory.RoundedSmall, UIFactory.Accent, false);
            }
            var bg = UIFactory.AddImage(card, UIFactory.RoundedSmall, on ? new Color(0.07f, 0.26f, 0.17f, 1f) : UIFactory.CardLight);
            var iconRt = UIFactory.NewRect("Icon", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(84f, 84f));
            var icon = iconRt.gameObject.AddComponent<RawImage>();
            icon.texture = Widgets.Icon(female ? "woman" : "man");
            icon.color = on ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            icon.raycastTarget = false;
            Line(card, female ? "FEMME" : "HOMME", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(132f, 0f), new Vector2(200f, 44f), 30,
                on ? Color.white : UIFactory.TextDim, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            if (on) Tick(card, new Vector2(-26f, -26f), 36f);
            else Tap(card, bg, pick);
        }

        /// <summary>Green disc with a white tick, in the top right corner of a chosen item.</summary>
        static void Tick(RectTransform parent, Vector2 pos, float size)
        {
            var disc = UIFactory.NewRect("Tick", parent, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            UIFactory.AddImage(disc, UIFactory.Circle, UIFactory.Accent, false);
            var t = UIFactory.NewRect("Glyph", disc, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.62f, size * 0.62f));
            var img = t.gameObject.AddComponent<RawImage>();
            img.texture = Widgets.Icon("check");
            img.color = new Color(0.02f, 0.1f, 0.05f);
            img.raycastTarget = false;
        }

        /// <summary>Round colour swatches with their name underneath, centred in one row; the chosen one is bigger with a tick.</summary>
        void Dots(RectTransform c, float top, CharacterLooks.Choice[] list, int current, System.Action<int> pick)
        {
            float w = 720f / Mathf.Max(7, list.Length);
            for (int i = 0; i < list.Length; i++)
            {
                bool on = i == current;
                var cell = UIFactory.NewRect("Chip" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((i - (list.Length - 1) * 0.5f) * w, top), new Vector2(w - 6f, 100f));
                var bg = UIFactory.AddImage(cell, UIFactory.RoundedSmall, on ? new Color(0.07f, 0.26f, 0.17f, 1f) : new Color(1f, 1f, 1f, 0.04f));
                float d = on ? 64f : 56f;
                var ring = UIFactory.NewRect("Ring", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(d, d));
                UIFactory.AddImage(ring, UIFactory.Circle, on ? Color.white : new Color(1f, 1f, 1f, 0.18f), false);
                var dot = UIFactory.NewRect("Color", ring, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d - 8f, d - 8f));
                // skin swatches show the tone over the texture's own colour
                Color shown = list == CharacterLooks.SkinTones ? list[i].color * new Color(0.86f, 0.66f, 0.53f, 1f) : list[i].color;
                UIFactory.AddImage(dot, UIFactory.Circle, new Color(shown.r, shown.g, shown.b, 1f), false);
                // soft highlight on the top of the swatch
                var shine = UIFactory.NewRect("Shine", dot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-(d - 8f) * 0.16f, (d - 8f) * 0.18f),
                    new Vector2((d - 8f) * 0.34f, (d - 8f) * 0.22f));
                UIFactory.AddImage(shine, UIFactory.Circle, new Color(1f, 1f, 1f, 0.22f), false);
                if (on) Tick(ring, new Vector2(-6f, -6f), 26f);
                Line(cell, list[i].name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(w - 8f, 24f), 15,
                    on ? UIFactory.Accent : new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, FontStyle.Bold);
                int index = i;
                if (!on) Tap(cell, bg, () => pick(index));
            }
        }

        void ApplyLook(PlayerProfile profile)
        {
            if (player == null) return;
            player.ApplyOutfit(ClothesCatalog.For(profile));
            var rider = player.GetComponentInChildren<RiderAnimator>(true);
            if (rider != null) rider.SetHelmet(player.State != PlayerState.OnFoot);
        }

        void Commit(PlayerProfile profile)
        {
            creatorOpen = false;
            if (!string.IsNullOrWhiteSpace(creatorName))
            {
                string n = creatorName.Trim();
                profile.playerName = n.Length > 16 ? n.Substring(0, 16) : n;
            }
            creatorName = null;
            bool first = !profile.characterCreated;
            profile.characterCreated = true;
            profile.Save();
            ApplyLook(profile);
            if (first) CharacterValidated?.Invoke();
        }

        /// <summary>Camera in front of the character, a little to its left, at head and chest height.</summary>
        void FramePlayerFace()
        {
            if (player == null) return;
            var t = player.transform;
            Vector3 chest = t.position + Vector3.up * 1.15f;
            Vector3 cam = chest + t.forward * 3.0f + t.right * -0.2f + Vector3.up * 0.12f;
            ThirdPersonCamera.Showcase(cam, chest, 40f);
        }
    }
}
