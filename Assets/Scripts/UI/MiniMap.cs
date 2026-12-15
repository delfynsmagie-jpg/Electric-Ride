using ElectricRide.City;
using ElectricRide.Player;
using UnityEngine;
using UnityEngine.UI;

namespace ElectricRide.UI
{
    /// <summary>
    /// Round mini-map in the HUD: the city picture rotates around the player so the heading
    /// is always up; shops and places are shown as coloured dots, with a north marker.
    /// </summary>
    public sealed class MiniMap : MonoBehaviour
    {
        public PlayerController player;
        public float metersAcross = 140f;
        RectTransform content, north, frame;
        RawImage image;
        float size;
        bool landmarksPlaced;

        static readonly Color Frame = new Color(0.04f, 0.05f, 0.06f, 0.75f);

        public static MiniMap Create(RectTransform parent, PlayerController player, float size = 250f)
        {
            var holder = UIFactory.NewRect("MiniMap", parent, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-24f - size * 0.5f, -150f - size * 0.5f), new Vector2(size + 12f, size + 12f));
            // the frame stays hidden until the city map exists
            var rt = UIFactory.Stretch("Frame", holder);
            UIFactory.AddImage(rt, UIFactory.Circle, Frame, false);
            var maskRt = UIFactory.NewRect("Mask", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var maskImg = UIFactory.AddImage(maskRt, UIFactory.Circle, Color.white, false);
            maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var m = holder.gameObject.AddComponent<MiniMap>();
            m.frame = rt;
            m.player = player;
            m.size = size;
            m.content = UIFactory.NewRect("Map", maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            m.image = m.content.gameObject.AddComponent<RawImage>();
            m.image.raycastTarget = false;
            m.image.color = new Color(0.8f, 0.88f, 0.95f, 1f);
            // player marker
            var me = UIFactory.NewRect("Me", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            UIFactory.AddImage(me, UIFactory.Circle, Color.white, false);
            var meIn = UIFactory.NewRect("In", me, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
            UIFactory.AddImage(meIn, UIFactory.Circle, UIFactory.Accent, false);
            var cone = UIFactory.NewRect("Heading", me, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(8f, 16f));
            UIFactory.AddImage(cone, UIFactory.RoundedSmall, Color.white, false);
            // north marker on the rim
            m.north = UIFactory.NewRect("North", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
            UIFactory.AddImage(m.north, UIFactory.Circle, new Color(0.9f, 0.25f, 0.3f), false);
            UIFactory.Label(m.north, "N", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            rt.gameObject.SetActive(false);
            return m;
        }

        void LateUpdate()
        {
            var map = CityMap.Current;
            if (map == null || player == null) return;
            if (!frame.gameObject.activeSelf) frame.gameObject.SetActive(true);
            if (image.texture != map.texture) image.texture = map.texture;
            float scale = map.world.width / metersAcross;
            float s = size * scale;
            content.sizeDelta = new Vector2(s, s);
            if (!landmarksPlaced) PlaceLandmarks(map);
            Transform t = player.CurrentScooter != null ? player.CurrentScooter.transform : player.transform;
            Vector2 uv = map.WorldToUV(t.position);
            float yaw = t.eulerAngles.y;
            if (player.cameraTransform != null) yaw = player.cameraTransform.eulerAngles.y;   // the map turns with the view
            var rot = Quaternion.Euler(0f, 0f, yaw);
            content.localRotation = rot;
            content.anchoredPosition = rot * new Vector2((0.5f - uv.x) * s, (0.5f - uv.y) * s);
            north.anchoredPosition = rot * new Vector2(0f, size * 0.5f + 2f);
        }

        void PlaceLandmarks(CityMap map)
        {
            landmarksPlaced = true;
            foreach (var l in map.landmarks)
            {
                Vector2 uv = map.WorldToUV(l.position);
                var dot = UIFactory.NewRect("L_" + l.id, content, new Vector2(uv.x, uv.y), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
                UIFactory.AddImage(dot, UIFactory.Circle, ColorFor(l.id), false);
                // keep the dots upright and the same size whatever the zoom
                dot.gameObject.AddComponent<KeepUpright>();
            }
        }

        static Color ColorFor(string id)
        {
            switch (id)
            {
                case "showroom": return new Color(0.24f, 0.86f, 0.52f);
                case "atelier": return new Color(1f, 0.54f, 0.12f);
                case "clothes": return new Color(1f, 0.31f, 0.55f);
                case "pets": return new Color(0.62f, 0.45f, 1f);
                case "cafe": return new Color(0.85f, 0.6f, 0.35f);
                case "recharge": return new Color(0.2f, 0.75f, 1f);
                case "depot": return new Color(1f, 0.82f, 0.25f);
                default: return new Color(1f, 1f, 1f, 0.7f);
            }
        }

        sealed class KeepUpright : MonoBehaviour
        {
            void LateUpdate() => transform.rotation = transform.parent.parent.rotation;
        }
    }
}
