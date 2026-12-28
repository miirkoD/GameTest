using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlimeIgra
{
    // Meni: Mapa > Napravi igru
    public static class NapraviIgru
    {
        const string Koren = "Assets/SlimeIgra";
        const string Izlaz = Koren + "/Generisano";

        [Serializable] class Deo { public string boja = "", vrsta = ""; public int n = 0; }
        [Serializable] class Mreza { public string name = ""; public int off = 0, n = 0; public Deo[] subs = null; }
        [Serializable] class Cvor { public string name = "", mesh = ""; public int par = 0; public float x = 0, y = 0, z = 0, qx = 0, qy = 0, qz = 0, qw = 1; }
        [Serializable] class Model { public string name = ""; public Cvor[] nodes = null; }
        [Serializable] class Zgrada { public string mesh = "", naziv = ""; public float x = 0, z = 0; }
        [Serializable] class Sve { public Mreza[] meshes = null; public Model[] prefabs = null; public Zgrada[] zgrade1 = null, zgrade2 = null; }
        [Serializable] class MestoJ { public string naziv = ""; public float x = 0, y = 0, z = 0, rx = 0, rz = 0; }
        [Serializable] class MapaJ { public float more = 0; public MestoJ[] lokacije = null; }

        static float[] podaci;
        static Shader crtani;
        static Dictionary<string, Mreza> opis;
        static Dictionary<string, Mesh> mreze;
        static Dictionary<string, Material> materijali;

        [MenuItem("Mapa/Napravi igru")]
        static void Napravi()
        {
            int izbor = EditorUtility.DisplayDialogComplex("Napravi igru", "Na kojoj mapi želiš igru?", "Fantasy World", "Otkaži", "Prva mapa");
            if (izbor == 1) return;
            bool druga = izbor == 0;
            string scenaIgre = Koren + (druga ? "/Igra_FantasyWorld.unity" : "/Igra_PrvaMapa.unity");
            if (File.Exists(scenaIgre) && !EditorUtility.DisplayDialog("Napravi igru",
                "Scena igre već postoji. Ako nastaviš, pravi se ispočetka i tvoje izmene u njoj nestaju.", "Napravi ponovo", "Otkaži")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                string mapa = druga ? "Assets/MapaSveta2" : "Assets/MapaSveta", svet = mapa + (druga ? "/Svet2.unity" : "/Svet.unity");
                if (!File.Exists(svet))
                {
                    if (druga) NapraviSvet2.Izgradi();
                    else NapraviSvet.Izgradi();
                }
                var scena = EditorSceneManager.OpenScene(svet, OpenSceneMode.Single);
                if (!EditorSceneManager.SaveScene(scena, scenaIgre)) throw new Exception("Scena nije sačuvana: " + scenaIgre);

                EditorUtility.DisplayProgressBar("Igra", "Modeli i materijali", 0.4f);
                var sve = Ucitaj();
                EditorUtility.DisplayProgressBar("Igra", "Gradovi, lik i neprijatelji", 0.7f);
                Postavi(sve, mapa, druga);

                scena = EditorSceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scena);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scena, scenaIgre);
                DodajUBuild(scenaIgre);
                Debug.Log("Igra je spremna: " + scenaIgre + ". Pritisni Play.");
            }
            finally
            {
                podaci = null;
                EditorUtility.ClearProgressBar();
            }
        }

        // ---------- teksture ----------
        // Slika se čita direktno iz fajla, pa ne zavisi od podešavanja uvoza u ovoj verziji Unityja.
        static Texture2D Tekstura(string slika, string put)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(put);
            if (t != null) return t;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!ImageConversion.LoadImage(t, File.ReadAllBytes(slika))) throw new Exception("Slika nije učitana: " + slika);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            AssetDatabase.CreateAsset(t, put);
            return t;
        }

        static void PopraviSlojeve(string mapa)
        {
            string gen = mapa + "/Generisano/";
            foreach (var ime in new[] { "trava", "suma", "kamen", "sneg", "pesak", "polje", "put", "vulkan" })
            {
                var sloj = AssetDatabase.LoadAssetAtPath<TerrainLayer>(gen + "Sloj_" + ime + ".terrainlayer");
                if (sloj == null) continue;
                sloj.diffuseTexture = Tekstura(mapa + "/Teksture/" + ime + ".png", gen + "Tekstura_" + ime + ".asset");
                sloj.smoothness = 0f;
                EditorUtility.SetDirty(sloj);
            }
        }

        static Texture2D SlikaMape(bool druga)
        {
            if (!AssetDatabase.IsValidFolder(Izlaz)) AssetDatabase.CreateFolder(Koren, "Generisano");
            return Tekstura(Koren + (druga ? "/Podaci/mapa2.jpg" : "/Podaci/mapa1.jpg"), Izlaz + (druga ? "/SlikaMape2.asset" : "/SlikaMape1.asset"));
        }

        // Popravlja boje terena i sliku mape u otvorenoj sceni, bez pravljenja igre ispočetka.
        [MenuItem("Mapa/Popravi boje terena")]
        static void PopraviBoje()
        {
            if (Application.isPlaying) { Debug.LogWarning("Prvo zaustavi igru (Play), pa pokreni popravku."); return; }
            PopraviSlojeve("Assets/MapaSveta");
            PopraviSlojeve("Assets/MapaSveta2");
            var scena = EditorSceneManager.GetActiveScene();
            foreach (var go in scena.GetRootGameObjects())
            {
                var igra = go.GetComponent<Igra>();
                if (igra == null) continue;
                igra.slikaMape = SlikaMape(scena.path.Contains("FantasyWorld"));
                EditorUtility.SetDirty(igra);
                RenderSettings.fog = false;
                EditorSceneManager.MarkSceneDirty(scena);
            }
            AssetDatabase.SaveAssets();
            if (scena.path.StartsWith(Koren)) EditorSceneManager.SaveScene(scena);
            Debug.Log("Boje terena su popravljene.");
        }

        // ---------- modeli ----------
        static Sve Ucitaj()
        {
            var sve = JsonUtility.FromJson<Sve>(File.ReadAllText(Koren + "/Podaci/modeli.json"));
            byte[] b = File.ReadAllBytes(Koren + "/Podaci/modeli.bytes");
            podaci = new float[b.Length / 4];
            Buffer.BlockCopy(b, 0, podaci, 0, podaci.Length * 4);

            crtani = AssetDatabase.LoadAssetAtPath<Shader>(Koren + "/Crtani.shader");
            if (GraphicsSettings.currentRenderPipeline == null || crtani == null || !crtani.isSupported || ShaderUtil.ShaderHasError(crtani))
            {
                crtani = null;
                Debug.LogWarning("Crtani šejder ne radi u ovom projektu, pa se koriste obični materijali.");
            }

            if (!AssetDatabase.IsValidFolder(Izlaz)) AssetDatabase.CreateFolder(Koren, "Generisano");
            if (!AssetDatabase.IsValidFolder(Izlaz + "/Materijali")) AssetDatabase.CreateFolder(Izlaz, "Materijali");
            opis = new Dictionary<string, Mreza>();
            foreach (var m in sve.meshes) opis[m.name] = m;
            mreze = new Dictionary<string, Mesh>();
            materijali = new Dictionary<string, Material>();
            AssetDatabase.StartAssetEditing();
            try { foreach (var m in sve.meshes) foreach (var d in m.subs) Materijal(d.boja, d.vrsta); }
            finally { AssetDatabase.StopAssetEditing(); }

            // Sve mreže stoje u jednom fajlu, da folder ostane pregledan.
            string put = Izlaz + "/Mreze.asset";
            // Ako već postoje, koriste se iste, da scena sa druge mape ne izgubi modele.
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(put))
            {
                var stara = o as Mesh;
                if (stara != null) mreze[stara.name] = stara;
            }
            bool imaSve = mreze.ContainsKey("zamah");
            foreach (var m in sve.meshes) if (!mreze.ContainsKey(m.name)) imaSve = false;
            if (imaSve) return sve;
            mreze.Clear();
            AssetDatabase.DeleteAsset(put);
            Mesh prva = null;
            foreach (var m in sve.meshes)
            {
                var mesh = Mrezu(m);
                if (prva == null) { AssetDatabase.CreateAsset(mesh, put); prva = mesh; }
                else AssetDatabase.AddObjectToAsset(mesh, prva);
                mreze[m.name] = mesh;
            }
            var zamah = MrezaZamaha();
            AssetDatabase.AddObjectToAsset(zamah, prva);
            mreze["zamah"] = zamah;
            AssetDatabase.SaveAssets();
            return sve;
        }

        static Mesh Mrezu(Mreza m)
        {
            var v = new Vector3[m.n];
            var n = new Vector3[m.n];
            for (int i = 0, a = m.off, b = m.off + m.n * 3; i < m.n; i++, a += 3, b += 3)
            {
                v[i] = new Vector3(podaci[a], podaci[a + 1], podaci[a + 2]);
                n[i] = new Vector3(podaci[b], podaci[b + 1], podaci[b + 2]);
            }
            var mesh = new Mesh { name = m.name, indexFormat = m.n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = v;
            mesh.normals = n;
            mesh.subMeshCount = m.subs.Length;
            for (int s = 0, od = 0; s < m.subs.Length; od += m.subs[s].n, s++)
            {
                var t = new int[m.subs[s].n];
                for (int i = 0; i < t.Length; i++) t[i] = od + i;
                mesh.SetTriangles(t, s);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh MrezaZamaha()
        {
            const int N = 24;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.Lerp(-66f, 66f, i / (float)N) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float sirina = Mathf.Sin(i / (float)N * Mathf.PI);
                v.Add(d * Mathf.Lerp(2.1f, 1f, sirina));
                v.Add(d * 2.35f);
                if (i == 0) continue;
                int k = i * 2;
                t.AddRange(new[] { k - 2, k - 1, k, k, k - 1, k + 1, k, k - 1, k - 2, k + 1, k - 1, k });
            }
            var m = new Mesh { name = "zamah" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Material Materijal(string boja, string vrsta)
        {
            string kljuc = vrsta + "_" + boja.TrimStart('#');
            Material m;
            if (materijali.TryGetValue(kljuc, out m)) return m;
            string put = Izlaz + "/Materijali/" + kljuc + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(put);
            if (m != null) { materijali[kljuc] = m; return m; }
            Color c;
            ColorUtility.TryParseHtmlString(boja, out c);
            m = Novi(c, vrsta == "sjaj" ? 1f : 0f, vrsta == "zgrada");
            AssetDatabase.CreateAsset(m, put);
            materijali[kljuc] = m;
            return m;
        }

        static Material Novi(Color c, float sija, bool providi)
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            var m = crtani != null ? new Material(crtani)
                : rp != null && rp.defaultMaterial != null ? new Material(rp.defaultMaterial) : new Material(Shader.Find("Standard"));
            foreach (var p in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(p)) m.SetColor(p, c);
            foreach (var p in new[] { "_Smoothness", "_Glossiness" }) if (m.HasProperty(p)) m.SetFloat(p, 0.05f);
            if (m.HasProperty("_Sija")) m.SetFloat("_Sija", sija);
            if (m.HasProperty("_Providi")) m.SetFloat("_Providi", providi ? 1f : 0f);
            if (sija > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                m.SetColor("_EmissionColor", c * 1.5f);
            }
            m.enableInstancing = true;
            return m;
        }

        static Material Sacuvaj(Material m, string put)
        {
            var stari = AssetDatabase.LoadAssetAtPath<Material>(put);
            if (stari != null) return stari;
            AssetDatabase.CreateAsset(m, put);
            return m;
        }

        static Material[] Materijali(string mreza)
        {
            var d = opis[mreza].subs;
            var r = new Material[d.Length];
            for (int i = 0; i < r.Length; i++) r[i] = Materijal(d[i].boja, d[i].vrsta);
            return r;
        }

        static void Obuci(GameObject go, string mreza)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mreze[mreza];
            go.AddComponent<MeshRenderer>().sharedMaterials = Materijali(mreza);
        }

        static GameObject Prefab(Model m, Action<GameObject> dodaj)
        {
            string put = Izlaz + "/" + m.name + ".prefab";
            var stari = AssetDatabase.LoadAssetAtPath<GameObject>(put); // čuva tvoje izmene na prefabu
            if (stari != null && Array.TrueForAll(stari.GetComponentsInChildren<MeshFilter>(true), f => f.sharedMesh != null)) return stari;
            var delovi = new GameObject[m.nodes.Length];
            for (int i = 0; i < delovi.Length; i++)
            {
                var n = m.nodes[i];
                var go = delovi[i] = new GameObject(n.name);
                if (n.par >= 0) go.transform.SetParent(delovi[n.par].transform, false);
                go.transform.localPosition = new Vector3(n.x, n.y, n.z);
                go.transform.localRotation = new Quaternion(n.qx, n.qy, n.qz, n.qw);
                if (!string.IsNullOrEmpty(n.mesh)) Obuci(go, n.mesh);
            }
            delovi[0].name = m.name;
            if (dodaj != null) dodaj(delovi[0]);
            var p = PrefabUtility.SaveAsPrefabAsset(delovi[0], put);
            UnityEngine.Object.DestroyImmediate(delovi[0]);
            return p;
        }

        static void Osobine(GameObject go, string vrsta, float zivot, float steta, float brzina, float domet, float velicina, int iskustvo)
        {
            var n = go.AddComponent<Neprijatelj>();
            n.vrsta = vrsta; n.zivot = zivot; n.steta = steta; n.brzina = brzina; n.domet = domet; n.velicina = velicina; n.iskustvo = iskustvo;
        }

        // ---------- scena ----------
        static void Postavi(Sve sve, string mapa, bool druga)
        {
            var svet = JsonUtility.FromJson<MapaJ>(File.ReadAllText(mapa + "/Podaci/mapa.json"));
            var prefabi = new Dictionary<string, GameObject>();
            foreach (var m in sve.prefabs)
                prefabi[m.name] = Prefab(m, go =>
                {
                    switch (m.name)
                    {
                        case "neprijatelj_goblin": Osobine(go, "goblin", 36f, 8f, 4.1f, 1.7f, 1f, 1); break;
                        case "neprijatelj_slime": Osobine(go, "slime", 26f, 6f, 2.7f, 1.5f, 1f, 1); break;
                        case "neprijatelj_wolf": Osobine(go, "wolf", 44f, 10f, 6f, 1.9f, 1f, 1); break;
                        case "neprijatelj_imp": Osobine(go, "imp", 62f, 13f, 4.6f, 1.8f, 1.25f, 2); break;
                        case "neprijatelj_troll": Osobine(go, "troll", 170f, 24f, 2.9f, 3.1f, 2.1f, 4); break;
                    }
                });

            Terrain teren = null;
            Camera kam = null;
            Light sunce = null;
            foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (teren == null) teren = go.GetComponentInChildren<Terrain>();
                if (kam == null) kam = go.GetComponentInChildren<Camera>();
                if (sunce == null) sunce = go.GetComponentInChildren<Light>();
            }
            if (teren == null) throw new Exception("U sceni nema terena. Prvo pokreni Mapa > Napravi svet.");

            // Reke, jezero i lava dobijaju kolajdere na sloju Water, samo za merenje nivoa vode.
            foreach (var t in teren.transform.root.GetComponentsInChildren<Transform>())
            {
                if (t.parent == null) continue;
                if (t.parent.name == "Voda i lava" && t.name != "More" || t.parent.name == "Posebna mesta" && t.name != "Magična barijera")
                {
                    if (t.parent.name == "Voda i lava") t.gameObject.layer = 4;
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf != null && t.GetComponent<Collider>() == null) t.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
            PopraviSlojeve(mapa);
            SrediDrvece(mapa, teren);

            var gradovi = new GameObject("Gradovi i mostovi").transform;
            foreach (var z in druga ? sve.zgrade2 : sve.zgrade1)
            {
                var go = new GameObject(z.naziv);
                go.transform.SetParent(gradovi, false);
                go.transform.position = new Vector3(z.x, 0f, z.z);
                Obuci(go, z.mesh);
                go.AddComponent<MeshCollider>().sharedMesh = mreze[z.mesh];
            }

            var mesta = new List<Igra.Mesto>();
            foreach (var l in svet.lokacije)
                mesta.Add(new Igra.Mesto { naziv = l.naziv, polozaj = new Vector3(l.x, l.y, l.z), velicina = new Vector2(l.rx, l.rz) });

            // lik
            var lik = new GameObject("Igrac");
            lik.layer = 2;
            lik.tag = "Player";
            var cc = lik.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.93f, 0f);
            cc.slopeLimit = 52f;
            cc.stepOffset = 0.5f;
            cc.skinWidth = 0.05f;
            var igrac = lik.AddComponent<Igrac>();
            igrac.likovi = new GameObject[8];
            igrac.macevi = new GameObject[12];
            string[] linije = { "beige", "blue", "low" };
            for (int s = 0; s < 3; s++)
                for (int r = 0; r < 4; r++)
                {
                    if (s < 2) igrac.likovi[s * 4 + r] = prefabi["junak_" + linije[s] + "_" + r];
                    igrac.macevi[s * 4 + r] = prefabi["mac_" + linije[s] + "_" + r];
                }
            var zamah = new GameObject("Zamah");
            zamah.transform.SetParent(lik.transform, false);
            zamah.transform.localPosition = new Vector3(0f, 1.12f, 0f);
            zamah.AddComponent<MeshFilter>().sharedMesh = mreze["zamah"];
            var zr = zamah.AddComponent<MeshRenderer>();
            zr.sharedMaterial = Providan();
            zr.shadowCastingMode = ShadowCastingMode.Off;
            zamah.SetActive(false);
            igrac.zamah = zamah;

            // početak
            string pocetak = druga ? "Sveto drvo" : "Šumska planina";
            var start = mesta.Find(m => m.naziv == pocetak);
            var p = start.polozaj + new Vector3(0f, 0f, druga ? -62f : -330f);
            p.y = teren.SampleHeight(p) + teren.transform.position.y + 0.2f;
            lik.transform.position = p;

            // kamera i svetlo
            if (kam == null) { kam = new GameObject("Main Camera").AddComponent<Camera>(); kam.gameObject.AddComponent<AudioListener>(); }
            kam.tag = "MainCamera";
            kam.fieldOfView = 45f;
            kam.nearClipPlane = 0.3f;
            kam.farClipPlane = 4000f;
            var prati = kam.gameObject.AddComponent<KameraPrati>();
            kam.transform.rotation = Quaternion.Euler(53f, 35f, 0f);
            kam.transform.position = p + Vector3.up - kam.transform.forward * 17f;
            if (sunce != null)
            {
                sunce.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
                sunce.color = new Color(1f, 0.95f, 0.85f);
                sunce.intensity = 1.25f;
                sunce.shadows = LightShadows.Soft;
            }
            RenderSettings.fog = false; // u igri je uključuje Igra, da Scene prozor ostane pregledan
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.66f, 0.82f, 0.9f);
            RenderSettings.fogStartDistance = 350f;
            RenderSettings.fogEndDistance = 2600f;

            // vođa igre
            var igra = new GameObject("Igra").AddComponent<Igra>();
            igra.teren = teren;
            igra.igrac = igrac;
            igra.kamera = prati;
            igra.more = svet.more;
            igra.vrste = new[] { prefabi["neprijatelj_goblin"], prefabi["neprijatelj_slime"], prefabi["neprijatelj_wolf"], prefabi["neprijatelj_imp"], prefabi["neprijatelj_troll"] };
            igra.mesta = mesta.ToArray();
            igra.slikaMape = SlikaMape(druga);
            igra.bljesak = Sacuvaj(Novi(Color.white, 1f, false), Izlaz + "/Materijali/Bljesak.mat");
            igra.ukrasi = new[] { mreze["ukras_0"], mreze["ukras_1"], mreze["ukras_2"] };
            igra.ukrasBrojMaterijala = new int[3];
            var um = new List<Material>();
            for (int i = 0; i < 3; i++)
            {
                var niz = Materijali("ukras_" + i);
                igra.ukrasBrojMaterijala[i] = niz.Length;
                um.AddRange(niz);
            }
            igra.ukrasMaterijali = um.ToArray();
            NapraviLikove.Primeni(igra);
            Selection.activeGameObject = lik;
        }

        static void SrediDrvece(string mapa, Terrain teren)
        {
            foreach (var ime in new[] { "Bor", "Hrast" })
            {
                string put = mapa + "/Generisano/" + ime + ".prefab";
                if (!File.Exists(put)) continue;
                var go = PrefabUtility.LoadPrefabContents(put);
                if (go.GetComponent<CapsuleCollider>() == null)
                {
                    var c = go.AddComponent<CapsuleCollider>();
                    c.radius = 0.45f;
                    c.height = 5f;
                    c.center = new Vector3(0f, 2f, 0f);
                    PrefabUtility.SaveAsPrefabAsset(go, put);
                }
                PrefabUtility.UnloadPrefabContents(go);
            }
            if (crtani != null)
                foreach (var ime in new[] { "Stablo", "KrosnjaBor", "KrosnjaHrast", "SvetoStablo", "SvetaKrosnja", "KristalStena", "Kristal" })
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(mapa + "/Generisano/" + ime + ".mat");
                    if (m == null) continue;
                    var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.gray;
                    m.shader = crtani;
                    m.SetColor("_BaseColor", c);
                    m.SetFloat("_Providi", 1f);
                    m.SetFloat("_Sija", ime == "Kristal" ? 0.7f : ime.StartsWith("Svet") ? 0.35f : 0f);
                    m.enableInstancing = true;
                    EditorUtility.SetDirty(m);
                }
            teren.terrainData.RefreshPrototypes();
            teren.Flush();
        }

        static Material Providan()
        {
            var stari = crtani;
            crtani = null;
            var m = Novi(new Color(1f, 0.97f, 0.85f, 0.5f), 0.6f, false);
            crtani = stari;
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 3f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 5f);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", 10f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = 3000;
            return Sacuvaj(m, Izlaz + "/Materijali/Zamah.mat");
        }

        static void DodajUBuild(string scena)
        {
            var l = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (l.Exists(s => s.path == scena)) return;
            l.Insert(0, new EditorBuildSettingsScene(scena, true));
            EditorBuildSettings.scenes = l.ToArray();
        }
    }
}
