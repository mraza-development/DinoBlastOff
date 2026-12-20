using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Editor tool: makes the simple shapes of the game in code, so they all share one rounded style.
public static class MeshTools
{
    const string Folder = AssetBuilder.Root + "/Art/Generated/";

    public static Mesh Save(string name, Mesh source)
    {
        string path = Folder + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        source.name = name;
        if (old == null)
        {
            AssetDatabase.CreateAsset(source, path);
            return source;
        }
        EditorUtility.CopySerialized(source, old);   // keeps every reference to the mesh alive
        AssetDatabase.SaveAssetIfDirty(old);
        return old;
    }

    static Mesh Make(string name, List<Vector3> verts, List<int> tris)
    {
        var mesh = new Mesh { vertices = verts.ToArray(), triangles = tris.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return Save(name, mesh);
    }

    // Copy of a mesh where all corners in the same place share one normal. Gives round shading and clean outlines.
    public static Mesh Smooth(string name, Mesh source)
    {
        var mesh = Object.Instantiate(source);
        var verts = mesh.vertices;
        var sums = new Dictionary<Vector3Int, Vector3>();
        float grid = 4000f / Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
        Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt(v * grid);
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var t = mesh.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(verts[t[i + 1]] - verts[t[i]], verts[t[i + 2]] - verts[t[i]]);
                for (int k = 0; k < 3; k++)
                {
                    var key = Key(verts[t[i + k]]);
                    sums.TryGetValue(key, out var n);
                    sums[key] = n + face;
                }
            }
        }
        var normals = mesh.normals;
        for (int i = 0; i < verts.Length; i++)
            if (sums.TryGetValue(Key(verts[i]), out var n) && n.sqrMagnitude > 0f) normals[i] = n.normalized;
        mesh.normals = normals;
        return Save(name, mesh);
    }

    // Spins a profile of (x, radius) points around the X axis: rockets, cones, barrels, balloons.
    public static Mesh Lathe(string name, params Vector2[] profile)
    {
        const int Sides = 18;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        foreach (var p in profile)
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                verts.Add(new Vector3(p.x, Mathf.Cos(a) * p.y, Mathf.Sin(a) * p.y));
            }
        for (int r = 0; r < profile.Length - 1; r++)
            for (int i = 0; i < Sides; i++)
            {
                int a = r * Sides + i, b = r * Sides + (i + 1) % Sides;
                tris.AddRange(new[] { a, b, a + Sides, b, b + Sides, a + Sides });
            }
        return Make(name, verts, tris);
    }

    public static Mesh Torus(string name, float radius, float tube)
    {
        const int Big = 30, Small = 10;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < Big; i++)
            for (int j = 0; j < Small; j++)
            {
                float a = i * Mathf.PI * 2f / Big, b = j * Mathf.PI * 2f / Small, r = radius + Mathf.Cos(b) * tube;
                verts.Add(new Vector3(Mathf.Sin(b) * tube, Mathf.Cos(a) * r, Mathf.Sin(a) * r));   // the hole faces along X
                int next = (i + 1) % Big * Small, jn = (j + 1) % Small;
                tris.AddRange(new[] { i * Small + j, next + j, i * Small + jn, next + j, next + jn, i * Small + jn });
            }
        return Make(name, verts, tris);
    }

    // Rolling hills. The shape repeats every "repeat" metres, so the strip can slide forever.
    public static Mesh Hills(string name, float repeat, float height, float depth, int waves, int seed)
    {
        const int Rows = 7, PerRepeat = 48, Repeats = 6;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        int columns = PerRepeat * Repeats;
        for (int x = 0; x <= columns; x++)
        {
            float a = x * Mathf.PI * 2f / PerRepeat;
            float h = height * (0.55f + 0.28f * Mathf.Sin(a * waves + seed) + 0.17f * Mathf.Sin(a * (waves * 2 + 1) + seed * 2));
            for (int r = 0; r < Rows; r++)
            {
                float t = r / (Rows - 1f) * Mathf.PI * 0.62f;
                verts.Add(new Vector3((x / (float)PerRepeat - Repeats / 2) * repeat, Mathf.Sin(t) * h - 0.5f, (1f - Mathf.Cos(t)) * depth));
            }
        }
        for (int x = 0; x < columns; x++)
            for (int r = 0; r < Rows - 1; r++)
            {
                int a = x * Rows + r, b = a + Rows;
                tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
        return Make(name, verts, tris);
    }

    // A patch with many tufts of grass in one mesh, so it costs only one draw call.
    public static Mesh Grass(string name, int tufts, Vector2 area)
    {
        Random.InitState(5);
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < tufts; i++)
        {
            var at = new Vector3(Random.Range(-area.x, area.x), 0f, Random.Range(-area.y, area.y));
            for (int b = 0; b < 6; b++)
            {
                float lean = (b - 2.5f) * 0.13f, tall = Random.Range(0.35f, 0.75f);
                int n = verts.Count;
                var foot = at + new Vector3(lean * 0.7f, 0f, Random.Range(-0.12f, 0.12f));
                verts.Add(foot + Vector3.left * 0.06f);
                verts.Add(foot + Vector3.right * 0.06f);
                verts.Add(foot + new Vector3(lean * 1.8f, tall, 0f));
                for (int k = 0; k < 3; k++) normals.Add(Vector3.up);   // lit like the ground, so it blends in
                tris.AddRange(new[] { n, n + 2, n + 1 });
            }
        }
        var mesh = new Mesh { vertices = verts.ToArray(), normals = normals.ToArray(), triangles = tris.ToArray() };
        mesh.RecalculateBounds();
        return Save(name, mesh);
    }

    // A bat-like wing in the XZ plane, pointing along Z. Two sides, so it is visible from above and below.
    public static Mesh Wing(string name, float length, float side)
    {
        var points = new[]
        {
            new Vector3(0.55f, 0f, 0f), new Vector3(0.75f, 0.25f, 0.45f), new Vector3(0.1f, 0.3f, 1f), new Vector3(-0.5f, 0.1f, 0.72f),
            new Vector3(-0.35f, 0.14f, 0.5f), new Vector3(-0.75f, 0f, 0.32f), new Vector3(-0.5f, 0f, 0f)
        };
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int face = 0; face < 2; face++)
        {
            int n = verts.Count;
            verts.Add(new Vector3(0.1f, 0.12f, 0.3f * length * side));
            foreach (var p in points) verts.Add(new Vector3(p.x, p.y, p.z * length * side));
            for (int i = 1; i <= points.Length; i++)
            {
                int next = i % points.Length + 1;
                tris.AddRange(face == 0 ? new[] { n, n + i, n + next } : new[] { n, n + next, n + i });
            }
        }
        return Make(name, verts, tris);
    }

    public static GameObject Object3D(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 angles, Vector3 scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(angles);
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }
}
