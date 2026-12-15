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
                firstTime ? "Choisis ton allure. Les vêtements s'achètent ensuite chez Urban Wear." : "Les vêtements restent ceux que tu portes.");
            FramePlayerFace();
            ApplyLook(profile);
            creatorOpen = true;
            onClose = () =>
            {
                // closing the panel keeps what is shown (a first launch is then done too)
                Commit(profile);
            };

            float y = -6f;
            Line(c, "PRÉNOM OU PSEUDO", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 28f), 18, UIFactory.TextDim,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            var field = Widgets.TextField(c, creatorName, "Ex. : Leandro, Inès, Speedy…", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 32f),
                new Vector2(720f, 64f), 16, v => { creatorName = v; });
            field.onValueChanged.AddListener(v => creatorName = v);

            y -= 116f;
            Line(c, "CORPS", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 28f), 18, UIFactory.TextDim,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            new Widgets.Segmented(c, new[] { "HOMME", "FEMME" }, profile.female ? 1 : 0, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y - 32f), 720f, 60f, i =>
                {
                    bool female = i == 1;
                    if (female == profile.female) return;
                    profile.female = female;
                    // a matching default haircut when switching (any style stays available)
                    if (female && (profile.hairStyle == 0 || profile.hairStyle == 1)) profile.hairStyle = CharacterLooks.DefaultHairWoman;
                    if (!female && (profile.hairStyle == 2 || profile.hairStyle == 4)) profile.hairStyle = CharacterLooks.DefaultHairMan;
                    OpenCreator(creatorFirstTime);
                }, 22);

            y -= 112f;
            Line(c, "PEAU", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 28f), 18, UIFactory.TextDim,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            Dots(c, y - 34f, CharacterLooks.SkinTones, profile.skinTone, i => { profile.skinTone = i; OpenCreator(creatorFirstTime); });

            y -= 130f;
            Line(c, "COIFFURE", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 28f), 18, UIFactory.TextDim,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            var styles = new string[CharacterLooks.HairStyleNames.Length];
            for (int i = 0; i < styles.Length; i++) styles[i] = CharacterLooks.HairStyleNames[i].ToUpperInvariant();
            new Widgets.Segmented(c, styles, profile.hairStyle, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 32f), 720f, 60f, i =>
            {
                profile.hairStyle = i;
                OpenCreator(creatorFirstTime);
            }, 18);

            y -= 112f;
            Line(c, "COULEUR DES CHEVEUX", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(720f, 28f), 18, UIFactory.TextDim,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            Dots(c, y - 34f, CharacterLooks.HairColors, profile.hairColor, i => { profile.hairColor = i; OpenCreator(creatorFirstTime); });

            Widgets.Button(c, firstTime ? "C'EST PARTI" : "VALIDER", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(720f, 84f),
                ButtonGreen, Close, 30);
        }

        /// <summary>Round colour chips with their name underneath, centred in one row.</summary>
        void Dots(RectTransform c, float top, CharacterLooks.Choice[] list, int current, System.Action<int> pick)
        {
            float w = 102f;
            for (int i = 0; i < list.Length; i++)
            {
                bool on = i == current;
                var cell = UIFactory.NewRect("Chip" + i, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2((i - (list.Length - 1) * 0.5f) * w, top), new Vector2(w - 8f, 92f));
                var bg = UIFactory.AddImage(cell, UIFactory.RoundedSmall, on ? Selected : UIFactory.CardLight);
                var ring = UIFactory.NewRect("Ring", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(54f, 54f));
                UIFactory.AddImage(ring, UIFactory.Circle, on ? Color.white : new Color(1f, 1f, 1f, 0.15f), false);
                var dot = UIFactory.NewRect("Color", ring, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
                // skin chips show the tone over the texture's own colour
                Color shown = list == CharacterLooks.SkinTones ? list[i].color * new Color(0.86f, 0.66f, 0.53f, 1f) : list[i].color;
                UIFactory.AddImage(dot, UIFactory.Circle, new Color(shown.r, shown.g, shown.b, 1f), false);
                Line(cell, list[i].name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(w - 10f, 26f), 15,
                    on ? UIFactory.Accent : Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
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
