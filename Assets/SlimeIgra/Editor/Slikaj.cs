using System.IO;
using UnityEditor;
using UnityEngine;

namespace SlimeIgra
{
    // Pomoćni alat: slike likova izbliza i igra koja radi dok je Unity u pozadini.
    public static class Slikaj
    {
        const string Folder = "Slike"; // u folderu projekta, pored Assets

        [MenuItem("Mapa/Alati/Slikaj likove")]
        static void Likovi()
        {
            Directory.CreateDirectory(Folder);
            bool asinhrono = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var igrac = Object.FindAnyObjectByType<Igrac>();
            string[] imena = { "Vitez_0", "Vitez_1", "Vitez_2", "Vitez_3", "VitezP_0", "VitezP_1", "VitezP_2", "VitezP_3", "Goblin", "Demon", "Trol" };
            var baza = new Vector3(3000f, 900f, 3000f);
            var koren = new GameObject("PrivremenoZaSliku");
            try
            {
                for (int i = 0; i < imena.Length; i++)
                {
                    var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SlimeIgra/Likovi/Prefabi/" + imena[i] + ".prefab");
                    if (p == null) { Debug.LogError("Nema prefaba " + imena[i]); continue; }
                    var go = Object.Instantiate(p, koren.transform);
                    go.transform.position = baza + Vector3.right * (i * 1.6f);
                    go.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
                    string fbx = i < 8 ? "Vitez_" + i % 4 : "Goblin", klip = i % 4 == 1 ? "Jog_Fwd_Loop" : i % 4 == 2 ? "Sword_Attack" : "Idle_Loop";
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/SlimeIgra/Likovi/" + fbx + ".fbx"))
                        if (o is AnimationClip && o.name == klip) ((AnimationClip)o).SampleAnimation(go, klip == "Sword_Attack" ? 0.75f : 0.25f);
                    if (i >= 8) continue;
                    foreach (var t in go.GetComponentsInChildren<Transform>())
                        if (t.name == "mac_r")
                        {
                            var m = Object.Instantiate(igrac.macevi[i], t);
                            m.transform.localPosition = Vector3.zero;
                            m.transform.localRotation = Quaternion.identity;
                            m.transform.localScale = Vector3.one * (igrac.velicinaMaca / t.lossyScale.x);
                        }
                }
                var kam = new GameObject("Kamera").AddComponent<Camera>();
                kam.transform.SetParent(koren.transform);
                kam.clearFlags = CameraClearFlags.SolidColor;
                kam.backgroundColor = new Color(0.72f, 0.78f, 0.8f);
                kam.fieldOfView = 26f;
                kam.farClipPlane = 60f;
                Snimi(kam, baza + new Vector3(2.4f, 1.9f, -13f), baza + new Vector3(2.4f, 0.95f, 0f), 1800, 700, "likovi_bez.png");
                Snimi(kam, baza + new Vector3(8.8f, 1.9f, -13f), baza + new Vector3(8.8f, 0.95f, 0f), 1800, 700, "likovi_plavi.png");
                Snimi(kam, baza + new Vector3(14.4f, 1.6f, -10f), baza + new Vector3(14.4f, 0.75f, 0f), 1800, 700, "goblini.png");
                Snimi(kam, baza + new Vector3(0.6f, 1.75f, -3.6f), baza + new Vector3(0.05f, 1.35f, 0f), 1000, 1000, "vitez_lice.png");
                foreach (var t in koren.GetComponentsInChildren<Neprijatelj>()) t.gameObject.SetActive(false);
                for (int i = 0; i < 6; i++)
                {
                    bool sluz = i >= 3;
                    var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SlimeIgra/Likovi/Prefabi/" + (sluz ? "SluzB" : "GoblinUki") + ".prefab");
                    if (p == null) continue;
                    var go = Object.Instantiate(p, koren.transform);
                    go.transform.position = baza + new Vector3(i * 1.25f, 0f, 30f);
                    go.transform.rotation = Quaternion.Euler(0f, i % 3 == 0 ? 180f : i % 3 == 1 ? 145f : sluz ? 90f : 200f, 0f);
                    if (!sluz)
                        foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/SlimeIgra/Likovi/GoblinUki.fbx"))
                            if (o is AnimationClip && o.name == (i == 2 ? "Sword_Attack" : "Idle_Loop")) ((AnimationClip)o).SampleAnimation(go, i == 2 ? 0.6f : 0.25f);
                }
                Snimi(kam, baza + new Vector3(3.1f, 1.5f, 13f), baza + new Vector3(3.1f, 0.62f, 30f), 1800, 480, "uki.png");
                Snimi(kam, baza + new Vector3(5f, 1.5f, 26.4f), baza + new Vector3(5f, 0.42f, 30f), 1200, 700, "uki_sluz.png");
                Snimi(kam, baza + new Vector3(0.62f, 1.35f, 26.8f), baza + new Vector3(0.62f, 0.95f, 30f), 1200, 700, "uki_goblin.png");
                Debug.Log("Slike su u folderu " + Path.GetFullPath(Folder));
            }
            finally
            {
                Object.DestroyImmediate(koren);
                ShaderUtil.allowAsyncCompilation = asinhrono;
            }
        }

        // Dok igra radi: vitez udari jednom, a alat ga slika osam puta tokom udarca.
        [MenuItem("Mapa/Alati/Slikaj udarac")]
        static void Udarac()
        {
            var igrac = Object.FindAnyObjectByType<Igrac>();
            if (!Application.isPlaying || igrac == null) { Debug.LogWarning("Prvo pokreni igru (Play)."); return; }
            Directory.CreateDirectory(Folder);
            Application.runInBackground = true;
            var kam = new GameObject("KameraZaUdarac").AddComponent<Camera>();
            kam.enabled = false;
            kam.fieldOfView = 32f;
            float pocetak = Time.time;
            int broj = 0;
            Unos.Proba = true;
            EditorApplication.CallbackFunction korak = null;
            korak = () =>
            {
                if (!Application.isPlaying || igrac == null) { Unos.Proba = false; EditorApplication.update -= korak; return; }
                if (Time.time < pocetak + 0.02f + broj * 0.075f) return;
                if (broj > 0) Unos.Proba = false;
                var t = igrac.transform;
                Snimi(kam, t.position + t.forward * 4.2f + t.right * -3f + Vector3.up * 2.1f, t.position + Vector3.up * 1f, 480, 480, "udarac_" + broj + ".png");
                broj++;
                if (broj < 9) return;
                EditorApplication.update -= korak;
                Object.Destroy(kam.gameObject);
                Debug.Log("Udarac je slikan.");
            };
            EditorApplication.update += korak;
        }

        // Dok igra radi: hod, trk, skok i vrtlog, po tri slike.
        [MenuItem("Mapa/Alati/Slikaj kretanje")]
        static void Kretanje()
        {
            var igrac = Object.FindAnyObjectByType<Igrac>();
            if (!Application.isPlaying || igrac == null) { Debug.LogWarning("Prvo pokreni igru (Play)."); return; }
            Directory.CreateDirectory(Folder);
            Application.runInBackground = true;
            var kam = new GameObject("KameraZaKretanje").AddComponent<Camera>();
            kam.enabled = false;
            kam.fieldOfView = 34f;
            float pocetak = Time.time;
            int broj = 0;
            EditorApplication.CallbackFunction korak = null;
            korak = () =>
            {
                bool kraj = !Application.isPlaying || igrac == null || broj >= 12;
                float t = Time.time - pocetak;
                int faza = Mathf.Min(3, (int)t);
                Unos.ProbaKretanje = !kraj && faza < 3 ? new Vector2(0.7f, 0.7f) * (faza == 0 ? 0.6f : 1f) : Vector2.zero;
                Unos.ProbaTrci = !kraj && faza == 1;
                Unos.ProbaDugme = kraj || t - faza > 0.2f ? -1 : faza == 2 ? (int)Dugme.Skok : faza == 3 ? (int)Dugme.Vrtlog : -1;
                if (kraj)
                {
                    EditorApplication.update -= korak;
                    if (kam != null) Object.Destroy(kam.gameObject);
                    Debug.Log("Kretanje je slikano.");
                    return;
                }
                if (t < broj / 3 + (broj / 3 == 3 ? 0.15f : 0.35f) + broj % 3 * 0.14f) return;
                var p = igrac.transform.position;
                Snimi(kam, p + new Vector3(3f, 1.9f, -4f), p + Vector3.up * 0.95f, 420, 420, "kretanje_" + broj + ".png");
                broj++;
            };
            EditorApplication.update += korak;
        }

        // Dok igra radi: slike iz kamere igre sa nekoliko mesta na mapi.
        [MenuItem("Mapa/Alati/Slikaj mapu")]
        static void Mapa()
        {
            Obidji("mapa_", new[] { new Vector3(3363.5f, 0f, 3092.2f), new Vector3(3363.5f, 0f, 3092.2f), new Vector3(3440f, 0f, 3010f), new Vector3(3363f, 0f, 3125f), new Vector3(2468f, 0f, 3252f), new Vector3(3060f, 0f, 4585f), new Vector3(3895f, 0f, 2640f), new Vector3(3000f, 0f, 2700f) });
        }

        // Dok igra radi: vitez diže štit, vuk ga ujede, pa štit ide na leđa.
        [MenuItem("Mapa/Alati/Slikaj štit")]
        static void Stit()
        {
            var igra = Igra.I;
            if (!Application.isPlaying || igra == null) { Debug.LogWarning("Prvo pokreni igru (Play)."); return; }
            Directory.CreateDirectory(Folder);
            Application.runInBackground = true;
            var kam = new GameObject("KameraZaStit").AddComponent<Camera>();
            kam.enabled = false;
            kam.fieldOfView = 32f;
            igra.sledeciStop = true;
            foreach (var n in igra.neprijatelji) Object.Destroy(n.gameObject);
            igra.neprijatelji.Clear();
            igra.kamera.okret = 0f;
            igra.igrac.Izleci(999f);
            var t = igra.igrac.transform;
            float pocetak = Time.time + 0.4f, zivot = 0f, posle = 0f;
            int broj = 0, rang = 0;
            EditorApplication.CallbackFunction korak = null;
            korak = () =>
            {
                if (!Application.isPlaying) { Unos.ProbaStit = false; EditorApplication.update -= korak; return; }
                float s = Time.time - pocetak;
                if (s < 0f) return;
                Unos.ProbaStit = s < 2.6f;
                if (broj == 6 && igra.neprijatelji.Count == 0 && rang == 0)
                {
                    zivot = igra.igrac.Zivot;
                    var p = t.position + t.forward * 7f;
                    p.y = igra.Visina(p);
                    igra.neprijatelji.Add(Object.Instantiate(igra.vrste[2], p, Quaternion.identity).GetComponent<Neprijatelj>());
                }
                float[] kad = { 0f, 0.05f, 0.1f, 0.16f, 0.3f, 0.5f, 1.5f, 1.9f, 2.2f, 2.65f, 2.75f, 3f };
                if (broj < kad.Length)
                {
                    if (s < kad[broj]) return;
                    bool iza = broj == 5 || broj == 11;
                    Snimi(kam, t.position + t.forward * (iza ? -3.4f : 3.6f) + t.right * -2.2f + Vector3.up * 1.7f, t.position + Vector3.up * 0.95f, 480, 480, "stit_" + (rang * 12 + broj) + ".png");
                    broj++;
                    return;
                }
                if (rang == 0) posle = igra.igrac.Zivot;
                foreach (var n in igra.neprijatelji) Object.Destroy(n.gameObject);
                igra.neprijatelji.Clear();
                rang++;
                broj = 0;
                pocetak = Time.time + 0.6f;
                if (rang == 1) { igra.igrac.Evoluiraj(1); return; }
                if (rang == 2) { igra.igrac.Evoluiraj(2); return; }
                Unos.ProbaStit = false;
                igra.igrac.Evoluiraj(0);
                igra.sledeciStop = false;
                EditorApplication.update -= korak;
                Object.Destroy(kam.gameObject);
                Debug.Log("Štit je slikan. Život pre ujeda " + zivot.ToString("0.0") + ", posle " + posle.ToString("0.0"));
            };
            EditorApplication.update += korak;
        }

        const string SamVuk = "SlikajVukaSam";

        // Ako igra ne radi, alat je sam pokrene, slika vuka i ugasi je.
        [InitializeOnLoadMethod]
        static void CekajIgru()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SamVuk, false)) return;
                Application.runInBackground = true;
                EditorApplication.CallbackFunction cekaj = null;
                cekaj = () =>
                {
                    if (!Application.isPlaying) { EditorApplication.update -= cekaj; return; }
                    if (Time.timeSinceLevelLoad < 3f || Igra.I == null) return;
                    EditorApplication.update -= cekaj;
                    Vuk();
                };
                EditorApplication.update += cekaj;
            };
        }

        // Vuk trči ka igraču i ujeda, a alat ga prati.
        [MenuItem("Mapa/Slikaj vuka")]
        static void Vuk()
        {
            if (!Application.isPlaying) { SessionState.SetBool(SamVuk, true); EditorApplication.EnterPlaymode(); return; }
            var igra = Igra.I;
            if (igra == null) { Debug.LogWarning("Igra se još učitava."); return; }
            Directory.CreateDirectory(Folder);
            Application.runInBackground = true;
            var kam = new GameObject("KameraZaVuka").AddComponent<Camera>();
            kam.enabled = false;
            kam.fieldOfView = 30f;
            var ja = igra.igrac.transform;
            var p = ja.position + ja.forward * 11f;
            p.y = igra.Visina(p);
            var vuk = Object.Instantiate(igra.vrste[2], p, Quaternion.identity).GetComponent<Neprijatelj>();
            igra.neprijatelji.Add(vuk);
            float pocetak = Time.time + 0.5f;
            int broj = 0;
            bool cekao = false;
            EditorApplication.CallbackFunction korak = null;
            korak = () =>
            {
                if (!Application.isPlaying || vuk == null) { EditorApplication.update -= korak; if (kam != null) Object.Destroy(kam.gameObject); Debug.Log("Vuk je slikan."); if (SessionState.GetBool(SamVuk, false)) { SessionState.SetBool(SamVuk, false); EditorApplication.ExitPlaymode(); } return; }
                if (Time.time < pocetak + broj * 0.17f) return;
                var t = vuk.transform;
                // prvih 7 slika je trk, ostale čekaju da vuk stigne do igrača i ujede
                if (broj == 7 && Vector3.Distance(t.position, ja.position) > 1.9f && Time.time < pocetak + 9f) { cekao = true; return; }
                if (cekao) { cekao = false; pocetak = Time.time - broj * 0.17f; }
                var ravno = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
                var desno = Vector3.Cross(Vector3.up, ravno);
                if (broj < 14) Snimi(kam, t.position + desno * 3.6f + ravno * 1.6f + Vector3.up * 1.5f, t.position + ravno * 0.25f + Vector3.up * 0.65f, 640, 520, "vuk_" + broj + ".png");
                broj++;
                if (broj == 15) vuk.Pogodjen(9999f, -ravno); // na kraju padne
                if (broj == 19) Snimi(kam, t.position + desno * 3.6f + ravno * 1.6f + Vector3.up * 1.9f, t.position + Vector3.up * 0.3f, 640, 520, "vuk_14.png");
            };
            EditorApplication.update += korak;
        }

        // Dok igra radi: kuće izbliza.
        [MenuItem("Mapa/Alati/Slikaj kuće")]
        static void Kuce()
        {
            Obidji("kuca_", new[] { new Vector3(5405.9f, 0f, 2904.5f), new Vector3(5148.6f, 0f, 2926.4f), new Vector3(5176.7f, 0f, 2865.3f), new Vector3(1466.2f, 0f, 4351.7f), new Vector3(1543.3f, 0f, 4289.8f), new Vector3(5054.4f, 0f, 3017.5f) }, new[] { 2, 2, 2, 2, 2, 2 }, new[] { -51f, -88f, -29f, 63f, -154f, 123f });
        }

        // Dok igra radi: po jedna slika iz svakog grada.
        [MenuItem("Mapa/Alati/Slikaj gradove")]
        static void Gradovi()
        {
            Obidji("grad_", new[] { new Vector3(1449f, 0f, 4293f), new Vector3(1500f, 0f, 4205f), new Vector3(1449f, 0f, 4316f), new Vector3(3184f, 0f, 4808f), new Vector3(3182f, 0f, 4836f), new Vector3(4902f, 0f, 4452f), new Vector3(4908f, 0f, 4462f), new Vector3(5150f, 0f, 2925f), new Vector3(5080f, 0f, 2985f), new Vector3(3776f, 0f, 1195f), new Vector3(3806.5f, 0f, 947f), new Vector3(2752f, 0f, 808f), new Vector3(906f, 0f, 2816f), new Vector3(1851f, 0f, 2772f), new Vector3(2110f, 0f, 2538f), new Vector3(3363.5f, 0f, 3092.2f) }, new[] { 2, 2, 0, 2, 0, 2, 0, 2, 2, 2, 2, 2, 2, 2, 2, 0 }, new[] { 0f, 0f, 35f, 0f, 35f, 8f, 35f, -20f, -40f, 30f, 150f, -10f, 12f, 0f, -52f, 35f });
        }

        static void Obidji(string naziv, Vector3[] mesta, int[] pogled = null, float[] okret = null)
        {
            var igra = Object.FindAnyObjectByType<Igra>();
            if (!Application.isPlaying || igra == null) { Debug.LogWarning("Prvo pokreni igru (Play)."); return; }
            Directory.CreateDirectory(Folder);
            Application.runInBackground = true;
            int broj = 0, najvise = igra.najviseNeprijatelja;
            float kad = 0f;
            bool stigao = false;
            EditorApplication.CallbackFunction korak = null;
            korak = () =>
            {
                if (!Application.isPlaying || igra == null) { EditorApplication.update -= korak; return; }
                if (broj >= mesta.Length)
                {
                    EditorApplication.update -= korak;
                    Debug.Log("Mapa je slikana. Kadar: " + (Time.smoothDeltaTime * 1000f).ToString("0.0") + " ms");
                    return;
                }
                if (!stigao)
                {
                    var p = mesta[broj];
                    p.y = igra.Visina(p) + 0.1f;
                    RaycastHit tlo;
                    if (pogled != null && Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out tlo, 6f, 1)) p.y = Mathf.Max(p.y, tlo.point.y + 0.1f);
                    igra.igrac.Prebaci(p);
                    if (okret != null) igra.kamera.okret = okret[broj];
                    igra.igrac.Izleci(1000f);
                    igra.kamera.izabran = pogled != null ? pogled[broj] : broj == 1 || broj == 3 ? 2 : 0;
                    igra.kamera.Odmah();
                    stigao = true;
                    kad = Time.time + 1.6f;
                    return;
                }
                if (Time.time < kad) return;
                ScreenCapture.CaptureScreenshot(Folder + "/" + naziv + broj + ".png", 2);
                stigao = false;
                broj++;
            };
            EditorApplication.update += korak;
        }

        static void Snimi(Camera k, Vector3 od, Vector3 ka, int w, int h, string ime)
        {
            k.transform.position = od;
            k.transform.rotation = Quaternion.LookRotation(ka - od, Vector3.up);
            var rt = new RenderTexture(w, h, 24);
            k.targetTexture = rt;
            k.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
            t.Apply();
            File.WriteAllBytes(Folder + "/" + ime, ImageConversion.EncodeToPNG(t));
            RenderTexture.active = null;
            k.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(t);
        }

        // Samo dok traje ovo pokretanje igre.
        [MenuItem("Mapa/Alati/Igra radi i u pozadini")]
        static void UPozadini() { Application.runInBackground = true; }
    }
}
