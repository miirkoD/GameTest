using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SlimeIgra
{
    // Meni: Mapa > Ubaci nove likove
    // Od FBX modela pravi prefabe sa skeletom i animacijama i stavlja ih u igru.
    public static class NapraviLikove
    {
        const string Ulaz = "Assets/SlimeIgra/Likovi/";
        const string Izlaz = "Assets/SlimeIgra/Likovi/Prefabi";

        static Shader sejder;
        static Dictionary<string, Material> materijali;

        [MenuItem("Mapa/Ubaci nove likove")]
        static void Meni()
        {
            if (Application.isPlaying) { Debug.LogWarning("Prvo zaustavi igru (Play)."); return; }
            var scena = EditorSceneManager.GetActiveScene();
            Igra igra = null;
            foreach (var go in scena.GetRootGameObjects()) if (igra == null) igra = go.GetComponent<Igra>();
            if (igra == null) { Debug.LogWarning("Otvori scenu igre (Assets/SlimeIgra/Igra_FantasyWorld), pa pokušaj ponovo."); return; }
            if (!Primeni(igra)) return;
            EditorSceneManager.MarkSceneDirty(scena);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scena);
            Debug.Log("Novi likovi su u igri.");
        }

        // Samo vuk, ostali likovi se ne diraju.
        [MenuItem("Mapa/Ubaci vukove")]
        static void MeniVuk()
        {
            if (Application.isPlaying) { Debug.LogWarning("Prvo zaustavi igru (Play)."); return; }
            var scena = EditorSceneManager.GetActiveScene();
            Igra igra = null;
            foreach (var go in scena.GetRootGameObjects()) if (igra == null) igra = go.GetComponent<Igra>();
            if (igra == null || !File.Exists(Ulaz + "VukUki.fbx")) { Debug.LogWarning("Otvori scenu igre, pa pokušaj ponovo."); return; }
            sejder = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SlimeIgra/CrtaniLik.shader");
            materijali = new Dictionary<string, Material>();
            UkiVuk(igra);
            EditorUtility.SetDirty(igra);
            EditorSceneManager.MarkSceneDirty(scena);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scena);
            Debug.Log("Vukovi su u igri.");
        }

        static void UkiVuk(Igra igra)
        {
            var stari = igra.vrste[2].GetComponent<Neprijatelj>();
            igra.vrste[2] = Prefab("VukUki", "VukUki", Uvezi("VukUki", 6), ime =>
            {
                int t = ime.IndexOf('.');
                if (t > 0) ime = ime.Substring(0, t);
                switch (ime)
                {
                    case "UkiVukTamno": return Mat(ime, null, new Color(0.13f, 0.12f, 0.14f), 0f);
                    case "UkiKost": return Mat(ime, null, new Color(0.90f, 0.87f, 0.77f), 0f);
                    case "UkiVukUsta": return Mat(ime, null, new Color(0.42f, 0.13f, 0.15f), 0f);
                    case "UkiVukJezik": return Mat(ime, null, new Color(0.80f, 0.38f, 0.40f), 0f);
                }
                return Mat(ime, ime, Color.white, 0f);
            }, go => Prepisi(stari, go.AddComponent<Neprijatelj>()));
            foreach (var m in materijali) if (m.Key.StartsWith("UkiVuk")) { m.Value.SetFloat("_Kontura", m.Key == "UkiVuk" ? 0.008f : 0.004f); EditorUtility.SetDirty(m.Value); }
        }

        public static bool Primeni(Igra igra)
        {
            if (!File.Exists(Ulaz + "Vitez_0.fbx") || !File.Exists(Ulaz + "Goblin.fbx")) return false;
            sejder = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SlimeIgra/CrtaniLik.shader");
            if (sejder == null || ShaderUtil.ShaderHasError(sejder)) { Debug.LogError("Šejder CrtaniLik ima grešku."); return false; }
            if (!AssetDatabase.IsValidFolder(Izlaz)) AssetDatabase.CreateFolder(Ulaz.TrimEnd('/'), "Prefabi");
            materijali = new Dictionary<string, Material>();

            var likovi = new GameObject[8];
            for (int r = 0; r < 4; r++)
            {
                var kontroler = Uvezi("Vitez_" + r);
                for (int l = 0; l < 2; l++)
                {
                    string p = l == 0 ? "" : "P";
                    int rang = r;
                    likovi[l * 4 + r] = Prefab("Vitez_" + r, "Vitez" + p + "_" + r, kontroler, ime => MaterijalViteza(ime, p, rang), null);
                }
            }
            igra.igrac.likovi = likovi;
            if (File.Exists(Ulaz + "StitRuka.fbx")) igra.igrac.stitovi = new[] { Stit(""), Stit("P") };
            igra.igrac.trajanjeUdarca = 0.55f;
            EditorUtility.SetDirty(igra.igrac);

            var kg = Uvezi("Goblin");
            if (File.Exists(Ulaz + "GoblinUki.fbx")) UkiGoblin(igra);
            else Zameni(igra, 0, "Goblin", kg, "GoblinKoza");
            if (File.Exists(Ulaz + "SluzB.fbx")) UkiSluz(igra);
            if (File.Exists(Ulaz + "VukUki.fbx")) UkiVuk(igra);
            Zameni(igra, 3, "Demon", kg, "DemonKoza");
            Zameni(igra, 4, "Trol", kg, "TrolKoza");
            EditorUtility.SetDirty(igra);
            return true;
        }

        // Uki stil: goblin i sluz B po crtežima iz Figme.
        static void UkiGoblin(Igra igra)
        {
            var stari = igra.vrste[0].GetComponent<Neprijatelj>();
            igra.vrste[0] = Prefab("GoblinUki", "GoblinUki", Uvezi("GoblinUki"), ime =>
            {
                int t = ime.IndexOf('.');
                if (t > 0) ime = ime.Substring(0, t);
                switch (ime)
                {
                    case "UkiKoza": return Mat(ime, null, new Color(0.50f, 0.63f, 0.27f), 0f);
                    case "UkiKonopac": return Mat(ime, null, new Color(0.56f, 0.43f, 0.24f), 0f);
                    case "UkiKost": return Mat(ime, null, new Color(0.90f, 0.87f, 0.77f), 0f);
                    case "UkiKamen": return Mat(ime, null, new Color(0.74f, 0.69f, 0.61f), 0f);
                    case "UkiKoncic": return Mat(ime, null, new Color(0.33f, 0.20f, 0.12f), 0f);
                    case "UkiTamno": return Mat(ime, null, new Color(0.16f, 0.13f, 0.11f), 0f);
                }
                return Mat(ime, ime, Color.white, 0f);
            }, go => Prepisi(stari, go.AddComponent<Neprijatelj>()));
            foreach (var m in materijali) if (m.Key.StartsWith("Uki")) { m.Value.SetFloat("_Kontura", 0.009f); EditorUtility.SetDirty(m.Value); }
        }

        static void UkiSluz(Igra igra)
        {
            var u = (ModelImporter)AssetImporter.GetAtPath(Ulaz + "SluzB.fbx");
            u.animationType = ModelImporterAnimationType.None;
            u.importAnimation = false;
            u.preserveHierarchy = true;
            u.SaveAndReimport();
            var stari = igra.vrste[1].GetComponent<Neprijatelj>();
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Ulaz + "SluzB.fbx"));
            go.name = "SluzB";
            var a = go.GetComponent<Animator>();
            if (a != null) UnityEngine.Object.DestroyImmediate(a);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterials;
                for (int i = 0; i < m.Length; i++)
                {
                    string ime = m[i] != null ? m[i].name : "";
                    m[i] = ime.StartsWith("SluzRuka") ? MatSluz("SluzRuka", false) : ime.StartsWith("Sluz") ? MatSluz("SluzTelo", true)
                        : ime.StartsWith("PecurkaStapka") ? Mat("PecurkaStapka", "PecurkaStapka", Color.white, 0f) : Mat("Pecurka", "Pecurka", Color.white, 0.12f);
                }
                r.sharedMaterials = m;
            }
            Prepisi(stari, go.AddComponent<Neprijatelj>());
            igra.vrste[1] = PrefabUtility.SaveAsPrefabAsset(go, Izlaz + "/SluzB.prefab");
            UnityEngine.Object.DestroyImmediate(go);
        }

        static Material MatSluz(string ime, bool telo)
        {
            string put = Izlaz + "/" + ime + ".mat";
            var s = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SlimeIgra/CrtaniSluz.shader");
            if (s == null || ShaderUtil.ShaderHasError(s)) Debug.LogError("Šejder CrtaniSluz ima grešku.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(put);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, put); }
            if (telo) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Ulaz + "SluzLice.png"));
            m.SetFloat("_Kristal", telo ? 1f : 0f);
            m.SetFloat("_Visina", telo ? 0.616f : 0.14f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject Stit(string p)
        {
            var u = (ModelImporter)AssetImporter.GetAtPath(Ulaz + "StitRuka.fbx");
            u.animationType = ModelImporterAnimationType.None;
            u.importAnimation = false;
            u.SaveAndReimport();
            var koren = new GameObject("StitRuka" + p);
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Ulaz + "StitRuka.fbx"), koren.transform);
            go.name = "Stit";
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = Array.ConvertAll(r.sharedMaterials, m => { string n = m != null ? m.name : ""; int t = n.IndexOf('.'); return MaterijalViteza(t > 0 ? n.Substring(0, t) : n, p, 0); });
            var pf = PrefabUtility.SaveAsPrefabAsset(koren, Izlaz + "/StitRuka" + p + ".prefab");
            UnityEngine.Object.DestroyImmediate(koren);
            return pf;
        }

        static void Prepisi(Neprijatelj od, Neprijatelj n)
        {
            n.vrsta = od.vrsta; n.zivot = od.zivot; n.steta = od.steta; n.brzina = od.brzina;
            n.domet = od.domet; n.velicina = od.velicina; n.iskustvo = od.iskustvo;
        }

        static void Zameni(Igra igra, int i, string ime, AnimatorController kontroler, string koza)
        {
            var stari = igra.vrste[i].GetComponent<Neprijatelj>();
            igra.vrste[i] = Prefab("Goblin", ime, kontroler,
                m => m == "GoblinKoza" ? Mat(koza, koza, Color.white, 0f)
                    : m == "Siljci" ? Mat("Siljci", null, new Color(0.62f, 0.62f, 0.6f), 0f)
                    : Mat(m, m, Color.white, m == "GoblinOci" ? 0.6f : 0f),
                go =>
                {
                    var n = go.AddComponent<Neprijatelj>();
                    n.vrsta = stari.vrsta; n.zivot = stari.zivot; n.steta = stari.steta; n.brzina = stari.brzina;
                    n.domet = stari.domet; n.velicina = stari.velicina; n.iskustvo = stari.iskustvo;
                });
        }

        static Material MaterijalViteza(string ime, string p, int rang)
        {
            switch (ime)
            {
                case "Odeca": return Mat("Odeca" + p + "_" + rang, "Odeca" + p + "_" + rang, Color.white, 0f);
                case "Plast": return Mat("Plast" + p + "_" + rang, "Plast" + p + "_" + rang, Color.white, 0f);
                case "Kosa": return rang == 3 ? Mat("KosaTamna", "KosaTamna", Color.white, 0f) : Mat("Kosa", "Kosa", Color.white, 0f);
                case "Oci": return Mat("Oci", "Oci", Color.white, 0.45f);
                case "Koza": return Mat("Koza", "Koza", Color.white, 0f);
                case "StitDrvo": return Mat("StitDrvo", "Stit", p == "" ? Color.white : new Color(0.62f, 0.68f, 0.85f), 0f);
                case "Obrve": return Mat("Obrve", null, rang == 3 ? new Color(0.1f, 0.08f, 0.08f) : new Color(0.24f, 0.14f, 0.09f), 0f, rang == 3 ? "T" : "");
                case "Gvozdje": return Mat("Gvozdje", null, new Color(0.5f, 0.53f, 0.58f), 0f);
                case "Koza2": return Mat("StitKoza", null, new Color(0.33f, 0.21f, 0.15f), 0f);
                case "Bros":
                    Color[] bez = { new Color(0.75f, 0.55f, 0.22f), new Color(0.8f, 0.6f, 0.25f), new Color(0.9f, 0.7f, 0.22f), new Color(0.6f, 0.15f, 0.18f) };
                    Color[] plavi = { new Color(0.6f, 0.64f, 0.7f), new Color(0.55f, 0.62f, 0.72f), new Color(0.34f, 0.78f, 0.95f), new Color(0.56f, 0.32f, 0.9f) };
                    return Mat("Bros" + p + "_" + rang, null, (p == "" ? bez : plavi)[rang], 0.1f);
            }
            return Mat("Ostalo", null, Color.gray, 0f);
        }

        static Material Mat(string ime, string slika, Color boja, float sija, string dodatak = "")
        {
            ime += dodatak;
            Material m;
            if (materijali.TryGetValue(ime, out m)) return m;
            string put = Izlaz + "/" + ime + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(put);
            if (m == null)
            {
                m = new Material(sejder);
                m.SetColor("_BaseColor", boja);
                m.SetFloat("_Sija", sija);
                AssetDatabase.CreateAsset(m, put);
            }
            else if (slika == null) { m.SetColor("_BaseColor", boja); EditorUtility.SetDirty(m); }
            if (slika != null)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Ulaz + slika + ".png");
                if (t == null) Debug.LogError("Nema slike " + slika);
                m.SetTexture("_BaseMap", t);
                EditorUtility.SetDirty(m);
            }
            materijali[ime] = m;
            return m;
        }

        static AnimatorController Uvezi(string model, int najmanje = 12)
        {
            string put = Ulaz + model + ".fbx";
            var u = (ModelImporter)AssetImporter.GetAtPath(put);
            u.animationType = ModelImporterAnimationType.Generic;
            u.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            u.importAnimation = true;
            u.importCameras = false;
            u.importLights = false;
            var klipovi = u.defaultClipAnimations;
            foreach (var k in klipovi)
            {
                k.name = k.name.Substring(k.name.LastIndexOf('|') + 1);
                k.loopTime = k.name.EndsWith("_Loop");
            }
            u.clipAnimations = klipovi;
            u.SaveAndReimport();

            string kp = Izlaz + "/" + model + ".controller";
            // Isti fajl se puni iznova. Kad se obriše i napravi nov, likovi izgube vezu sa animacijama.
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(kp);
            if (c == null) c = AnimatorController.CreateAnimatorControllerAtPath(kp);
            var masina = c.layers[0].stateMachine;
            foreach (var staro in masina.states) masina.RemoveState(staro.state);
            int broj = 0;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(put))
            {
                var klip = o as AnimationClip;
                if (klip == null || klip.name.StartsWith("__preview")) continue;
                var s = masina.AddState(klip.name);
                s.motion = klip;
                if (klip.name == "Idle_Loop") masina.defaultState = s;
                broj++;
            }
            if (broj < najmanje) Debug.LogWarning(model + ": pronađeno samo " + broj + " animacija.");
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return c;
        }

        static GameObject Prefab(string model, string ime, AnimatorController kontroler, Func<string, Material> mat, Action<GameObject> dodaj)
        {
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Ulaz + model + ".fbx"));
            go.name = ime;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterials;
                for (int i = 0; i < m.Length; i++) m[i] = mat(m[i] != null ? m[i].name : "");
                r.sharedMaterials = m;
                var koza = r as SkinnedMeshRenderer;
                if (koza != null) koza.updateWhenOffscreen = true;
            }
            var a = go.GetComponent<Animator>();
            if (a == null) a = go.AddComponent<Animator>();
            a.runtimeAnimatorController = kontroler;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (dodaj != null) dodaj(go);
            string put = Izlaz + "/" + ime + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(go, put);
            UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.ImportAsset(put, ImportAssetOptions.ForceUpdate);
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(put);
            if (p.GetComponent<Animator>().runtimeAnimatorController == null) Debug.LogError(ime + " nema animacije.");
            return p;
        }
    }
}
