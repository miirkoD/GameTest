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
                Debug.Log("Slike su u folderu " + Path.GetFullPath(Folder));
            }
            finally
            {
                Object.DestroyImmediate(koren);
                ShaderUtil.allowAsyncCompilation = asinhrono;
            }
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
