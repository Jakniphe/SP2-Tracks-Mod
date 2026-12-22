using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tracks
{
    // Models and pictures embedded in the DLL, each loaded once and kept.
    internal static class Assets
    {
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        // Layout: see tools/pack_model.py. One submesh per paint slot.
        public static Mesh Model(string name)
        {
            if (meshes.TryGetValue(name, out Mesh mesh) && mesh != null) return mesh;
            using (Stream file = Open(name + ".mesh"))
            using (GZipStream unzipped = new GZipStream(file, CompressionMode.Decompress))
            using (BinaryReader r = new BinaryReader(unzipped))
            {
                if (r.ReadByte() != 'T' || r.ReadByte() != 'R' || r.ReadByte() != 'K' || r.ReadByte() != 'M')
                    throw new InvalidDataException(name + " is not a track model");
                int vertexCount = r.ReadInt32(), submeshes = r.ReadInt32();
                Vector3[] positions = new Vector3[vertexCount], normals = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    positions[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    normals[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                }
                mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.vertices = positions;
                mesh.normals = normals;
                mesh.uv = new Vector2[vertexCount];
                mesh.subMeshCount = submeshes;
                for (int s = 0; s < submeshes; s++)
                {
                    int[] indices = new int[r.ReadInt32()];
                    for (int i = 0; i < indices.Length; i++) indices[i] = r.ReadInt32();
                    mesh.SetTriangles(indices, s);
                }
                mesh.RecalculateBounds();
            }
            meshes[name] = mesh;
            return mesh;
        }

        public static Texture2D Picture(string name)
        {
            if (pictures.TryGetValue(name, out Texture2D picture) && picture != null) return picture;
            using (Stream file = Open(name + ".png"))
            using (MemoryStream bytes = new MemoryStream())
            {
                file.CopyTo(bytes);
                picture = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                {
                    name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp
                };
                if (!picture.LoadImage(bytes.ToArray())) throw new InvalidDataException(name + ".png can't be read");
            }
            pictures[name] = picture;
            return picture;
        }

        private static Stream Open(string file)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(file)
                ?? throw new FileNotFoundException("Not in the DLL: " + file);
        }
    }
}
