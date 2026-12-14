using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElectricRide.Core
{
    /// <summary>
    /// Collects world-space geometry per material and per spatial chunk, then builds
    /// a small number of combined meshes. This keeps draw calls low on mobile while
    /// still allowing frustum culling chunk by chunk.
    /// </summary>
    public sealed class MeshBatcher
    {
        struct Key
        {
            public Material material;
            public int cx, cz;
            public bool shadows;

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = material != null ? material.GetInstanceID() : 0;
                    h = h * 397 ^ cx;
                    h = h * 397 ^ cz;
                    return h * 2 + (shadows ? 1 : 0);
                }
            }

            public override bool Equals(object obj)
            {
                if (!(obj is Key k)) return false;
                return k.material == material && k.cx == cx && k.cz == cz && k.shadows == shadows;
            }
        }

        readonly Dictionary<Key, List<MeshData>> buckets = new Dictionary<Key, List<MeshData>>();
        readonly float chunkSize;
        const int MaxVerticesPerMesh = 60000;

        public MeshBatcher(float chunkSize = 80f)
        {
            this.chunkSize = chunkSize;
        }

        /// <summary>Returns the mesh buffer to write world-space geometry into.</summary>
        public MeshData Get(Material material, Vector3 worldPosition, bool castShadows = true)
        {
            var key = new Key
            {
                material = material,
                cx = Mathf.FloorToInt(worldPosition.x / chunkSize),
                cz = Mathf.FloorToInt(worldPosition.z / chunkSize),
                shadows = castShadows
            };
            if (!buckets.TryGetValue(key, out var list))
            {
                list = new List<MeshData> { new MeshData() };
                buckets[key] = list;
            }
            var last = list[list.Count - 1];
            if (last.VertexCount > MaxVerticesPerMesh)
            {
                last = new MeshData();
                list.Add(last);
            }
            return last;
        }

        public int Build(Transform parent, string prefix)
        {
            int count = 0;
            foreach (var pair in buckets)
            {
                foreach (var data in pair.Value)
                {
                    if (data.VertexCount == 0) continue;
                    var go = new GameObject($"{prefix}_{pair.Key.material.name}_{pair.Key.cx}_{pair.Key.cz}");
                    go.transform.SetParent(parent, false);
                    go.isStatic = true;
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = data.ToMesh(go.name, MaterialLibrary.UsesNormalMap(pair.Key.material));
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = pair.Key.material;
                    mr.shadowCastingMode = pair.Key.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                    mr.lightProbeUsage = LightProbeUsage.Off;
                    mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                    count++;
                }
            }
            buckets.Clear();
            return count;
        }
    }
}
