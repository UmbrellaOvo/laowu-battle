using System.Collections.Generic;
using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>Accumulates colored triangle geometry into one vertex-colored mesh.</summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Vector3> _norms = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();

        public void AddTri(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            Vector3 n = Vector3.Cross(c - a, b - a).normalized;
            AddTriN(a, b, c, n, color);
        }

        public void AddTriN(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color)
        {
            int i0 = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c);
            _norms.Add(normal); _norms.Add(normal); _norms.Add(normal);
            _colors.Add(color); _colors.Add(color); _colors.Add(color);
            _tris.Add(i0); _tris.Add(i0 + 1); _tris.Add(i0 + 2);
        }

        /// <summary>Quad given its center, half-extent right (u), half-extent "up" (v) and outward normal.</summary>
        public void AddFace(Vector3 center, Vector3 u, Vector3 v, Vector3 normal, Color color)
        {
            Vector3 bl = center - u - v;
            Vector3 tl = center - u + v;
            Vector3 tr = center + u + v;
            Vector3 br = center + u - v;
            int i0 = _verts.Count;
            _verts.Add(bl); _verts.Add(tl); _verts.Add(tr); _verts.Add(br);
            _norms.Add(normal); _norms.Add(normal); _norms.Add(normal); _norms.Add(normal);
            _colors.Add(color); _colors.Add(color); _colors.Add(color); _colors.Add(color);
            _tris.Add(i0); _tris.Add(i0 + 1); _tris.Add(i0 + 2);
            _tris.Add(i0); _tris.Add(i0 + 2); _tris.Add(i0 + 3);
        }

        public void AddBox(Vector3 center, Vector3 size, Color color)
        {
            AddBox(center, size, color, Quaternion.identity);
        }

        public void AddBox(Vector3 center, Vector3 size, Color color, Quaternion rot)
        {
            Vector3 ax = rot * Vector3.right * (size.x * 0.5f);
            Vector3 ay = rot * Vector3.up * (size.y * 0.5f);
            Vector3 az = rot * Vector3.forward * (size.z * 0.5f);
            Vector3 nx = rot * Vector3.right;
            Vector3 ny = rot * Vector3.up;
            Vector3 nz = rot * Vector3.forward;

            AddFace(center + az, ax, ay, nz, color);    // +Z
            AddFace(center - az, -ax, ay, -nz, color);  // -Z
            AddFace(center + ax, -az, ay, nx, color);   // +X
            AddFace(center - ax, az, ay, -nx, color);   // -X
            AddFace(center + ay, az, ax, ny, color);    // +Y (top)
            AddFace(center - ay, ax, az, -ny, color);   // -Y (bottom)
        }

        /// <summary>Pyramid with a square base centered at baseCenter (base at baseCenter.y) and apex above.</summary>
        public void AddPyramid(Vector3 baseCenter, float sizeX, float sizeZ, float height, Color color)
        {
            float hx = sizeX * 0.5f;
            float hz = sizeZ * 0.5f;
            Vector3 c00 = baseCenter + new Vector3(-hx, 0f, -hz);
            Vector3 c10 = baseCenter + new Vector3(hx, 0f, -hz);
            Vector3 c11 = baseCenter + new Vector3(hx, 0f, hz);
            Vector3 c01 = baseCenter + new Vector3(-hx, 0f, hz);
            Vector3 apex = baseCenter + new Vector3(0f, height, 0f);

            AddTri(c01, apex, c11, color); // +Z
            AddTri(c10, apex, c00, color); // -Z
            AddTri(c10, c11, apex, color); // +X
            AddTri(c01, c00, apex, color); // -X
            AddFace(baseCenter, new Vector3(0f, 0f, hz), new Vector3(hx, 0f, 0f), Vector3.down, color);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_verts);
            mesh.SetNormals(_norms);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>Shared vertex-color materials, cached primitive meshes and helpers for blocky 3D visuals.</summary>
    public static class BlockKit
    {
        private static Material _opaque;
        private static Material _trans;
        private static Material _outline;
        private static Mesh _unitBox;
        private static Mesh _topPivotBox;
        private static Mesh _quad;
        private static Mesh _cylinder;
        private static Mesh _pyramid;
        private static Mesh _disc;
        private static Mesh _ring;
        private static readonly MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        public static void Init()
        {
            if (_opaque != null) return;
            _opaque = new Material(Shader.Find("LaoWu/BlockLit"));
            _trans = new Material(Shader.Find("LaoWu/BlockTrans"));
            Shader outlineShader = Shader.Find("LaoWu/Outline");
            if (outlineShader != null) _outline = new Material(outlineShader);

            var b = new MeshBuilder();
            b.AddBox(Vector3.zero, Vector3.one, Color.white);
            _unitBox = b.ToMesh("UnitBox");

            b = new MeshBuilder();
            b.AddBox(new Vector3(0f, -0.5f, 0f), Vector3.one, Color.white);
            _topPivotBox = b.ToMesh("TopPivotBox");

            b = new MeshBuilder();
            b.AddFace(Vector3.zero, new Vector3(0f, 0f, 0.5f), new Vector3(0.5f, 0f, 0f), Vector3.up, Color.white);
            _quad = b.ToMesh("Quad");

            b = new MeshBuilder();
            b.AddPyramid(new Vector3(0f, 0f, 0f), 1f, 1f, 1f, Color.white);
            _pyramid = b.ToMesh("Pyramid");

            _cylinder = BuildCylinder(12, 0.5f, 1f, "Cylinder");
            _disc = BuildDisc(22, 0.5f, "Disc");
            _ring = BuildRing(28, 0.5f, 0.41f, "Ring");
        }

        public static Mesh UnitBox { get { Init(); return _unitBox; } }
        public static Mesh TopPivotBox { get { Init(); return _topPivotBox; } }
        public static Mesh Quad { get { Init(); return _quad; } }
        public static Mesh Cylinder { get { Init(); return _cylinder; } }
        public static Mesh Pyramid { get { Init(); return _pyramid; } }
        public static Mesh Disc { get { Init(); return _disc; } }
        public static Mesh Ring { get { Init(); return _ring; } }
        public static Material OpaqueMat { get { Init(); return _opaque; } }
        public static Material TransMat { get { Init(); return _trans; } }
        public static Material OutlineMat { get { Init(); return _outline != null ? _outline : _trans; } }

        /// <summary>White rim shell (inverted hull). Tint alpha controls how bright the rim is.</summary>
        public static MeshRenderer OutlinePart(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Color color)
        {
            Init();
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _outline != null ? _outline : _trans;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            SetColor(mr, color);
            return mr;
        }

        private static Mesh BuildCylinder(int seg, float radius, float height, string name)
        {
            var b = new MeshBuilder();
            float half = height * 0.5f;
            Vector3 top = new Vector3(0f, half, 0f);
            Vector3 bottom = new Vector3(0f, -half, 0f);
            for (int i = 0; i < seg; i++)
            {
                float a0 = (float)(i * 2.0 * System.Math.PI / seg);
                float a1 = (float)((i + 1) * 2.0 * System.Math.PI / seg);
                float am = (a0 + a1) * 0.5f;
                Vector3 r0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 r1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 n = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
                Vector3 p0b = r0 + bottom, p0t = r0 + top, p1b = r1 + bottom, p1t = r1 + top;
                b.AddTriN(p0b, p0t, p1t, n, Color.white);
                b.AddTriN(p0b, p1t, p1b, n, Color.white);
                b.AddTriN(top, r0 + top, r1 + top, Vector3.up, Color.white);
                b.AddTriN(bottom, r0 + bottom, r1 + bottom, Vector3.down, Color.white);
            }
            return b.ToMesh(name);
        }

        private static Mesh BuildDisc(int seg, float radius, string name)
        {
            var b = new MeshBuilder();
            Vector3 c = Vector3.zero;
            for (int i = 0; i < seg; i++)
            {
                float a0 = (float)(i * 2.0 * System.Math.PI / seg);
                float a1 = (float)((i + 1) * 2.0 * System.Math.PI / seg);
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                b.AddTriN(c, p0, p1, Vector3.up, Color.white);
            }
            return b.ToMesh(name);
        }

        private static Mesh BuildRing(int seg, float outer, float inner, string name)
        {
            var b = new MeshBuilder();
            for (int i = 0; i < seg; i++)
            {
                float a0 = (float)(i * 2.0 * System.Math.PI / seg);
                float a1 = (float)((i + 1) * 2.0 * System.Math.PI / seg);
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * outer, 0f, Mathf.Sin(a0) * outer);
                Vector3 o1 = new Vector3(Mathf.Cos(a1) * outer, 0f, Mathf.Sin(a1) * outer);
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * inner, 0f, Mathf.Sin(a0) * inner);
                Vector3 i1 = new Vector3(Mathf.Cos(a1) * inner, 0f, Mathf.Sin(a1) * inner);
                b.AddTriN(o0, o1, i1, Vector3.up, Color.white);
                b.AddTriN(o0, i1, i0, Vector3.up, Color.white);
            }
            return b.ToMesh(name);
        }

        public static void SetColor(Renderer r, Color c)
        {
            if (r == null) return;
            Mpb.Clear();
            Mpb.SetColor(TintId, c);
            r.SetPropertyBlock(Mpb);
        }

        public static MeshRenderer Part(Transform parent, string name, Mesh mesh, Color color, Vector3 localPos, Vector3 localEuler, Vector3 localScale, bool transparent = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = transparent ? TransMat : OpaqueMat;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            SetColor(mr, color);
            return mr;
        }

        public static void SetActive(Renderer r, bool on)
        {
            if (r != null && r.enabled != on) r.enabled = on;
        }
    }
}
