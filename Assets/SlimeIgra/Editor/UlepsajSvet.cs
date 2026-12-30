using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlimeIgra
{
    // Meni: Mapa > Ulepšaj svet
    // Nova podloga, drveće, stene, biljke i voda u Uki stilu za mapu Fantasy World. Visine, gradovi i likovi ostaju isti.
    public static class UlepsajSvet
    {
        const string Koren = "Assets/SlimeIgra/Priroda/";
        const string Tex = Koren + "Teksture/";
        const string Izlaz = "Assets/SlimeIgra/Priroda/Generisano";

        [Serializable] class Deo { public string mat = ""; public int n = 0; }
        [Serializable] class Mreza { public string ime = ""; public int off = 0, v = 0, i = 0; public Deo[] sub = null; }
        [Serializable] class Sve { public Mreza[] mreze = null; }

        static Dictionary<string, Mesh> mreze;
        static Dictionary<string, string[]> delovi;
        static Dictionary<string, Material> materijali;

        [MenuItem("Mapa/Ulepšaj svet")]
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
                Debug.Log("Svet je ulepšan.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        static void Uradi(Igra igra)
        {
            EditorUtility.DisplayProgressBar("Ulepšavam svet", "Teksture i modeli", 0.1f);
            if (!AssetDatabase.IsValidFolder(Izlaz)) AssetDatabase.CreateFolder(Koren.TrimEnd('/'), "Generisano");
            PodesiTeksture();
            NapraviMaterijale();
            UcitajMreze();

            EditorUtility.DisplayProgressBar("Ulepšavam svet", "Podloga", 0.35f);
            var teren = igra.teren;
            var td = teren.terrainData;
            Undo.ClearAll();
            Podloga(teren, td);

            EditorUtility.DisplayProgressBar("Ulepšavam svet", "Drveće i stene", 0.6f);
            Drvece(teren, td);

            EditorUtility.DisplayProgressBar("Ulepšavam svet", "Voda, svetlo i biljke", 0.85f);
            Voda(teren.transform.root);
            SvetoDrvo(teren.transform.root);
            Svetlo(igra);
            Biljke(igra, teren);
            EditorUtility.SetDirty(td);
        }

        // Gradovi menjaju ulice i drveće oko sebe.
        internal static void OsveziPodlogu(Igra igra)
        {
            PodesiTeksture();
            NapraviMaterijale();
            UcitajMreze();
            var td = igra.teren.terrainData;
            Undo.ClearAll();
            Podloga(igra.teren, td);
            Drvece(igra.teren, td);
            Biljke(igra, igra.teren);
            EditorUtility.SetDirty(td);
        }

        // ---------- teksture i materijali ----------
        static void PodesiTeksture()
        {
            foreach (var f in Directory.GetFiles(Tex, "*.png"))
            {
                var u = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
                if (u == null) continue;
                string ime = Path.GetFileNameWithoutExtension(f);
                bool sum = ime == "sum", list = ime == "List" || ime == "Iglica" || ime == "ListVilin" || ime == "Biljke" || ime == "Cvece";
                var omot = list ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (u.sRGBTexture == !sum && u.anisoLevel == 8 && u.wrapMode == omot && u.mipMapsPreserveCoverage == list) continue;
                u.sRGBTexture = !sum;
                u.anisoLevel = 8;
                u.wrapMode = omot;
                u.mipmapEnabled = true;
                u.mipMapsPreserveCoverage = list;
                u.alphaTestReferenceValue = 0.4f;
                u.SaveAndReimport();
            }
        }

        static Texture2D T(string ime)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + ime + ".png");
            if (t == null) Debug.LogError("Nema slike " + ime);
            return t;
        }

        static Shader Sejder(string ime)
        {
            var s = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SlimeIgra/" + ime + ".shader");
            if (s == null || ShaderUtil.ShaderHasError(s)) throw new Exception("Šejder " + ime + " ima grešku.");
            return s;
        }

        static Material Mat(string ime, Shader s)
        {
            string put = Izlaz + "/" + ime + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(put);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, put); }
            m.shader = s;
            m.enableInstancing = true;
            materijali[ime] = m;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Color B(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }

        static void List(string ime, string slika, Color svetla, Color srednja, Color tamna, float vetar, bool biljka, float izSlike = 0f, float sija = 0f)
        {
            var m = Mat(ime, Sejder("CrtaniList"));
            m.SetTexture("_BaseMap", slika == null ? Texture2D.whiteTexture : T(slika));
            m.SetColor("_BaseColor", svetla);
            m.SetColor("_Sredina", srednja);
            m.SetColor("_Tamna", tamna);
            m.SetFloat("_Vetar", vetar);
            m.SetFloat("_Biljka", biljka ? 1f : 0f);
            m.SetFloat("_Providi", biljka ? 0f : 1f);
            m.SetFloat("_Slika", izSlike);
            m.SetFloat("_Sija", sija);
            m.SetFloat("_Rez", slika == null ? 0f : 0.4f);
        }

        static void Cvrsto(string ime, string slika, float kontura, bool providi, float sija = 0f)
        {
            var m = Mat(ime, Sejder("CrtaniLik"));
            m.SetTexture("_BaseMap", T(slika));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Kontura", kontura);
            m.SetFloat("_Providi", providi ? 1f : 0f);
            m.SetFloat("_Sija", sija);
        }

        static void NapraviMaterijale()
        {
            materijali = new Dictionary<string, Material>();
            List("Lisce", "List", B(148, 160, 70), B(104, 122, 56), B(60, 82, 48), 0.13f, false);
            List("Iglice", "Iglica", B(112, 142, 74), B(68, 104, 66), B(34, 66, 52), 0.09f, false);
            List("ListVilin", "ListVilin", B(160, 214, 158), B(98, 172, 142), B(48, 112, 110), 0.13f, false);
            List("ListSveti", "ListVilin", B(236, 214, 110), B(176, 178, 74), B(86, 116, 56), 0.16f, false, 0f, 0.18f);
            List("LisceZbun", "List", B(136, 150, 64), B(90, 110, 52), B(46, 66, 42), 0.05f, true);
            List("ZbunVeliki", "List", B(136, 150, 64), B(90, 110, 52), B(46, 66, 42), 0.05f, false);
            List("Trava", null, B(164, 166, 72), B(126, 138, 58), B(80, 98, 44), 0.10f, true);
            List("Zito", null, B(234, 202, 108), B(204, 168, 78), B(150, 114, 52), 0.16f, true);
            List("Biljke", "Biljke", B(140, 150, 66), B(100, 116, 56), B(50, 70, 40), 0.06f, true, 0.75f);
            List("Cvece", "Cvece", Color.white, Color.white, Color.gray, 0.06f, true, 1f);
            Cvrsto("Kora", "Kora", 0.010f, true);
            Cvrsto("KoraSiva", "KoraSiva", 0.010f, true);
            Cvrsto("KoraTamna", "KoraTamna", 0.010f, true);
            Cvrsto("Panj", "Panj", 0.010f, false);
            Cvrsto("Stena", "Stena", 0.012f, true);
            Cvrsto("Kamencic", "Kamencic", 0.004f, false);
            Cvrsto("Pecurka", "Pecurka", 0.007f, false, 0.12f);
            Cvrsto("PecurkaStapka", "PecurkaStapka", 0.007f, false);

            var v = Mat("CrtanaVoda", Sejder("CrtanaVoda"));
            v.SetTexture("_Sum", T("sum"));
        }

        static void UcitajMreze()
        {
            var sve = JsonUtility.FromJson<Sve>(File.ReadAllText(Koren + "Podaci/priroda.json"));
            var b = File.ReadAllBytes(Koren + "Podaci/priroda.bytes");
            string put = Izlaz + "/Mreze.asset";
            mreze = new Dictionary<string, Mesh>();
            delovi = new Dictionary<string, string[]>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(put)) { var s = o as Mesh; if (s != null) mreze[s.name] = s; }
            UnityEngine.Object prva = null;
            foreach (var s in mreze.Values) { prva = s; break; }
            foreach (var m in sve.mreze)
            {
                delovi[m.ime] = Array.ConvertAll(m.sub, d => d.mat);
                Mesh mesh;
                bool nova = !mreze.TryGetValue(m.ime, out mesh);
                if (nova) mesh = new Mesh { name = m.ime };
                var pos = new Vector3[m.v];
                var nor = new Vector3[m.v];
                var uv = new Vector2[m.v];
                var boje = new Color32[m.v];
                var f = new float[m.v * 8];
                Buffer.BlockCopy(b, m.off, f, 0, m.v * 32);
                int c = m.off + m.v * 32, ix = c + m.v * 4;
                for (int i = 0; i < m.v; i++)
                {
                    pos[i] = new Vector3(f[i * 8], f[i * 8 + 1], f[i * 8 + 2]);
                    nor[i] = new Vector3(f[i * 8 + 3], f[i * 8 + 4], f[i * 8 + 5]);
                    uv[i] = new Vector2(f[i * 8 + 6], f[i * 8 + 7]);
                    boje[i] = new Color32(b[c + i * 4], b[c + i * 4 + 1], b[c + i * 4 + 2], b[c + i * 4 + 3]);
                }
                var ind = new int[m.i];
                Buffer.BlockCopy(b, ix, ind, 0, m.i * 4);
                mesh.Clear();
                mesh.vertices = pos;
                mesh.normals = nor;
                mesh.uv = uv;
                mesh.colors32 = boje;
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

        static Material[] Materijali(string mreza, Func<string, string> zameni = null)
        {
            return Array.ConvertAll(delovi[mreza], ime => materijali[zameni == null ? ime : zameni(ime)]);
        }

        static byte[] Raspakuj(string put)
        {
            using (var f = new System.IO.Compression.GZipStream(File.OpenRead(put), System.IO.Compression.CompressionMode.Decompress))
            using (var m = new MemoryStream()) { f.CopyTo(m); return m.ToArray(); }
        }

        // ---------- podloga ----------
        static void Podloga(Terrain teren, TerrainData td)
        {
            var b = Raspakuj(Koren + "Podaci/slojevi2.bytes");
            int a = td.alphamapResolution, k = td.alphamapLayers;
            if (b.Length != a * a * k) throw new Exception("Podloga se ne slaže sa terenom: " + a + ", " + k);
            var mapa = new float[a, a, k];
            for (int z = 0, i = 0; z < a; z++)
                for (int x = 0; x < a; x++, i += k)
                {
                    float zbir = 0f;
                    for (int l = 0; l < k; l++) zbir += b[i + l];
                    for (int l = 0; l < k; l++) mapa[z, x, l] = b[i + l] / zbir;
                }
            td.SetAlphamaps(0, 0, mapa);
            AssetDatabase.SaveAssets();

            var m = Mat("Teren", Sejder("CrtaniTeren"));
            var sl = td.alphamapTextures;
            m.SetTexture("_Kontrola0", sl[0]);
            m.SetTexture("_Kontrola1", sl[1]);
            string[] imena = { "trava", "suma", "kamen", "sneg", "pesak", "polje", "put", "vulkan" };
            for (int i = 0; i < 8; i++) m.SetTexture("_S" + i, T(imena[i]));
            m.SetTexture("_Sum", T("sum"));
            m.SetVector("_VelicinaMape", new Vector4(td.size.x, td.size.z, 0f, 0f));
            teren.materialTemplate = m;
            teren.drawInstanced = true;
            teren.basemapDistance = 20000f;
            teren.heightmapPixelError = 4f;
            EditorUtility.SetDirty(teren);
        }

        // ---------- drveće ----------
        static GameObject Drvo(string ime, string[] nivoi, float[] prelazi, float debljina, float visina, Func<string, string> zameni = null)
        {
            var go = new GameObject(ime);
            var lod = new LOD[nivoi.Length];
            for (int i = 0; i < nivoi.Length; i++)
            {
                var d = new GameObject(nivoi[i]);
                d.transform.SetParent(go.transform, false);
                d.AddComponent<MeshFilter>().sharedMesh = mreze[nivoi[i]];
                var r = d.AddComponent<MeshRenderer>();
                r.sharedMaterials = Materijali(nivoi[i], zameni);
                r.shadowCastingMode = ShadowCastingMode.On;
                lod[i] = new LOD(prelazi[i], new Renderer[] { r });
            }
            var g = go.AddComponent<LODGroup>();
            g.SetLODs(lod);
            g.RecalculateBounds();
            if (debljina > 0f)
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = debljina;
                c.height = visina;
                c.center = new Vector3(0f, visina * 0.4f, 0f);
            }
            var p = PrefabUtility.SaveAsPrefabAsset(go, Izlaz + "/" + ime + ".prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return p;
        }

        static void Drvece(Terrain teren, TerrainData td)
        {
            var l = new List<TreePrototype>();
            Action<string, float> visoko = (ime, r) => l.Add(new TreePrototype { prefab = Drvo(ime, new[] { ime + "_0", ime + "_1", ime + "_2" }, new[] { 0.55f, 0.18f, 0.02f }, r, 5f) });
            for (int i = 1; i <= 5; i++) visoko("Hrast" + i, 0.42f);
            for (int i = 1; i <= 4; i++) visoko("Bor" + i, 0.42f);
            visoko("Vilin1", 0.6f);
            visoko("Vilin2", 0.6f);
            foreach (var s in new[] { "Suvo1", "Suvo2" }) l.Add(new TreePrototype { prefab = Drvo(s, new[] { s }, new[] { 0.04f }, 0.4f, 4f) });
            foreach (var s in new[] { "Stena1", "Stena2", "Stena3" }) l.Add(new TreePrototype { prefab = Drvo(s, new[] { s }, new[] { 0.012f }, 1.0f, 2.6f) });
            l.Add(new TreePrototype { prefab = Drvo("Deblo", new[] { "Deblo" }, new[] { 0.02f }, 0.5f, 1.6f) });
            l.Add(new TreePrototype { prefab = Drvo("Zbun", new[] { "Zbun1_0" }, new[] { 0.03f }, 0f, 0f, ime => ime == "Lisce" ? "ZbunVeliki" : ime) });

            td.SetTreeInstances(new TreeInstance[0], false);
            td.treePrototypes = l.ToArray();
            td.RefreshPrototypes();
            var b = File.ReadAllBytes(Koren + "Podaci/drvece2.bytes");
            var niz = new TreeInstance[b.Length / 20];
            for (int i = 0; i < niz.Length; i++)
            {
                float v = BitConverter.ToSingle(b, i * 20 + 8);
                niz[i] = new TreeInstance
                {
                    position = new Vector3(BitConverter.ToSingle(b, i * 20), 0f, BitConverter.ToSingle(b, i * 20 + 4)),
                    heightScale = v,
                    widthScale = v,
                    rotation = BitConverter.ToSingle(b, i * 20 + 16),
                    color = Color.white,
                    lightmapColor = Color.white,
                    prototypeIndex = (int)BitConverter.ToSingle(b, i * 20 + 12)
                };
            }
            td.SetTreeInstances(niz, true);
            teren.treeDistance = 900f;
            teren.treeBillboardDistance = 5000f;
            teren.treeMaximumFullLODCount = 20000;
            teren.Flush();
        }

        // ---------- voda, sveto drvo, svetlo ----------
        static void Voda(Transform koren)
        {
            foreach (var t in koren.GetComponentsInChildren<Transform>(true))
            {
                if (t.parent == null || t.parent.name != "Voda i lava" || t.name.StartsWith("Lava")) continue;
                var r = t.GetComponent<MeshRenderer>();
                if (r == null) continue;
                r.sharedMaterial = materijali["CrtanaVoda"];
                r.shadowCastingMode = ShadowCastingMode.Off;
                EditorUtility.SetDirty(r);
                if (t.name == "Vilinsko jezero") ProsiriJezero(t.GetComponent<MeshFilter>().sharedMesh);
            }
        }

        // Voda ide malo ispod obale, da ivicu pravi teren a ne prave linije mreže.
        static void ProsiriJezero(Mesh m)
        {
            var v = m.vertices;
            float k = 279.72f * 1.09f / (v[1].x - v[0].x);
            if (Mathf.Abs(k - 1f) < 0.001f) return;
            for (int i = 1; i < v.Length; i++) v[i] = v[0] + (v[i] - v[0]) * k;
            m.vertices = v;
            m.RecalculateBounds();
            EditorUtility.SetDirty(m);
        }

        static void SvetoDrvo(Transform koren)
        {
            foreach (var t in koren.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Sveto drvo" || t.parent == null || t.parent.name != "Posebna mesta") continue;
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null) continue;
                mf.sharedMesh = mreze["Vilin1_0"];
                t.GetComponent<MeshRenderer>().sharedMaterials = Materijali("Vilin1_0", ime => ime == "ListVilin" ? "ListSveti" : ime);
                t.localScale = Vector3.one * 3.4f;
                var mc = t.GetComponent<MeshCollider>();
                if (mc != null) UnityEngine.Object.DestroyImmediate(mc);
                var c = t.GetComponent<CapsuleCollider>();
                if (c == null) c = t.gameObject.AddComponent<CapsuleCollider>();
                c.radius = 0.75f;
                c.height = 5f;
                c.center = new Vector3(0f, 2f, 0f);
                EditorUtility.SetDirty(t.gameObject);
            }
        }

        static void Svetlo(Igra igra)
        {
            foreach (var go in igra.gameObject.scene.GetRootGameObjects())
            {
                var s = go.GetComponent<Light>();
                if (s == null || s.type != LightType.Directional) continue;
                s.transform.rotation = Quaternion.Euler(50f, -20f, 0f);
                s.color = new Color(1f, 0.93f, 0.80f);
                s.intensity = 1.3f;
                s.shadows = LightShadows.Soft;
                s.shadowStrength = 1f;
                EditorUtility.SetDirty(s);
            }
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.80f);
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 1100f;

            // Vodi treba dubina scene, a senke da stignu do ivice ekrana.
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) return;
            var so = new SerializedObject(rp);
            var d = so.FindProperty("m_RequireDepthTexture");
            if (d != null) d.boolValue = true;
            var sen = so.FindProperty("m_ShadowDistance");
            if (sen != null) sen.floatValue = Mathf.Max(sen.floatValue, 75f);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(rp);
        }

        // ---------- biljke oko lika ----------
        static Priroda.Vrsta V(string mreza, float razmak, float[] podloge, float uzStazu, float grupe, float od, float ka, bool senka = false, bool nagib = false, Func<string, string> zameni = null)
        {
            return new Priroda.Vrsta { ime = mreza, mreza = mreze[mreza], materijali = Materijali(mreza, zameni), razmak = razmak, podloge = podloge, uzStazu = uzStazu, grupe = grupe, velicina = new Vector2(od, ka), senka = senka, pratiNagib = nagib };
        }

        static float[] P(float trava = 0f, float suma = 0f, float kamen = 0f, float sneg = 0f, float pesak = 0f, float polje = 0f, float put = 0f, float vulkan = 0f)
        {
            return new[] { trava, suma, kamen, sneg, pesak, polje, put, vulkan };
        }

        static void Biljke(Igra igra, Terrain teren)
        {
            var p = igra.GetComponent<Priroda>();
            if (p == null) p = igra.gameObject.AddComponent<Priroda>();
            Func<string, string> zbun = ime => ime == "Lisce" ? "LisceZbun" : ime;
            Func<string, string> zito = ime => ime == "Trava" ? "Zito" : ime;
            p.teren = teren;
            p.vrste = new[]
            {
                V("Trava1", 0.62f, P(0.55f, 0.30f), 0.25f, 0.75f, 0.8f, 1.4f),
                V("Trava3", 0.95f, P(0.50f, 0.32f), 0.35f, 0.70f, 0.8f, 1.4f),
                V("Trava4", 1.5f, P(0.30f, 0.30f), 0.45f, 0.65f, 0.8f, 1.3f),
                V("Trava2", 1.3f, P(0.20f, 0.12f, 0f, 0f, 0.02f), 0.2f, 0.85f, 0.8f, 1.3f),
                V("Paprat", 1.7f, P(0.03f, 0.42f), 0.25f, 0.55f, 0.7f, 1.35f, true),
                V("Biljka1", 1.3f, P(0.06f, 0.30f), 0.15f, 0.60f, 0.7f, 1.3f),
                V("Biljka2", 3.1f, P(0.02f, 0.30f), 0.12f, 0.40f, 0.7f, 1.2f, true),
                V("Biljka3", 1.2f, P(0.03f, 0.26f), 0.10f, 0.70f, 0.7f, 1.3f),
                V("Detelina", 0.9f, P(0.16f, 0.08f), 0.05f, 1.00f, 0.7f, 1.2f),
                V("Cvet1", 1.0f, P(0.085f, 0.015f), 0.04f, 1.00f, 0.55f, 0.85f),
                V("Cvet2", 1.1f, P(0.12f, 0.03f), 0.06f, 1.00f, 0.6f, 0.95f),
                V("Zbun1_0", 2.7f, P(0.03f, 0.40f), 0.45f, 0.45f, 0.38f, 0.85f, true, false, zbun),
                V("Zbun2", 3.4f, P(0.03f, 0.14f), 0.22f, 0.60f, 0.45f, 0.85f, true, false, zbun),
                V("Gljive", 3.0f, P(0.006f, 0.10f), 0.05f, 0.70f, 0.8f, 1.7f, true),
                V("Kamen1", 1.2f, P(0.03f, 0.04f, 0.25f, 0.05f, 0.05f, 0f, 0.16f, 0.07f), 0.12f, 0.30f, 0.5f, 1.3f, false, true),
                V("Kamen2", 1.4f, P(0.03f, 0.04f, 0.20f, 0.05f, 0.05f, 0f, 0.14f, 0.06f), 0.12f, 0.30f, 0.5f, 1.4f, false, true),
                V("Stena2", 4.2f, P(0.03f, 0.06f, 0.30f, 0.08f, 0.04f, 0f, 0f, 0.16f), 0.14f, 0.40f, 0.14f, 0.36f, true, true),
                V("Trava2", 0.55f, P(0f, 0f, 0f, 0f, 0f, 0.85f), 0f, 0.05f, 1.1f, 1.7f, false, false, zito)
            };
            igra.ukrasi = null; // stara trava više ne treba
            EditorUtility.SetDirty(p);
            EditorUtility.SetDirty(igra);
        }
    }
}
