using System;
using System.Numerics;
using System.Reflection;
using BirdEngine.Graphics;
using BirdGame.Common;
using BirdGame.World;
using Silk.NET.OpenGL;

namespace BirdGame.Rendering
{
    /// <summary>
    /// Meshes for collectible items. Uses the 3D Model agent's EnvironmentModels.ItemMesh(ResourceKind) when it exists
    /// (looked up at runtime so this compiles before that file lands); otherwise builds simple fallback meshes here.
    /// </summary>
    public static class ItemMeshes
    {
        public static bool UsingModelAgentMeshes { get; private set; }

        public static Mesh[] Load(GL gl)
        {
            var kinds = (ResourceKind[])Enum.GetValues(typeof(ResourceKind));
            var result = new Mesh[kinds.Length];
            MethodInfo external = FindExternal();
            UsingModelAgentMeshes = external != null;
            foreach (var k in kinds)
            {
                Mesh mesh = null;
                if (external != null)
                {
                    try
                    {
                        object o = external.Invoke(null, new object[] { k });
                        var md = o as MeshData;
                        if (md != null && md.VertexCount > 0) mesh = new Mesh(gl, md);
                        else if (o is Mesh) mesh = (Mesh)o;
                    }
                    catch (Exception ex) { Log.Warn("EnvironmentModels.ItemMesh(" + k + ") failed: " + ex.Message); }
                }
                if (mesh == null) mesh = new Mesh(gl, Fallback(k));
                result[(int)k] = mesh;
            }
            Log.Info("Item meshes: " + (UsingModelAgentMeshes ? "EnvironmentModels.ItemMesh" : "built-in fallback"));
            return result;
        }

        static MethodInfo FindExternal()
        {
            try
            {
                foreach (var t in typeof(ItemMeshes).Assembly.GetTypes())
                {
                    if (t.Name != "EnvironmentModels") continue;
                    var m = t.GetMethod("ItemMesh", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(ResourceKind) }, null);
                    if (m != null) return m;
                }
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>PLACEHOLDER item meshes (simple shapes) used only if the Model agent's item meshes are missing.</summary>
        public static MeshData Fallback(ResourceKind k)
        {
            var m = new MeshData();
            switch (k)
            {
                case ResourceKind.Berries:
                    {
                        var red = new Vector4(0.75f, 0.08f, 0.16f, 1); var dark = new Vector4(0.45f, 0.05f, 0.25f, 1);
                        Vector3[] p = { new Vector3(0, 0.07f, 0), new Vector3(0.07f, 0.06f, 0.03f), new Vector3(-0.06f, 0.06f, 0.04f), new Vector3(0.02f, 0.06f, -0.07f), new Vector3(0.01f, 0.13f, 0.01f) };
                        for (int i = 0; i < p.Length; i++) Primitives.Ellipsoid(m, p[i], new Vector3(0.045f), i % 2 == 0 ? red : dark, 10, 6);
                        Primitives.Ellipsoid(m, new Vector3(0.05f, 0.16f, -0.02f), new Vector3(0.07f, 0.012f, 0.035f), new Vector4(0.2f, 0.55f, 0.15f, 1), 8, 4);
                        break;
                    }
                case ResourceKind.Water:
                    Primitives.Ellipsoid(m, new Vector3(0, 0.01f, 0), new Vector3(0.45f, 0.03f, 0.35f), new Vector4(0.25f, 0.55f, 0.9f, 1), 16, 6);
                    Primitives.Ellipsoid(m, new Vector3(0.05f, 0.1f, 0), new Vector3(0.07f, 0.09f, 0.07f), new Vector4(0.45f, 0.75f, 1f, 1), 10, 8);
                    break;
                case ResourceKind.Seeds:
                    {
                        var c1 = new Vector4(0.78f, 0.65f, 0.38f, 1); var c2 = new Vector4(0.55f, 0.42f, 0.22f, 1);
                        for (int i = 0; i < 9; i++)
                        {
                            float a = i * 2.4f, r = 0.02f + (i % 3) * 0.03f;
                            Primitives.Ellipsoid(m, new Vector3((float)Math.Cos(a) * r, 0.02f + (i == 0 ? 0.03f : 0), (float)Math.Sin(a) * r), new Vector3(0.018f, 0.014f, 0.03f), i % 2 == 0 ? c1 : c2, 8, 4);
                        }
                        break;
                    }
                case ResourceKind.Acorns:
                    for (int i = 0; i < 2; i++)
                    {
                        var o = new Vector3(i * 0.09f - 0.045f, 0, i * 0.03f);
                        Primitives.Ellipsoid(m, o + new Vector3(0, 0.06f, 0), new Vector3(0.04f, 0.055f, 0.04f), new Vector4(0.62f, 0.4f, 0.16f, 1), 10, 8);
                        Primitives.Ellipsoid(m, o + new Vector3(0, 0.1f, 0), new Vector3(0.046f, 0.025f, 0.046f), new Vector4(0.36f, 0.25f, 0.12f, 1), 10, 6);
                        Primitives.Cylinder(m, o + new Vector3(0, 0.12f, 0), 0.006f, 0.004f, 0.025f, new Vector4(0.3f, 0.2f, 0.1f, 1), 6);
                    }
                    break;
                case ResourceKind.IceCrystals:
                    {
                        var ice = new Vector4(0.7f, 0.9f, 1f, 1);
                        for (int i = 0; i < 4; i++)
                        {
                            var shard = new MeshData();
                            Primitives.Cylinder(shard, Vector3.Zero, 0.035f, 0.0f, 0.18f + i * 0.04f, ice, 5);
                            var rot = Matrix4x4.CreateRotationZ(0.35f * (i - 1.5f)) * Matrix4x4.CreateRotationY(i * 1.7f) * Matrix4x4.CreateTranslation(0, 0, 0);
                            m.Append(shard, rot);
                        }
                        break;
                    }
                default: // Feathers
                    {
                        var vane = new MeshData();
                        Primitives.Ellipsoid(vane, new Vector3(0, 0.0f, 0.09f), new Vector3(0.035f, 0.006f, 0.11f), new Vector4(0.92f, 0.92f, 0.95f, 1), 10, 4);
                        var shaft = new MeshData();
                        Primitives.Cylinder(shaft, Vector3.Zero, 0.004f, 0.002f, 0.26f, new Vector4(0.85f, 0.8f, 0.7f, 1), 5, false);
                        vane.Append(shaft, Matrix4x4.CreateRotationX((float)Math.PI / 2) * Matrix4x4.CreateTranslation(0, 0, -0.04f));
                        m.Append(vane, Matrix4x4.CreateRotationX(-0.25f) * Matrix4x4.CreateTranslation(0, 0.05f, 0));
                        break;
                    }
            }
            return m;
        }
    }
}
