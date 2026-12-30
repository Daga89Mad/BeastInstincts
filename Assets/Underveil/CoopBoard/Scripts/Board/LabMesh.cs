using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underveil.CoopBoard
{
    /// <summary>Ejes locales de una pieza del decorado (posición y giro).</summary>
    public struct LabFrame
    {
        public Vector3 o, x, y, z;

        public LabFrame(Vector3 origin)
        {
            o = origin; x = Vector3.right; y = Vector3.up; z = Vector3.forward;
        }

        /// <summary>Ejes con Z hacia 'forward' (horizontal).</summary>
        public LabFrame(Vector3 origin, Vector3 forward)
        {
            o = origin; z = forward; y = Vector3.up; x = Vector3.Cross(Vector3.up, forward);
        }

        public Vector3 W(Vector3 p) => o + x * p.x + y * p.y + z * p.z;
        public Vector3 W(float px, float py, float pz) => o + x * px + y * py + z * pz;

        /// <summary>Ejes desplazados y girados (radianes). 'pitch' positivo inclina la parte de arriba hacia Z.</summary>
        public LabFrame At(float px, float py, float pz, float yaw = 0f, float pitch = 0f)
        {
            var f = this;
            f.o = W(px, py, pz);
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            f.x = x * c - z * s;
            f.z = x * s + z * c;
            if (pitch != 0f)
            {
                float a = Mathf.Cos(pitch), b = Mathf.Sin(pitch);
                var up = f.y * a + f.z * b;
                f.z = f.z * a - f.y * b;
                f.y = up;
            }
            return f;
        }
    }

    /// <summary>
    /// Junta el decorado fijo en pocas mallas, una por material y por zona de 2x2 casillas: en el móvil se dibuja mucho
    /// más rápido que con un objeto por pieza, y cada zona recibe las luces que tiene cerca (URP admite 4 por objeto).
    /// Las texturas se proyectan según la posición, así que no se repiten igual en cada casilla.
    /// </summary>
    public class LabMesh
    {
        private class Part
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector4> t = new List<Vector4>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> i = new List<int>();
        }

        private readonly Dictionary<(int x, int z, Material mat), Part> _parts = new Dictionary<(int x, int z, Material mat), Part>();
        private readonly HashSet<Material> _noShadow = new HashSet<Material>();
        private readonly float _zone;

        public LabMesh(float zone) { _zone = zone; }

        /// <summary>Material cuyas piezas no proyectan sombra (luces, cristales, cables).</summary>
        public Material NoShadow(Material m) { _noShadow.Add(m); return m; }

        private Part For(Vector3 at, Material m)
        {
            var key = (Mathf.FloorToInt(at.x / _zone), Mathf.FloorToInt(at.z / _zone), m);
            if (!_parts.TryGetValue(key, out var p)) _parts[key] = p = new Part();
            return p;
        }

        // ───────────── vértices ─────────────

        /// <summary>Añade un vértice con la textura proyectada en el eje dominante de 'face'.</summary>
        private static int Vertex(Part p, Vector3 pos, Vector3 normal, Vector3 face, Vector2 size, Vector2? uv)
        {
            float ax = Mathf.Abs(face.x), ay = Mathf.Abs(face.y), az = Mathf.Abs(face.z);
            Vector3 u, v;
            if (ay >= ax && ay >= az) { u = Vector3.right; v = Vector3.forward; }
            else if (ax >= az) { u = Vector3.forward; v = Vector3.up; }
            else { u = Vector3.right; v = Vector3.up; }
            var tan = (u - normal * Vector3.Dot(u, normal)).normalized;
            float w = Vector3.Dot(Vector3.Cross(normal, tan), v) < 0f ? -1f : 1f;
            p.v.Add(pos);
            p.n.Add(normal);
            p.t.Add(new Vector4(tan.x, tan.y, tan.z, w));
            p.uv.Add(uv ?? new Vector2(Vector3.Dot(pos, u) / size.x, Vector3.Dot(pos, v) / size.y));
            return p.v.Count - 1;
        }

        private static void Triangle(Part p, int a, int b, int c, Vector3 face)
        {
            bool front = Vector3.Dot(Vector3.Cross(p.v[b] - p.v[a], p.v[c] - p.v[a]), face) > 0f;
            p.i.Add(a);
            p.i.Add(front ? b : c);
            p.i.Add(front ? c : b);
        }

        /// <summary>Cuadrilátero plano visto desde 'normal'. Con 'uv' (esquina inferior izquierda y tamaño) no se proyecta la textura.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Material m, Rect? uv = null)
        {
            var p = For((a + c) * 0.5f, m);
            Quad(p, a, b, c, d, normal, LabMaterials.SizeOf(m), uv);
        }

        private static void Quad(Part p, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 size, Rect? uv)
        {
            Vector2? ua = null, ub = null, uc = null, ud = null;
            if (uv.HasValue)
            {
                var r = uv.Value;
                ua = new Vector2(r.xMin, r.yMin); ub = new Vector2(r.xMax, r.yMin);
                uc = new Vector2(r.xMax, r.yMax); ud = new Vector2(r.xMin, r.yMax);
            }
            int i0 = Vertex(p, a, normal, normal, size, ua), i1 = Vertex(p, b, normal, normal, size, ub);
            int i2 = Vertex(p, c, normal, normal, size, uc), i3 = Vertex(p, d, normal, normal, size, ud);
            Triangle(p, i0, i1, i2, normal);
            Triangle(p, i0, i2, i3, normal);
        }

        // ───────────── formas ─────────────

        /// <summary>Caja. 'bevel' biselada (metros): atrapa los brillos en las esquinas, para las piezas que se ven de cerca.</summary>
        public void Box(LabFrame f, Vector3 center, Vector3 size, Material m, float bevel = 0f)
        {
            var p = For(f.W(center), m);
            var scale = LabMaterials.SizeOf(m);
            var ax = new[] { f.x, f.y, f.z };
            var h = size * 0.5f;
            var o = f.W(center);
            for (int a = 0; a < 3; a++)
            {
                int b = (a + 1) % 3, c = (a + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                {
                    var n = ax[a] * s;
                    var mid = o + n * h[a];
                    var u = ax[b] * (h[b] - bevel);
                    var v = ax[c] * (h[c] - bevel);
                    Quad(p, mid - u - v, mid + u - v, mid + u + v, mid - u + v, n, scale, null);
                    if (bevel <= 0f) continue;
                    for (int s2 = -1; s2 <= 1; s2 += 2)   // cada arista, una vez
                    {
                        var n2 = ax[b] * s2;
                        var e1 = o + n * h[a] + n2 * (h[b] - bevel);
                        var e2 = o + n * (h[a] - bevel) + n2 * h[b];
                        Quad(p, e1 - v, e1 + v, e2 + v, e2 - v, (n + n2).normalized, scale, null);
                    }
                }
            }
            if (bevel <= 0f) return;
            for (int k = 0; k < 8; k++)   // esquinas
            {
                Vector3 nx = ax[0] * ((k & 1) * 2 - 1), ny = ax[1] * ((k >> 1 & 1) * 2 - 1), nz = ax[2] * ((k >> 2) * 2 - 1);
                var n = (nx + ny + nz).normalized;
                var i = o + nx * (h.x - bevel) + ny * (h.y - bevel) + nz * (h.z - bevel);
                Triangle(p, Vertex(p, i + nx * bevel, n, n, scale, null), Vertex(p, i + ny * bevel, n, n, scale, null), Vertex(p, i + nz * bevel, n, n, scale, null), n);
            }
        }

        /// <summary>Cilindro o cono de 'a' a 'b'.</summary>
        public void Cone(Vector3 a, Vector3 b, float ra, float rb, Material m, int sides = 12, bool caps = true)
        {
            var axis = (b - a).normalized;
            var t = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var u = Vector3.Cross(axis, t);
            var p = For((a + b) * 0.5f, m);
            var size = LabMaterials.SizeOf(m);
            for (int i = 0; i < sides; i++)
            {
                float q0 = Mathf.PI * 2f * i / sides, q1 = Mathf.PI * 2f * (i + 1) / sides;
                Vector3 n0 = t * Mathf.Cos(q0) + u * Mathf.Sin(q0), n1 = t * Mathf.Cos(q1) + u * Mathf.Sin(q1), face = (n0 + n1).normalized;
                int i0 = Vertex(p, a + n0 * ra, n0, face, size, null), i1 = Vertex(p, a + n1 * ra, n1, face, size, null);
                int i2 = Vertex(p, b + n1 * rb, n1, face, size, null), i3 = Vertex(p, b + n0 * rb, n0, face, size, null);
                Triangle(p, i0, i1, i2, face);
                Triangle(p, i0, i2, i3, face);
                if (!caps) continue;
                Cap(p, a, a + n0 * ra, a + n1 * ra, -axis, size);
                Cap(p, b, b + n0 * rb, b + n1 * rb, axis, size);
            }
        }

        private static void Cap(Part p, Vector3 c, Vector3 a, Vector3 b, Vector3 n, Vector2 size)
        {
            if ((a - c).sqrMagnitude < 1e-6f) return;
            Triangle(p, Vertex(p, c, n, n, size, null), Vertex(p, a, n, n, size, null), Vertex(p, b, n, n, size, null), n);
        }

        public void Cylinder(Vector3 a, Vector3 b, float r, Material m, int sides = 12, bool caps = true) => Cone(a, b, r, r, m, sides, caps);

        /// <summary>Aro de sección cuadrada (tubos de luz, juntas).</summary>
        public void Ring(Vector3 c, Vector3 axis, float radius, float thick, Material m, int sides = 24)
        {
            var t = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var u = Vector3.Cross(axis, t);
            var p = For(c, m);
            var size = LabMaterials.SizeOf(m);
            for (int i = 0; i < sides; i++)
            {
                float q0 = Mathf.PI * 2f * i / sides, q1 = Mathf.PI * 2f * (i + 1) / sides;
                Vector3 d0 = t * Mathf.Cos(q0) + u * Mathf.Sin(q0), d1 = t * Mathf.Cos(q1) + u * Mathf.Sin(q1), n = (d0 + d1).normalized;
                Vector3 up = axis * thick;
                Vector3 i0 = c + d0 * (radius - thick), i1 = c + d1 * (radius - thick), o0 = c + d0 * (radius + thick), o1 = c + d1 * (radius + thick);
                Quad(p, o0 - up, o1 - up, o1 + up, o0 + up, n, size, null);
                Quad(p, i0 - up, i1 - up, i1 + up, i0 + up, -n, size, null);
                Quad(p, i0 + up, i1 + up, o1 + up, o0 + up, axis, size, null);
                Quad(p, i0 - up, i1 - up, o1 - up, o0 - up, -axis, size, null);
            }
        }

        /// <summary>Tubería o cable que pasa por varios puntos.</summary>
        public void Tube(IList<Vector3> pts, float r, Material m, int sides = 6)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var d = (pts[i + 1] - pts[i]).normalized * r * 0.6f;   // solapa los tramos para tapar los codos
                Cylinder(pts[i] - (i > 0 ? d : Vector3.zero), pts[i + 1] + (i + 2 < pts.Count ? d : Vector3.zero), r, m, sides, false);
            }
        }

        /// <summary>Cable colgado entre dos puntos.</summary>
        public void Cable(Vector3 a, Vector3 b, float sag, float r, Material m, int parts = 7)
        {
            var pts = new Vector3[parts + 1];
            for (int i = 0; i <= parts; i++)
            {
                float k = (float)i / parts;
                pts[i] = Vector3.Lerp(a, b, k) + Vector3.down * sag * 4f * k * (1f - k);
            }
            Tube(pts, r, m, 5);
        }

        /// <summary>Pantalla en el plano XY de 'f', mirando a su Z. 'picture' = 0..3.</summary>
        public void Screen(LabFrame f, Vector3 center, float w, float h, int picture, Material m)
        {
            Vector3 c = f.W(center), u = f.x * w * 0.5f, v = f.y * h * 0.5f;
            Quad(c - u - v, c + u - v, c + u + v, c - u + v, f.z, m, new Rect((picture & 1) * 0.5f, (picture >> 1 & 1) * 0.5f, 0.5f, 0.5f));
        }

        // ───────────── resultado ─────────────

        /// <summary>Crea los objetos con las mallas como hijos de 'parent'.</summary>
        public void Build(Transform parent)
        {
            foreach (var kv in _parts)
            {
                var p = kv.Value;
                var mesh = new Mesh { name = kv.Key.mat.name };
                if (p.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(p.v);
                mesh.SetNormals(p.n);
                mesh.SetTangents(p.t);
                mesh.SetUVs(0, p.uv);
                mesh.SetTriangles(p.i, 0);
                mesh.RecalculateBounds();
                var go = new GameObject($"{kv.Key.mat.name}_{kv.Key.x}_{kv.Key.z}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key.mat;
                if (_noShadow.Contains(kv.Key.mat)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            _parts.Clear();
        }
    }
}
