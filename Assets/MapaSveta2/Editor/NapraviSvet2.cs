using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Meni: Mapa > Napravi svet 2
public static class NapraviSvet2
{
    const string Koren = "Assets/MapaSveta2";
    const string Podaci = Koren + "/Podaci/";
    const string Izlaz = Koren + "/Generisano";
    const string Scena = Koren + "/Svet2.unity";
    static readonly string[] Slojevi = { "trava", "suma", "kamen", "sneg", "pesak", "polje", "put", "vulkan" };

    [Serializable] class Tacka { public float x = 0, y = 0, z = 0; }
    [Serializable] class Traka { public string naziv = "", vrsta = ""; public float pola = 0; public Tacka[] tacke = null; }
    [Serializable] class Mesto { public string naziv = ""; public float x = 0, y = 0, z = 0, rx = 0, rz = 0; }
    [Serializable] class Posebno { public string vrsta = ""; public float x = 0, y = 0, z = 0, a = 0, b = 0, c = 0; }
    [Serializable] class Jezero { public float x = 0, y = 0, z = 0, rx = 0, rz = 0; }
    [Serializable] class Mapa
    {
        public float sirina = 0, duzina = 0, visina = 0, more = 0;
        public Jezero jezero = null; public Traka[] trake = null; public Mesto[] lokacije = null; public Posebno[] posebno = null;
    }

    [MenuItem("Mapa/Napravi svet 2")]
    static void Napravi()
    {
        if (File.Exists(Scena) && !EditorUtility.DisplayDialog("Napravi svet 2",
            "Scena Svet2 već postoji. Ako nastaviš, pravi se ispočetka i tvoje izmene u njoj nestaju.", "Napravi ponovo", "Otkaži")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Izgradi();
    }

    public static void Izgradi()
    {
        try
        {
            EditorUtility.DisplayProgressBar("Mapa", "Priprema", 0.05f);
            var scena = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Izlaz);
            AssetDatabase.CreateFolder(Koren, "Generisano");

            var m = JsonUtility.FromJson<Mapa>(File.ReadAllText(Podaci + "mapa.json"));
            var koren = new GameObject("Svet2").transform;

            EditorUtility.DisplayProgressBar("Mapa", "Teren", 0.2f);
            var td = NapraviTeren(m, koren);
            EditorUtility.DisplayProgressBar("Mapa", "Drveće", 0.6f);
            PosadiDrvece(td);
            EditorUtility.DisplayProgressBar("Mapa", "Voda i lokacije", 0.8f);
            NapraviVodu(m, koren);
            NapraviLokacije(m, koren);
            NapraviPosebno(m, koren);
            PostaviKameru(m);

            EditorUtility.SetDirty(td);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scena, Scena);
            Debug.Log("Mapa je napravljena: " + Scena);
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static TerrainData NapraviTeren(Mapa m, Transform koren)
    {
        var td = new TerrainData();
        td.heightmapResolution = 2049;
        td.alphamapResolution = 2048;
        td.baseMapResolution = 1024;
        td.size = new Vector3(m.sirina, m.visina, m.duzina);
        AssetDatabase.CreateAsset(td, Izlaz + "/Teren.asset");

        int n = 2049;
        byte[] b = File.ReadAllBytes(Podaci + "visine.bytes");
        var h = new float[n, n];
        for (int z = 0, i = 0; z < n; z++)
            for (int x = 0; x < n; x++, i += 2)
                h[z, x] = (b[i] | (b[i + 1] << 8)) / 65535f;
        td.SetHeights(0, 0, h);

        var slojevi = new TerrainLayer[Slojevi.Length];
        for (int i = 0; i < slojevi.Length; i++)
        {
            var s = new TerrainLayer();
            s.diffuseTexture = Tekstura(Slojevi[i]);
            s.tileSize = new Vector2(24f, 24f);
            s.metallic = 0f;
            s.smoothness = 0f;
            AssetDatabase.CreateAsset(s, Izlaz + "/Sloj_" + Slojevi[i] + ".terrainlayer");
            slojevi[i] = s;
        }
        td.terrainLayers = slojevi;

        int a = 2048, k = Slojevi.Length;
        b = File.ReadAllBytes(Podaci + "slojevi.bytes");
        var mapa = new float[a, a, k];
        for (int z = 0, i = 0; z < a; z++)
            for (int x = 0; x < a; x++, i += k)
            {
                float zbir = 0f;
                for (int l = 0; l < k; l++) zbir += b[i + l];
                for (int l = 0; l < k; l++) mapa[z, x, l] = b[i + l] / zbir;
            }
        td.SetAlphamaps(0, 0, mapa);

        var go = Terrain.CreateTerrainGameObject(td);
        go.name = "Teren";
        go.transform.SetParent(koren, false);
        var t = go.GetComponent<Terrain>();
        var rp = GraphicsSettings.currentRenderPipeline;
        if (rp != null && rp.defaultTerrainMaterial != null) t.materialTemplate = rp.defaultTerrainMaterial;
        t.drawInstanced = true;
        t.treeDistance = 2000f;
        t.treeBillboardDistance = 2000f;
        t.basemapDistance = 2000f;
        return td;
    }

    // Slika se čita direktno iz fajla, pa ne zavisi od podešavanja uvoza.
    static Texture2D Tekstura(string ime)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        ImageConversion.LoadImage(t, File.ReadAllBytes(Koren + "/Teksture/" + ime + ".png"));
        t.wrapMode = TextureWrapMode.Repeat;
        t.anisoLevel = 4;
        AssetDatabase.CreateAsset(t, Izlaz + "/Tekstura_" + ime + ".asset");
        return t;
    }

    static Material Materijal(string naziv, Color boja, float sjaj)
    {
        var rp = GraphicsSettings.currentRenderPipeline;
        var mat = rp != null && rp.defaultMaterial != null ? new Material(rp.defaultMaterial) : new Material(Shader.Find("Standard"));
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", boja);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", boja);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", sjaj);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", sjaj);
        mat.enableInstancing = true;
        AssetDatabase.CreateAsset(mat, Izlaz + "/" + naziv + ".mat");
        return mat;
    }

    // ---------- drveće ----------
    static void PosadiDrvece(TerrainData td)
    {
        var stablo = Materijal("Stablo", new Color(0.36f, 0.25f, 0.16f), 0f);
        var bor = NapraviDrvo("Bor", stablo, Materijal("KrosnjaBor", new Color(0.17f, 0.36f, 0.20f), 0f),
            new[] { new Vector2(2.9f, 2f), new Vector2(1.3f, 5f), new Vector2(2.2f, 5f), new Vector2(0.9f, 7.6f), new Vector2(1.5f, 7.6f), new Vector2(0f, 11f) });
        var hrast = NapraviDrvo("Hrast", stablo, Materijal("KrosnjaHrast", new Color(0.27f, 0.45f, 0.18f), 0f),
            new[] { new Vector2(0f, 2.6f), new Vector2(2.5f, 3.4f), new Vector2(3.3f, 5.4f), new Vector2(2.4f, 7.6f), new Vector2(0f, 8.8f) });
        td.treePrototypes = new[] { new TreePrototype { prefab = bor }, new TreePrototype { prefab = hrast } };
        td.RefreshPrototypes();

        byte[] b = File.ReadAllBytes(Podaci + "drvece.bytes");
        var lista = new TreeInstance[b.Length / 16];
        for (int i = 0; i < lista.Length; i++)
        {
            float vel = BitConverter.ToSingle(b, i * 16 + 8);
            lista[i] = new TreeInstance
            {
                position = new Vector3(BitConverter.ToSingle(b, i * 16), 0f, BitConverter.ToSingle(b, i * 16 + 4)),
                heightScale = vel,
                widthScale = vel,
                rotation = i * 2.4f % 6.28f,
                color = Color.white,
                lightmapColor = Color.white,
                prototypeIndex = (int)BitConverter.ToSingle(b, i * 16 + 12)
            };
        }
        td.SetTreeInstances(lista, true);
    }

    static GameObject NapraviDrvo(string naziv, Material stablo, Material krosnja, Vector2[] profil)
    {
        var v = new List<Vector3>();
        var t0 = new List<int>();
        var t1 = new List<int>();
        Rotiraj(new[] { new Vector2(0.45f, -0.6f), new Vector2(0.3f, 3.2f) }, 5, v, t0);
        Rotiraj(profil, 7, v, t1);
        var mesh = new Mesh { name = naziv };
        mesh.SetVertices(v);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(t0, 0);
        mesh.SetTriangles(t1, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Izlaz + "/" + naziv + "_mesh.asset");

        var go = new GameObject(naziv);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { stablo, krosnja };
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Izlaz + "/" + naziv + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    // Profil (poluprečnik, visina) od dna ka vrhu, okrenut oko ose; temena se ne dele zbog ravnih strana.
    static void Rotiraj(Vector2[] p, int strana, List<Vector3> v, List<int> t)
    {
        for (int i = 0; i + 1 < p.Length; i++)
            for (int s = 0; s < strana; s++)
            {
                float a = s * 2f * Mathf.PI / strana, c = (s + 1) * 2f * Mathf.PI / strana;
                Vector3 d0 = Na(p[i], a), d1 = Na(p[i], c), g0 = Na(p[i + 1], a), g1 = Na(p[i + 1], c);
                if (p[i].x > 0f) Trougao(d0, g0, d1, v, t);
                if (p[i + 1].x > 0f) Trougao(d1, g0, g1, v, t);
            }
    }

    static Vector3 Na(Vector2 p, float ugao) { return new Vector3(Mathf.Cos(ugao) * p.x, p.y, Mathf.Sin(ugao) * p.x); }

    static void Trougao(Vector3 a, Vector3 b, Vector3 c, List<Vector3> v, List<int> t)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    // ---------- voda i lava ----------
    static void NapraviVodu(Mapa m, Transform koren)
    {
        var grupa = new GameObject("Voda i lava").transform;
        grupa.SetParent(koren, false);
        var voda = Materijal("Voda", new Color(0.20f, 0.55f, 0.72f), 0.6f);
        var lava = Materijal("Lava", new Color(1f, 0.36f, 0.06f), 0.2f);
        Sija(lava, new Color(1.6f, 0.45f, 0.05f));

        var more = GameObject.CreatePrimitive(PrimitiveType.Plane);
        more.name = "More";
        UnityEngine.Object.DestroyImmediate(more.GetComponent<Collider>());
        more.transform.SetParent(grupa, false);
        more.transform.position = new Vector3(m.sirina / 2f, m.more, m.duzina / 2f);
        more.transform.localScale = new Vector3(m.sirina * 0.3f, 1f, m.duzina * 0.3f);
        more.GetComponent<MeshRenderer>().sharedMaterial = voda;

        var v = new List<Vector3> { new Vector3(m.jezero.x, m.jezero.y, m.jezero.z) };
        var t = new List<int>();
        const int N = 48;
        for (int i = 0; i < N; i++)
        {
            float a = i * 2f * Mathf.PI / N;
            v.Add(new Vector3(m.jezero.x + Mathf.Cos(a) * m.jezero.rx, m.jezero.y, m.jezero.z + Mathf.Sin(a) * m.jezero.rz));
            t.Add(0); t.Add(1 + (i + 1) % N); t.Add(1 + i);
        }
        DodajMrezu("Vilinsko jezero", v, t, voda, grupa);

        foreach (var r in m.trake)
        {
            v = new List<Vector3>();
            t = new List<int>();
            for (int i = 0; i < r.tacke.Length; i++)
            {
                Vector3 pre = U(r.tacke[Mathf.Max(i - 1, 0)]), posle = U(r.tacke[Mathf.Min(i + 1, r.tacke.Length - 1)]);
                Vector3 smer = posle - pre;
                smer.y = 0f;
                Vector3 desno = Vector3.Cross(Vector3.up, smer.normalized) * r.pola;
                Vector3 p = U(r.tacke[i]);
                v.Add(p - desno);
                v.Add(p + desno);
                if (i == 0) continue;
                int k = i * 2;
                t.Add(k - 2); t.Add(k); t.Add(k + 1);
                t.Add(k - 2); t.Add(k + 1); t.Add(k - 1);
            }
            DodajMrezu(r.naziv, v, t, r.vrsta == "lava" ? lava : voda, grupa);
        }
    }

    static Vector3 U(Tacka t) { return new Vector3(t.x, t.y, t.z); }

    static void DodajMrezu(string naziv, List<Vector3> v, List<int> t, Material mat, Transform roditelj)
    {
        var mesh = new Mesh { name = naziv };
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Izlaz + "/" + naziv + ".asset");
        var go = new GameObject(naziv);
        go.transform.SetParent(roditelj, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // ---------- lokacije i kamera ----------
    static void NapraviLokacije(Mapa m, Transform koren)
    {
        var grupa = new GameObject("Lokacije").transform;
        grupa.SetParent(koren, false);
        foreach (var l in m.lokacije)
        {
            var go = new GameObject(l.naziv);
            go.transform.SetParent(grupa, false);
            go.transform.position = new Vector3(l.x, l.y, l.z);
            go.AddComponent<MestoNaMapi2>().poluprecnik = new Vector2(l.rx, l.rz);
        }
    }

    static void Sija(Material mat, Color boja)
    {
        if (!mat.HasProperty("_EmissionColor")) return;
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        mat.SetColor("_EmissionColor", boja);
    }

    // Prozirnost za URP Lit i za ugrađeni Standard shader.
    static void Prozirno(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", 5f);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", 10f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.renderQueue = 3000;
    }

    // ---------- sveto drvo, kristal i magična barijera ----------
    static void NapraviPosebno(Mapa m, Transform koren)
    {
        var grupa = new GameObject("Posebna mesta").transform;
        grupa.SetParent(koren, false);
        foreach (var p in m.posebno)
        {
            var mesto = new Vector3(p.x, p.y, p.z);
            if (p.vrsta == "kupola")
            {
                var mat = Materijal("Barijera", new Color(0.35f, 0.7f, 1f, 0.22f), 0.8f);
                Prozirno(mat);
                Sija(mat, new Color(0.05f, 0.2f, 0.4f));
                var k = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                k.name = "Magična barijera";
                UnityEngine.Object.DestroyImmediate(k.GetComponent<Collider>());
                k.transform.SetParent(grupa, false);
                k.transform.position = mesto;
                k.transform.localScale = new Vector3(p.a * 2f, p.b * 2f, p.c * 2f);
                var mr = k.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                continue;
            }

            GameObject prefab;
            if (p.vrsta == "drvo")
            {
                var stablo = Materijal("SvetoStablo", new Color(0.85f, 0.65f, 0.35f), 0f);
                var krosnja = Materijal("SvetaKrosnja", new Color(0.4f, 0.9f, 0.3f), 0f);
                Sija(stablo, new Color(0.5f, 0.35f, 0.1f));
                Sija(krosnja, new Color(0.15f, 0.5f, 0.1f));
                prefab = NapraviDrvo("Sveto drvo", stablo, krosnja,
                    new[] { new Vector2(0f, 3f), new Vector2(3.6f, 3.6f), new Vector2(4.6f, 5f), new Vector2(3f, 7f), new Vector2(0f, 8f) });
            }
            else
            {
                var stena = Materijal("KristalStena", new Color(0.3f, 0.27f, 0.36f), 0f);
                var kristal = Materijal("Kristal", new Color(0.6f, 0.25f, 0.95f), 0.7f);
                Sija(kristal, new Color(0.7f, 0.2f, 1.5f));
                prefab = NapraviDrvo("Ljubičasti kristal", stena, kristal,
                    new[] { new Vector2(0f, 2f), new Vector2(11f, 26f), new Vector2(8f, 48f), new Vector2(0f, 85f) });
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(grupa, false);
            go.transform.position = mesto;
            go.transform.localScale = new Vector3(p.a, p.b, p.c);
        }
    }

    static void PostaviKameru(Mapa m)
    {
        var rot = Quaternion.Euler(50f, 0f, 0f);
        var cilj = new Vector3(m.sirina / 2f, m.more, m.duzina / 2f);
        var kam = Camera.main;
        if (kam != null)
        {
            kam.farClipPlane = 15000f;
            kam.transform.SetPositionAndRotation(cilj - rot * Vector3.forward * (m.duzina * 0.94f), rot);
        }
        var sv = SceneView.lastActiveSceneView;
        if (sv != null) sv.LookAt(cilj, rot, m.duzina * 0.5f);
    }
}
