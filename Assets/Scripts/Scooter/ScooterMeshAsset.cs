using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// Detailed scooter model made in Blender by tools/make_scooters.py and stored as a compact
    /// binary file (Resources/ElectricRide/Scooters/Meshes/&lt;id&gt;.bytes).
    ///
    /// Layout (little endian): "ERSM", u16 version, u16 meta count, meta entries
    /// (name, u8 count, f32[count]), u16 part count, then per part: name, u8 lod,
    /// f32[6] bounds, u8 group count, and per material group: material name, u32 vertex
    /// count, u16[3] quantised positions, i16[3] normals, f16[2] uvs, u8 32-bit flag,
    /// u32 index count, indices. Every part is expressed in its own pivot frame.
    /// </summary>
    public sealed class ScooterMeshAsset
    {
        public const string ResourceFolder = "ElectricRide/Scooters/Meshes/";
        const ushort SupportedVersion = 1;

        public sealed class Part
        {
            public string name;
            public int lod;
            public Mesh mesh;
            public string[] materials;
        }

        public readonly Dictionary<string, float[]> meta = new Dictionary<string, float[]>();
        public readonly List<Part> parts = new List<Part>();
        public string id;

        static readonly Dictionary<string, ScooterMeshAsset> cache = new Dictionary<string, ScooterMeshAsset>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();

        /// <summary>Loads (once) and returns the model, or null when the file is missing or invalid.</summary>
        public static ScooterMeshAsset Load(string id) => LoadPath(ResourceFolder, id);

        /// <summary>Same file format for other models (the pets): Resources folder + id.</summary>
        public static ScooterMeshAsset LoadPath(string folder, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string key = folder + id;
            if (cache.TryGetValue(key, out var cached)) return cached;
            ScooterMeshAsset asset = null;
            var text = Resources.Load<TextAsset>(key);
            if (text != null)
            {
                try
                {
                    asset = Parse(id, text.bytes);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Scooter] model '{id}' could not be read, using the procedural model: {e.Message}");
                    asset = null;
                }
                Resources.UnloadAsset(text);
            }
            cache[key] = asset;
            return asset;
        }

        public static ScooterMeshAsset Parse(string id, byte[] data)
        {
            var asset = new ScooterMeshAsset { id = id };
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ERSM") throw new InvalidDataException("bad header");
                ushort version = r.ReadUInt16();
                if (version != SupportedVersion) throw new InvalidDataException("unsupported version " + version);
                int metaCount = r.ReadUInt16();
                for (int i = 0; i < metaCount; i++)
                {
                    string key = ReadString(r);
                    int n = r.ReadByte();
                    var v = new float[n];
                    for (int k = 0; k < n; k++) v[k] = r.ReadSingle();
                    asset.meta[key] = v;
                }
                int partCount = r.ReadUInt16();
                for (int p = 0; p < partCount; p++)
                    asset.parts.Add(ReadPart(r, id));
            }
            return asset;
        }

        static Part ReadPart(BinaryReader r, string id)
        {
            var part = new Part { name = ReadString(r), lod = r.ReadByte() };
            var mn = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var mx = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var span = mx - mn;
            int groups = r.ReadByte();
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var submeshes = new List<int[]>();
            var mats = new List<string>();
            for (int g = 0; g < groups; g++)
            {
                mats.Add(ReadString(r));
                int vc = (int)r.ReadUInt32();
                int baseVertex = positions.Count;
                for (int i = 0; i < vc; i++)
                {
                    float x = r.ReadUInt16() / 65535f, y = r.ReadUInt16() / 65535f, z = r.ReadUInt16() / 65535f;
                    positions.Add(new Vector3(mn.x + x * span.x, mn.y + y * span.y, mn.z + z * span.z));
                }
                for (int i = 0; i < vc; i++)
                {
                    var n = new Vector3(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f);
                    normals.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                }
                for (int i = 0; i < vc; i++)
                    uvs.Add(new Vector2(Mathf.HalfToFloat(r.ReadUInt16()), Mathf.HalfToFloat(r.ReadUInt16())));
                bool wide = r.ReadByte() != 0;
                int ic = (int)r.ReadUInt32();
                var idx = new int[ic];
                for (int i = 0; i < ic; i++) idx[i] = baseVertex + (int)(wide ? r.ReadUInt32() : r.ReadUInt16());
                submeshes.Add(idx);
            }
            var mesh = new Mesh { name = id + "_" + part.name + "_LOD" + part.lod };
            if (positions.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = submeshes.Count;
            for (int s = 0; s < submeshes.Count; s++) mesh.SetTriangles(submeshes[s], s, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            part.mesh = mesh;
            part.materials = mats.ToArray();
            return part;
        }

        static string ReadString(BinaryReader r)
        {
            int n = r.ReadByte();
            return Encoding.UTF8.GetString(r.ReadBytes(n));
        }

        public bool TryGetVector(string key, out Vector3 v)
        {
            if (meta.TryGetValue(key, out var f) && f.Length >= 3)
            {
                v = new Vector3(f[0], f[1], f[2]);
                return true;
            }
            v = Vector3.zero;
            return false;
        }

        public IEnumerable<Part> PartsNamed(string name)
        {
            foreach (var p in parts)
                if (p.name == name) yield return p;
        }

        public bool Has(string name)
        {
            foreach (var p in parts)
                if (p.name == name) return true;
            return false;
        }
    }
}
