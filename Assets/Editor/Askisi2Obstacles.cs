using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Τα εμπόδια του παιχνιδιού: τρία σετ για κάθε τοπίο (λόφοι, πόλη). Όσα υπάρχουν στο πακέτο του
/// Quaternius τα παίρνουμε από εκεί και αλλάζουμε μόνο χρώματα· τα υπόλοιπα (κώνος, μπάρα έργων, βαρέλι,
/// κορμοί, πάσσαλοι) τα χτίζουμε από απλά σχήματα. Τα δικά μας meshes αποθηκεύονται στο Assets/Game/Meshes,
/// γιατί ένα mesh που υπάρχει μόνο στη μνήμη χάνεται μόλις κλείσει η σκηνή.
///
/// Κάθε εμπόδιο έχει τη βάση του στο y = 0 και είναι λίγο στραμμένο, ώστε η κάμερα που κοιτά από το
/// πλάι να βλέπει και την πάνω και την πλαϊνή όψη, δηλαδή τον όγκο του.
/// </summary>
public static class Askisi2Obstacles
{
    const string NATURE = "Assets/ThirdParty/Quaternius/Nature/";
    const string CUBES = "Assets/ThirdParty/Quaternius/Cubes/";
    const string MECHANICS = "Assets/ThirdParty/Quaternius/Level and Mechanics/";
    const string MESHES = "Assets/Game/Meshes/";
    const string COLORS = "Assets/Game/Materials/Colors/";

    // Τα σετ με τη σειρά που αλλάζουν στο μενού παύσης. Το πρώτο είναι η προεπιλογή.
    public static readonly string[] SET_TITLES = { "Της πίστας", "Παγίδες", "Τύπου Mario" };

    public static readonly string[][] HILLS =
    {
        new[] { "Rocks", "Logs", "Stakes", "Crates" },
        new[] { "SpikyBall", "Saw", "SpikyPole", "Spikes" },
        new[] { "Pipe", "SpikyCube", "Cannon", "SpikyBall" },
    };

    public static readonly string[][] CITY =
    {
        new[] { "Cone", "Barrier", "Barrel", "Crates" },
        new[] { "Saw", "RedSpikyBall", "Bomb", "Cannon" },
        new[] { "GoldPipe", "Bomb", "SpikyCube", "Cannon" },
    };

    // Φωτεινότητα των χρωμάτων. Τα φώτα της σκηνής μαζί ξεπερνούν το 1, οπότε με 1 τα ανοιχτά χρώματα
    // (μέταλλο, λευκές ρίγες) θα «καίγονταν» και θα χανόταν ο όγκος. Στα σκούρα φόντα είναι πιο ψηλή.
    static float brightness;
    static string leaves;

    public static GameObject Create(string name, float colorBrightness, string leavesColor)
    {
        brightness = colorBrightness;
        leaves = leavesColor;
        switch (name)
        {
            case "Rocks": return Rocks();
            case "Logs": return Fit(Logs(), 1.15f, 1.4f, 29f, 11f);
            case "Stakes": return Fit(Stakes(), 1.2f, 1.5f, 17f, 6f);
            case "Crates": return Crates();
            case "Cone": return Fit(Cone(), 1.2f, 1.1f, 34f, 13f);
            case "Barrier": return Fit(Barrier(), 1.2f, 1.7f, 20f, 7f);
            case "Barrel": return Fit(Barrel(), 1.2f, 1.1f, 23f, 13f);
            case "Saw": return Saw();
            case "Spikes": return SpikePlate();
            case "SpikyBall": return SpikyBall("2B3350", "E9EEF7");
            case "RedSpikyBall": return SpikyBall("D7263D", "FFE08A");
            case "SpikyPole":
                return Model(MECHANICS + "Hazard_Cylinder.fbx", 1.3f, 1.1f, 11f, 11f,
                             ("Black", "C8323A"), ("DarkMetal", "F1F4FA"), ("Metal", "F1F4FA"));
            case "SpikyCube": return SpikyCube();
            case "Bomb":
                return Model(MECHANICS + "Bomb.fbx", 1.2f, 1.1f, -20f, 6f,
                             ("Black", "323A5C"), ("DarkMetal", "FFC23A"), ("White", "FFFFFF"));
            case "Cannon":
                return Model(MECHANICS + "Cannon.fbx", 1.2f, 1.35f, 202f, 6f, ("Wood", "8A4F24"),
                             ("Wood_Light", "E0A04E"), ("DarkMetal", "FFC23A"), ("Metal", "46527A"), ("White", "FFF1C9"));
            case "Pipe":
                return Model(MECHANICS + "Pipe_End.fbx", 1.05f, 1.05f, 0f, 11f, ("Pipe", "1FA63A"), ("Pipe_Light", "5EDB57"));
            case "GoldPipe":
                return Model(MECHANICS + "Pipe_End.fbx", 1.05f, 1.05f, 0f, 11f, ("Pipe", "E08A12"), ("Pipe_Light", "FFC54A"));
        }
        Debug.LogError("Άγνωστο εμπόδιο " + name);
        return new GameObject(name);
    }

    // Σετ «Της πίστας»

    static GameObject Rocks()
    {
        return Group(
            Place(Model(NATURE + "Rock_2.fbx", 1.05f, 1.2f, 29f, 0f, ("*", "8E99AE")), -0.2f, 0f, 0f),
            Place(Model(NATURE + "Rock_1.fbx", 0.55f, 0.9f, -23f, 0f, ("*", "B4BECF")), 0.45f, 0f, -0.6f),
            Place(Model(NATURE + "Grass_1.fbx", 0.35f, 0.5f, 0f, 0f, ("*", leaves)), -0.62f, 0f, -0.8f));
    }

    // Τρεις κορμοί, ο ένας πάνω στους άλλους δύο.
    static GameObject Logs()
    {
        return Group(Log(-0.31f, 0.3f), Log(0.31f, 0.3f), Log(0f, 0.83f));
    }

    // Τα δαχτυλίδια του ξύλου: κύλινδροι ο ένας μέσα στον άλλο, ο κάθε επόμενος λίγο πιο μακρύς.
    static GameObject Log(float x, float y)
    {
        return Group(
            Place(Cylinder(0.3f, 1.5f, "8A5530", 14), x, y, 0f, 90f),
            Place(Cylinder(0.25f, 1.52f, "F0C48A", 14), x, y, 0f, 90f),
            Place(Cylinder(0.15f, 1.54f, "C98F55", 14), x, y, 0f, 90f),
            Place(Cylinder(0.09f, 1.56f, "F0C48A", 14), x, y, 0f, 90f));
    }

    static GameObject Stakes()
    {
        GameObject all = Group();
        foreach (var (x, height, tilt) in new[] { (-0.6f, 1f, 6f), (-0.2f, 1.2f, -3f), (0.2f, 1.12f, 3f), (0.6f, 0.95f, -6f) })
        {
            GameObject stake = Group(
                Place(Cylinder(0.17f, height - 0.35f, "9A5E31", 10), 0f, (height - 0.35f) / 2f, 0f),
                Place(Frustum(0.17f, 0f, 0.4f, "F2CB92", 10), 0f, height - 0.15f, 0f));
            Place(stake, x, 0f, 0f, 0f, tilt).transform.SetParent(all.transform, false);
        }
        Place(Cylinder(0.06f, 1.6f, "D9B36C", 10), 0f, 0.42f, -0.18f, 0f, 90f).transform.SetParent(all.transform, false);
        return all;
    }

    static GameObject Crates()
    {
        return Fit(Group(
            Place(Crate(0.72f, 0.9f, 26f), -0.42f, 0f, 0f),
            Place(Crate(0.72f, 0.9f, 6f), 0.45f, 0f, 0f),
            Place(Crate(0.6f, 0.8f, -20f), 0f, 0.62f, 0.3f)), 1.2f, 1.5f);
    }

    static GameObject Crate(float height, float width, float yaw)
    {
        return Model(CUBES + "Cube_Crate.fbx", height, width, yaw, 10f, ("Wood", "A8602A"), ("Wood_Light", "F0B264"));
    }

    // Κώνος: πέντε κομμάτια, εναλλάξ πορτοκαλί και λευκό, πάνω σε τετράγωνη βάση.
    static GameObject Cone()
    {
        GameObject all = Group(Place(Box(1.1f, 0.12f, 1.1f, "E2530A"), 0f, 0.06f, 0f));
        float[] heights = { 0f, 0.38f, 0.62f, 0.86f, 1.06f, 1.3f };
        for (int i = 0; i < 5; i++)
        {
            float from = heights[i], to = heights[i + 1];
            GameObject ring = Frustum(0.4f - 0.238f * from, 0.4f - 0.238f * to, to - from, i % 2 == 0 ? "FF6A13" : "FFFFFF", 28);
            Place(ring, 0f, 0.12f + (from + to) / 2f, 0f).transform.SetParent(all.transform, false);
        }
        return all;
    }

    // Μπάρα έργων: δύο ριγέ σανίδες, δύο πόδια και δύο αναμμένες λάμπες.
    static GameObject Barrier()
    {
        GameObject all = Group();
        foreach (float y in new[] { 1f, 0.55f })
            for (int i = 0; i < 6; i++)
                Place(Box(0.3f, 0.3f, 0.12f, i % 2 == 0 ? "E3262E" : "FFFFFF"), -0.75f + i * 0.3f, y, 0f).transform.SetParent(all.transform, false);

        foreach (float x in new[] { -0.6f, 0.6f })
        {
            Place(Box(0.1f, 1.25f, 0.1f, "5B6478"), x, 0.62f, 0.02f).transform.SetParent(all.transform, false);
            Place(Box(0.14f, 0.1f, 0.8f, "5B6478"), x, 0.05f, 0f).transform.SetParent(all.transform, false);
            GameObject lamp = Cylinder(0.11f, 0.16f, "FFB81A", 28, 0.3f);
            Place(lamp, x, 1.31f, 0f).transform.SetParent(all.transform, false);
        }
        return all;
    }

    static GameObject Barrel()
    {
        GameObject all = Group(Place(Cylinder(0.42f, 1.2f, "2F7DE1", 28), 0f, 0.6f, 0f));
        foreach (float y in new[] { 0.05f, 0.42f, 0.8f, 1.17f })
            Place(Cylinder(0.46f, 0.07f, "F4F6FA", 28), 0f, y, 0f).transform.SetParent(all.transform, false);
        return all;
    }

    // Σετ «Παγίδες» και «Τύπου Mario»

    // Πριόνι που βγαίνει από μια σχισμή: κρατάμε μόνο το πάνω μέρος του δίσκου, ώστε τίποτα να μη
    // φαίνεται κάτω από το έδαφος.
    static GameObject Saw()
    {
        GameObject disc = Place(Model(MECHANICS + "Hazard_Saw.fbx", 1.75f, 1.75f, 17f, 0f, ("*", "DCE4F0")), 0f, -0.72f, 0f);
        GameObject all = Group(
            CutBelow(disc, 0.18f, "SawTop"),
            Place(Cylinder(0.2f, 0.16f, "E3262E", 28), 0f, 0.3f, -0.12f, 90f),
            Place(Box(1.5f, 0.2f, 0.5f, "4A3A34"), 0f, 0.1f, -0.25f));
        for (int i = 0; i < 5; i++)    // κίτρινες ρίγες, λίγο πιο μπροστά από τη βάση
            Place(Box(0.14f, 0.2f, 0.02f, "FFC23A"), -0.6f + i * 0.3f, 0.1f, -0.51f).transform.SetParent(all.transform, false);
        return all;
    }

    static GameObject SpikePlate()
    {
        GameObject all = Group(Place(Box(1.45f, 0.16f, 0.5f, "7A4A2C"), 0f, 0.08f, -0.1f));
        foreach (var (x, height, yaw) in new[] { (-0.42f, 0.8f, -72f), (0f, 1.1f, 0f), (0.42f, 0.8f, 72f) })
            Place(Model(MECHANICS + "Spikes.fbx", height, 0.6f, yaw, 7f, ("*", "E3E9F3")), x, 0f, 0f).transform.SetParent(all.transform, false);
        return all;
    }

    static GameObject SpikyBall(string body, string spikes)
    {
        return Model(MECHANICS + "SpikyBall.fbx", 1.05f, 1.1f, 23f, 17f, ("Black", body), ("DarkMetal", spikes), ("Metal", spikes));
    }

    // Ο κύβος έχει καρφί και από κάτω· το κόβουμε, ώστε να κάθεται στο έδαφος και όχι στη μύτη.
    static GameObject SpikyCube()
    {
        GameObject cube = Model(CUBES + "Cube_Spikes.fbx", 1.25f, 1.25f, 26f, 17f,
                                ("Metal", "F6F1DE"), ("Red", "E3262E"), ("Red_Dark", "8E1420"));
        return Fit(CutBelow(cube, 0.16f, "SpikyCubeTop"), 1.1f, 1.2f);
    }

    // Βοηθητικά για τη σύνθεση

    static GameObject Group(params GameObject[] parts)
    {
        var group = new GameObject("Model");
        foreach (GameObject part in parts) part.transform.SetParent(group.transform, false);
        return group;
    }

    static GameObject Place(GameObject part, float x, float y, float z, float turnX = 0f, float turnZ = 0f)
    {
        part.transform.localPosition += new Vector3(x, y, z);
        part.transform.localRotation = Quaternion.Euler(turnX, 0f, turnZ);
        return part;
    }

    /// <summary>
    /// Στρίβει το αντικείμενο (yaw γύρω από τον κατακόρυφο άξονα, pitch προς την κάμερα ώστε να φαίνεται η
    /// πάνω όψη), το κλιμακώνει να χωρά σε height x width και βάζει τη βάση του στο y = 0.
    /// </summary>
    static GameObject Fit(GameObject obj, float height, float width, float yaw = 0f, float pitch = 0f)
    {
        GameObject outer = Group(obj);
        Transform t = obj.transform;
        t.localRotation = Quaternion.Euler(-pitch, 0f, 0f) * Quaternion.Euler(0f, -yaw, 0f) * t.localRotation;

        Vector3 size = VertexBounds(outer).size;
        t.localScale *= Mathf.Min(height / size.y, width / size.x);

        Bounds b = VertexBounds(outer);
        t.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        return outer;
    }

    /// <summary>Μοντέλο του πακέτου με δικά μας χρώματα ανά υλικό ("*" = όλα τα υπόλοιπα υλικά).</summary>
    static GameObject Model(string path, float height, float width, float yaw, float pitch, params (string material, string hex)[] colors)
    {
        var asset = Askisi2Builder.Load<GameObject>(path);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        // Κρατάμε την περιστροφή του ίδιου του FBX. Οι 180° το γυρίζουν να κοιτά προς την κάμερα.
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * asset.transform.localRotation;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string hex = "888888";
                foreach (var (material, color) in colors)
                    if (material == materials[i].name || material == "*") { hex = color; break; }
                materials[i] = ColorMaterial(hex);
            }
            renderer.sharedMaterials = materials;
        }
        return Fit(model, height, width, yaw, pitch);
    }

    // Ένα υλικό για κάθε χρώμα, κοινό για όσα εμπόδια το χρησιμοποιούν.
    static Material ColorMaterial(string hex, float glow = 0.04f)
    {
        Color color = Askisi2Art.Hex(hex) * brightness;
        color.a = 1f;
        Directory.CreateDirectory(COLORS);
        return Askisi2Builder.SaveMaterial(Askisi2Builder.StandardMaterial(color, glow),
                                           COLORS + ColorUtility.ToHtmlStringRGB(color) + ".mat");
    }

    // Απλά σχήματα

    static GameObject Box(float x, float y, float z, string hex)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(box.GetComponent<BoxCollider>());
        return Part(box, new Vector3(x, y, z), ColorMaterial(hex));
    }

    static GameObject Cylinder(float radius, float height, string hex, int sides, float glow = 0.04f)
    {
        return Frustum(radius, radius, height, hex, sides, glow);
    }

    /// <summary>Κόλουρος κώνος (με ίσες ακτίνες γίνεται κύλινδρος, με topRadius = 0 μύτη).</summary>
    static GameObject Frustum(float bottomRadius, float topRadius, float height, string hex, int sides, float glow = 0.04f)
    {
        var part = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
        part.GetComponent<MeshFilter>().sharedMesh = FrustumMesh(topRadius / bottomRadius, sides);
        return Part(part, new Vector3(bottomRadius, height, bottomRadius), ColorMaterial(hex, glow));
    }

    // Το σχήμα μπαίνει μέσα σε ένα κενό αντικείμενο, ώστε η κλίμακά του να μην επηρεάζει την τοποθέτηση.
    static GameObject Part(GameObject shape, Vector3 scale, Material material)
    {
        shape.transform.localScale = scale;
        shape.GetComponent<Renderer>().sharedMaterial = material;
        GameObject group = Group(shape);
        group.name = "Part";
        return group;
    }

    /// <summary>Mesh με ακτίνα βάσης 1, ακτίνα κορυφής ratio και ύψος 1, με κέντρο στο (0,0,0).</summary>
    static Mesh FrustumMesh(float ratio, int sides)
    {
        int percent = Mathf.RoundToInt(ratio * 100f);
        string path = MESHES + "Frustum_" + percent + "_" + sides + ".asset";
        ratio = percent / 100f;

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();

        // Πλαϊνή επιφάνεια: ένα ζευγάρι κορυφών (κάτω, πάνω) για κάθε γωνία.
        for (int i = 0; i <= sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            vertices.Add(direction + Vector3.down * 0.5f);
            vertices.Add(direction * ratio + Vector3.up * 0.5f);
            Vector3 normal = (direction + Vector3.up * (1f - ratio)).normalized;
            normals.Add(normal);
            normals.Add(normal);
            if (i == sides) break;
            int v = i * 2;
            triangles.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
        }

        // Καπάκια: τρίγωνα από το κέντρο προς την περίμετρο.
        foreach (float side in new[] { -1f, 1f })
        {
            float radius = side < 0f ? 1f : ratio;
            if (radius <= 0f) continue;
            int center = vertices.Count;
            vertices.Add(Vector3.up * side * 0.5f);
            normals.Add(Vector3.up * side);
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, side * 0.5f, Mathf.Sin(angle) * radius));
                normals.Add(Vector3.up * side);
                if (i == sides) break;
                int a = center + 1 + i, b = a + 1;
                triangles.AddRange(side < 0f ? new[] { center, a, b } : new[] { center, b, a });
            }
        }

        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return SaveMesh(mesh, path);
    }

    /// <summary>
    /// Κόβει το αντικείμενο με ένα οριζόντιο επίπεδο και κρατά ό,τι είναι πάνω από το height. Κάθε τρίγωνο
    /// που το διασχίζει το επίπεδο γίνεται ένα μικρότερο πολύγωνο, με νέες κορυφές πάνω στην τομή.
    /// </summary>
    static GameObject CutBelow(GameObject obj, float height, string meshName)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var materials = new List<Material>();
        var submeshes = new List<List<int>>();

        foreach (MeshFilter filter in obj.GetComponentsInChildren<MeshFilter>())
        {
            Mesh source = filter.sharedMesh;
            Matrix4x4 matrix = filter.transform.localToWorldMatrix;
            Matrix4x4 normalMatrix = matrix.inverse.transpose;
            Vector3[] v = source.vertices, n = source.normals;
            Material[] sourceMaterials = filter.GetComponent<Renderer>().sharedMaterials;

            for (int s = 0; s < source.subMeshCount; s++)
            {
                var output = new List<int>();
                int[] t = source.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    int first = vertices.Count;
                    for (int k = 0; k < 3; k++)
                    {
                        int a = t[i + k], b = t[i + (k + 1) % 3];
                        Vector3 pa = matrix.MultiplyPoint3x4(v[a]), pb = matrix.MultiplyPoint3x4(v[b]);
                        Vector3 na = normalMatrix.MultiplyVector(n[a]).normalized, nb = normalMatrix.MultiplyVector(n[b]).normalized;
                        if (pa.y >= height)
                        {
                            vertices.Add(pa);
                            normals.Add(na);
                        }
                        if (pa.y >= height != pb.y >= height)    // η πλευρά περνά από το επίπεδο
                        {
                            float at = (height - pa.y) / (pb.y - pa.y);
                            vertices.Add(Vector3.Lerp(pa, pb, at));
                            normals.Add(Vector3.Lerp(na, nb, at).normalized);
                        }
                    }
                    for (int k = first + 2; k < vertices.Count; k++)
                        output.AddRange(new[] { first, k - 1, k });
                }
                submeshes.Add(output);
                materials.Add(sourceMaterials[s]);
            }
        }

        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.subMeshCount = submeshes.Count;
        for (int s = 0; s < submeshes.Count; s++) mesh.SetTriangles(submeshes[s], s);
        mesh.RecalculateBounds();

        Object.DestroyImmediate(obj);
        var cut = new GameObject(meshName, typeof(MeshFilter), typeof(MeshRenderer));
        cut.GetComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, MESHES + meshName + ".asset");
        cut.GetComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
        return cut;
    }

    static Mesh SaveMesh(Mesh mesh, string path)
    {
        Directory.CreateDirectory(MESHES);
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        mesh.name = existing.name;
        EditorUtility.CopySerialized(mesh, existing);
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    // Μετρήσεις πάνω στις πραγματικές κορυφές (το renderer.bounds μεγαλώνει όταν το μοντέλο είναι στραμμένο)

    public static Bounds VertexBounds(GameObject obj)
    {
        List<Vector3> points = SurfacePoints(obj, 1);
        var bounds = new Bounds(points[0], Vector3.zero);
        foreach (Vector3 p in points) bounds.Encapsulate(p);
        return bounds;
    }

    /// <summary>Σημεία πάνω στις ακμές όλων των τριγώνων· perEdge ίσα βήματα σε κάθε ακμή.</summary>
    static List<Vector3> SurfacePoints(GameObject obj, int perEdge)
    {
        var points = new List<Vector3>();
        foreach (MeshFilter filter in obj.GetComponentsInChildren<MeshFilter>())
        {
            Matrix4x4 matrix = filter.transform.localToWorldMatrix;
            Vector3[] v = filter.sharedMesh.vertices;
            int[] t = filter.sharedMesh.triangles;
            for (int i = 0; i < t.Length; i++)
            {
                int next = i % 3 == 2 ? i - 2 : i + 1;
                Vector3 a = matrix.MultiplyPoint3x4(v[t[i]]), b = matrix.MultiplyPoint3x4(v[t[next]]);
                for (int k = 0; k < perEdge; k++) points.Add(Vector3.Lerp(a, b, k / (float)perEdge));
            }
        }
        return points;
    }

    /// <summary>
    /// Colliders που ακολουθούν το σχήμα: χωρίζουμε το ύψος σε τρεις ζώνες και βάζουμε σε κάθε μία ένα κουτί
    /// όσο φαρδύ είναι εκεί το μοντέλο, λίγο μικρότερο. Με ένα μόνο κουτί ο κώνος ή οι κορμοί θα «σκότωναν»
    /// και στον άδειο χώρο δίπλα στην κορυφή τους. Επιστρέφει το πλάτος του εμποδίου.
    /// </summary>
    public static float AddColliders(GameObject root, GameObject model)
    {
        const int BANDS = 3;
        const float FLAT_BASE = 0.2f;
        Bounds b = VertexBounds(model);
        float bandHeight = b.max.y / BANDS;
        var left = new float[BANDS];
        var right = new float[BANDS];
        for (int i = 0; i < BANDS; i++) { left[i] = float.MaxValue; right[i] = float.MinValue; }

        foreach (Vector3 p in SurfacePoints(model, 8))
        {
            if (p.y < FLAT_BASE) continue;    // μια χαμηλή βάση, όπως του κώνου, δεν χτυπά τον παίκτη
            int band = Mathf.Clamp(Mathf.FloorToInt(p.y / bandHeight), 0, BANDS - 1);
            left[band] = Mathf.Min(left[band], p.x);
            right[band] = Mathf.Max(right[band], p.x);
        }

        for (int i = 0; i < BANDS; i++)
        {
            if (right[i] <= left[i]) continue;
            float height = i == BANDS - 1 ? bandHeight * 0.75f : bandHeight;    // η κορυφή λίγο πιο χαμηλά
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3((left[i] + right[i]) / 2f, i * bandHeight + height / 2f, 0f);
            box.size = new Vector3((right[i] - left[i]) * 0.85f, height, 1f);
        }
        return b.size.x;
    }
}
