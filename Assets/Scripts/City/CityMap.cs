using System.Collections;
using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ElectricRide.City
{
    /// <summary>
    /// Top-down picture of the city rendered once while loading, used by the HUD mini-map
    /// and the scooter's dashboard. North (+Z) is up on the texture.
    /// </summary>
    public sealed class CityMap
    {
        public static CityMap Current { get; private set; }

        public RenderTexture texture;
        public Rect world;                        // x/z covered by the texture
        public List<CityBuilder.Landmark> landmarks = new List<CityBuilder.Landmark>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        public Vector2 WorldToUV(Vector3 p) => new Vector2((p.x - world.xMin) / world.width, (p.z - world.yMin) / world.height);

        /// <summary>Renders the map over two frames (the camera is enabled for exactly one frame).</summary>
        public static IEnumerator Render(CityBuilder.Result city, int size = 1024)
        {
            var map = Prepare(city, size);
            // the camera renders with the next frame, then it is removed
            yield return null;
            yield return null;
            Finish(map);
        }

        /// <summary>Immediate version for editor tools (screenshots).</summary>
        public static CityMap RenderNow(CityBuilder.Result city, int size = 1024)
        {
            var map = Prepare(city, size);
            map.camera.Render();
            Finish(map);
            return map;
        }

        Camera camera;   // only while rendering

        static void Finish(CityMap map)
        {
            var cam = map.camera;
            map.camera = null;
            cam.enabled = false;
            cam.targetTexture = null;
            if (Application.isPlaying) Object.Destroy(cam.gameObject);
            else Object.DestroyImmediate(cam.gameObject);
            Current = map;
        }

        static CityMap Prepare(CityBuilder.Result city, int size)
        {
            var map = new CityMap();
            var b = city.bounds;
            float half = Mathf.Max(b.extents.x, b.extents.z) + 4f;
            map.world = new Rect(b.center.x - half, b.center.z - half, half * 2f, half * 2f);
            if (city.landmarks != null) map.landmarks.AddRange(city.landmarks);
            map.texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "CityMap", useMipMap = true, autoGenerateMips = true };
            map.texture.Create();

            var go = new GameObject("MapCamera");
            var cam = go.AddComponent<Camera>();
            map.camera = cam;
            cam.orthographic = true;
            cam.orthographicSize = half;
            cam.aspect = 1f;
            cam.transform.SetPositionAndRotation(new Vector3(b.center.x, 400f, b.center.z), Quaternion.Euler(90f, 0f, 0f));
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.22f, 0.16f);
            cam.cullingMask = ~((1 << GameLayers.Actors) | (1 << 5));
            cam.targetTexture = map.texture;
            cam.depth = -50f;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            return map;
        }
    }
}
