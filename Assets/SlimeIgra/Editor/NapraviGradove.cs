using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlimeIgra
{
    // Meni: Mapa > Napravi gradove
    // Menja stare gradove, ruševine i mostove novima u Uki stilu. Može da se pokrene više puta.
    public static class NapraviGradove
    {
        const string Koren = "Assets/SlimeIgra/Gradovi/";
        const string Izlaz = "Assets/SlimeIgra/Gradovi/Generisano";

        [Serializable] class Deo { public string mat = ""; public int n = 0; }
        [Serializable] class Kutija { public float x = 0, y = 0, z = 0, sx = 0, sy = 0, sz = 0; }
        [Serializable] class Mreza { public string ime = ""; public int off = 0, v = 0, i = 0; public Deo[] sub = null; public bool mreza = false; public Kutija[] kol = null; }
        [Serializable] class Boja { public string pal = "", mat = "", slika = ""; public float r = 0, g = 0, b = 0, sija = 0; }
        [Serializable] class Mesto { public string m = "", p = "", g = ""; public float x = 0, y = 0, z = 0, r = 0, s = 1, sx = 1, nagib = 0; public int pokret = 0; }
        [Serializable] class Sve { public Mreza[] mreze = null; public Boja[] materijali = null; public Mesto[] mesta = null; }

        static Dictionary<string, Mesh> mreze;
        static Dictionary<string, Mreza> opis;
        static Dictionary<string, Material> materijali;

        [MenuItem("Mapa/Napravi gradove")]
        static void Meni()
        {
            if (Application.isPlaying) { Debug.LogWarning("Prvo zaustavi igru (Play)."); return; }
            var scena = EditorSceneManager.GetActiveScene();
            Igra igra = null;
            foreach (var go in scena.GetRootGameObjects()) if (igra == null) igra = go.GetComponent<Igra>();
            if (igra == null || !scena.path.Contains("FantasyWorld")) { Debug.LogWarning("Otvori scenu Assets/SlimeIgra/Igra_FantasyWorld, pa pokušaj ponovo."); return; }
            try
            {
                Uradi(igra);
                EditorSceneManager.MarkSceneDirty(scena);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scena);
                Debug.Log("Gradovi su napravljeni.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        static void Uradi(Igra igra)
        {
            EditorUtility.DisplayProgressBar("Gradovi", "Modeli i boje", 0.1f);
            if (!AssetDatabase.IsValidFolder(Izlaz)) AssetDatabase.CreateFolder(Koren.TrimEnd('/'), "Generisano");
            var sve = JsonUtility.FromJson<Sve>(File.ReadAllText(Koren + "Podaci/gradovi.json"));
            Teksture();
            Materijali(sve);
            Mreze(sve);

            EditorUtility.DisplayProgressBar("Gradovi", "Kuće", 0.4f);
            var prefabi = new Dictionary<string, GameObject>();
            foreach (var k in sve.mesta)
                if (!prefabi.ContainsKey(k.p + "_" + k.m)) prefabi[k.p + "_" + k.m] = Prefab(k);

            Transform koren = null;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == "Gradovi i mostovi" && t.gameObject.scene == igra.gameObject.scene) koren = t;
            if (koren == null) koren = new GameObject("Gradovi i mostovi").transform;
            Undo.ClearAll();
            for (int i = koren.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(koren.GetChild(i).gameObject);

            EditorUtility.DisplayProgressBar("Gradovi", "Raspored", 0.6f);
            var grupe = new Dictionary<string, Transform>();
            foreach (var k in sve.mesta)
            {
                Transform g;
                if (!grupe.TryGetValue(k.g, out g))
                {
                    g = new GameObject(k.g).transform;
                    g.SetParent(koren, false);
                    grupe[k.g] = g;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabi[k.p + "_" + k.m], g);
                go.transform.position = new Vector3(k.x, k.y, k.z);
                go.transform.rotation = Quaternion.Euler(0f, k.r, 0f) * Quaternion.Euler(k.pokret == 1 ? -90f : 0f, 0f, k.nagib);
                go.transform.localScale = new Vector3(k.s * k.sx, k.s, k.s);
                if (k.pokret > 0) go.AddComponent<Pokret>().vrsta = k.pokret == 1 ? Pokret.Vrsta.Krila : Pokret.Vrsta.Camac;
            }

            EditorUtility.DisplayProgressBar("Gradovi", "Ulice i drveće", 0.85f);
            UlepsajSvet.OsveziPodlogu(igra);
        }

        static void Teksture()
        {
            foreach (var f in Directory.GetFiles(Koren + "Teksture", "*.png"))
            {
                var u = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
                if (u == null || u.anisoLevel == 8) continue;
                string ime = Path.GetFileNameWithoutExtension(f);
                bool rez = ime == "Loza" || ime == "Mreza";
                u.anisoLevel = 8;
                u.mipmapEnabled = true;
                u.alphaIsTransparency = rez;
                u.mipMapsPreserveCoverage = rez;
                u.alphaTestReferenceValue = 0.4f;
                u.wrapMode = ime.StartsWith("Barjak") || ime == "Loza" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                u.SaveAndReimport();
            }
        }

        static Shader Sejder(string ime)
        {
            var s = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SlimeIgra/" + ime + ".shader");
            if (s == null || ShaderUtil.ShaderHasError(s)) throw new Exception("Šejder " + ime + " ima grešku.");
            return s;
        }

        static void Materijali(Sve sve)
        {
            materijali = new Dictionary<string, Material>();
            Shader lik = Sejder("CrtaniLik"), list = Sejder("CrtaniList");
            var sitno = new HashSet<string> { "Staklo", "Metal", "Zlato", "Gvozdje", "Svetlo", "Vatra", "VoceC", "VoceZ", "VoceN", "VodaFontane", "TkaninaBela", "TkaninaCrvena", "TkaninaPlava", "PalmaList", "Barjak" };
            foreach (var b in sve.materijali)
            {
                bool rez = b.mat == "Loza" || b.mat == "Mreza";
                string ime = b.pal + "_" + b.mat, put = Izlaz + "/" + ime + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(put);
                if (m == null) { m = new Material(rez ? list : lik); AssetDatabase.CreateAsset(m, put); }
                m.shader = rez ? list : lik;
                m.enableInstancing = true;
                Texture2D t = Texture2D.whiteTexture;
                if (b.slika != "")
                {
                    t = AssetDatabase.LoadAssetAtPath<Texture2D>(Koren + "Teksture/" + b.slika + ".png");
                    if (t == null) throw new Exception("Nema slike " + b.slika);
                }
                var boja = new Color(b.r, b.g, b.b);
                m.SetTexture("_BaseMap", t);
                m.SetColor("_BaseColor", boja);
                m.SetFloat("_Sija", b.sija);
                m.SetFloat("_Providi", b.mat == "Kaldrma" || b.pal == "rusevine" && b.mat != "Loza" ? 0f : 1f);
                if (rez)
                {
                    m.SetColor("_Sredina", boja * 0.76f);
                    m.SetColor("_Tamna", boja * 0.5f);
                    m.SetFloat("_Vetar", b.mat == "Loza" ? 0.05f : 0f);
                    m.SetFloat("_Biljka", 0f);
                    m.SetFloat("_Slika", b.mat == "Loza" ? 0f : 1f);
                    m.SetFloat("_Rez", 0.4f);
                }
                else m.SetFloat("_Kontura", b.mat == "Kaldrma" || b.mat == "Vatra" || b.mat == "VodaFontane" ? 0f : sitno.Contains(b.mat) ? 0.004f : 0.009f);
                materijali[ime] = m;
                EditorUtility.SetDirty(m);
            }
        }

        static byte[] Raspakuj(string put)
        {
            using (var f = new System.IO.Compression.GZipStream(File.OpenRead(put), System.IO.Compression.CompressionMode.Decompress))
            using (var m = new MemoryStream()) { f.CopyTo(m); return m.ToArray(); }
        }

        static void Mreze(Sve sve)
        {
            var b = Raspakuj(Koren + "Podaci/gradovi.bytes");
            string put = Izlaz + "/Mreze.asset";
            mreze = new Dictionary<string, Mesh>();
            opis = new Dictionary<string, Mreza>();
            UnityEngine.Object prva = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(put)) { var s = o as Mesh; if (s != null) { mreze[s.name] = s; if (prva == null) prva = s; } }
            foreach (var m in sve.mreze)
            {
                opis[m.ime] = m;
                Mesh mesh;
                bool nova = !mreze.TryGetValue(m.ime, out mesh);
                if (nova) mesh = new Mesh { name = m.ime };
                var pos = new Vector3[m.v];
                var nor = new Vector3[m.v];
                var uv = new Vector2[m.v];
                var f = new float[m.v * 8];
                Buffer.BlockCopy(b, m.off, f, 0, m.v * 32);
                int c = m.off + m.v * 32, ix = c + m.v * 4;
                for (int i = 0; i < m.v; i++)
                {
                    pos[i] = new Vector3(f[i * 8], f[i * 8 + 1], f[i * 8 + 2]);
                    nor[i] = new Vector3(f[i * 8 + 3], f[i * 8 + 4], f[i * 8 + 5]);
                    uv[i] = new Vector2(f[i * 8 + 6], f[i * 8 + 7]);
                }
                var ind = new int[m.i];
                Buffer.BlockCopy(b, ix, ind, 0, m.i * 4);
                mesh.Clear();
                mesh.indexFormat = m.v > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.vertices = pos;
                mesh.normals = nor;
                mesh.uv = uv;
                if (Array.Exists(m.sub, d => d.mat == "Loza" || d.mat == "Mreza"))
                {
                    var boje = new Color32[m.v];
                    for (int i = 0; i < m.v; i++) boje[i] = new Color32(b[c + i * 4], b[c + i * 4 + 1], b[c + i * 4 + 2], b[c + i * 4 + 3]);
                    mesh.colors32 = boje;
                }
                mesh.subMeshCount = m.sub.Length;
                for (int s = 0, od = 0; s < m.sub.Length; od += m.sub[s].n, s++)
                {
                    var t = new int[m.sub[s].n];
                    Array.Copy(ind, od, t, 0, t.Length);
                    mesh.SetTriangles(t, s);
                }
                mesh.RecalculateBounds();
                if (nova)
                {
                    if (prva == null) { AssetDatabase.CreateAsset(mesh, put); prva = mesh; }
                    else AssetDatabase.AddObjectToAsset(mesh, prva);
                    mreze[m.ime] = mesh;
                }
                EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssets();
        }

        static GameObject Prefab(Mesto k)
        {
            var go = new GameObject(k.m);
            var nivoi = new List<string> { k.m };
            if (mreze.ContainsKey(k.m + "_1")) { nivoi.Add(k.m + "_1"); nivoi.Add(k.m + "_2"); }
            bool tlo = k.m.StartsWith("Kaldrma"), most = k.m.StartsWith("Most");
            float vel = mreze[k.m].bounds.size.magnitude;
            // sitnice nestaju ranije, kuće i kule se vide izdaleka
            float kraj = vel > 7f ? 0.008f : 0.022f;
            float[] prelazi = nivoi.Count == 1 ? new[] { kraj } : new[] { 0.30f, 0.09f, kraj };
            var lod = new LOD[nivoi.Count];
            for (int i = 0; i < nivoi.Count; i++)
            {
                var d = tlo || most ? go : new GameObject("Nivo" + i);
                if (d != go) d.transform.SetParent(go.transform, false);
                d.AddComponent<MeshFilter>().sharedMesh = mreze[nivoi[i]];
                var r = d.AddComponent<MeshRenderer>();
                r.sharedMaterials = Array.ConvertAll(opis[nivoi[i]].sub, s => materijali[k.p + "_" + s.mat]);
                r.shadowCastingMode = tlo || i == 2 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                lod[i] = new LOD(prelazi[i], new Renderer[] { r });
            }
            if (!tlo && !most)
            {
                var g = go.AddComponent<LODGroup>();
                g.SetLODs(lod);
                g.RecalculateBounds();
            }
            var o = opis[k.m];
            if (o.mreza || tlo) go.AddComponent<MeshCollider>().sharedMesh = mreze[k.m];
            if (o.kol != null && k.pokret == 0)
                foreach (var q in o.kol)
                {
                    var c = go.AddComponent<BoxCollider>();
                    c.center = new Vector3(q.x, q.y, q.z);
                    c.size = new Vector3(q.sx, q.sy, q.sz);
                }
            var p = PrefabUtility.SaveAsPrefabAsset(go, Izlaz + "/" + (k.p + "_" + k.m).Replace(' ', '_') + ".prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return p;
        }
    }
}
