using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlimeIgra
{
    // Sadi travu, paprat, cveće, žbunje i kamenčiće oko lika. Raspored zavisi od podloge i uvek je isti na istom mestu.
    public class Priroda : MonoBehaviour
    {
        [System.Serializable]
        public class Vrsta
        {
            public string ime = "";
            public Mesh mreza;
            public Material[] materijali;
            [Tooltip("Razmak u metrima")] public float razmak = 1f;
            [Tooltip("Šansa po podlozi: trava, šuma, kamen, sneg, pesak, polje, put, vulkan")] public float[] podloge = new float[8];
            [Tooltip("Koliko više raste pored staze")] public float uzStazu = 0f;
            [Tooltip("0 = svuda, 1 = samo u gomilicama")] public float grupe = 0.5f;
            public Vector2 velicina = new Vector2(0.8f, 1.2f);
            public bool pratiNagib = false;
            public bool senka = false;
            public float domet = 58f;
        }

        public Terrain teren;
        public Vrsta[] vrste = new Vrsta[0];
        public float domet = 58f;

        const float Deo = 12f;
        class Komad { public Matrix4x4[][] m; public Bounds okvir; public int kadar; }
        readonly Dictionary<long, Komad> komadi = new Dictionary<long, Komad>();
        readonly List<Komad> vidljivi = new List<Komad>();
        readonly List<long> stari = new List<long>();
        readonly List<Matrix4x4> pomocna = new List<Matrix4x4>();
        readonly Matrix4x4[] gomila = new Matrix4x4[1023];
        readonly Plane[] ravni = new Plane[6];
        bool prvi = true;
        Vector3 proslo;

        static float Hes(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263 + c * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        void LateUpdate()
        {
            var igra = Igra.I;
            if (igra == null || teren == null || vrste.Length == 0) return;
            var c = igra.igrac.transform.position;
            Shader.SetGlobalVector("_IgraLik", new Vector4(c.x, c.y, c.z, domet));
            var kam = Camera.main;
            if (kam == null) return;
            if ((c - proslo).sqrMagnitude > 900f) prvi = true; // prebacivanje preko mape
            proslo = c;

            GeometryUtility.CalculateFrustumPlanes(kam, ravni);
            int r = Mathf.CeilToInt(domet / Deo), ci = Mathf.FloorToInt(c.x / Deo), cj = Mathf.FloorToInt(c.z / Deo), novih = 0;
            vidljivi.Clear();
            for (int k = 0; k <= r; k++) // od lika ka spolja
                for (int j = -k; j <= k; j++)
                    for (int i = -k; i <= k; i++)
                    {
                        if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != k) continue;
                        float dx = (ci + i + 0.5f) * Deo - c.x, dz = (cj + j + 0.5f) * Deo - c.z;
                        if (dx * dx + dz * dz > (domet + 9f) * (domet + 9f)) continue;
                        long kljuc = ((long)(ci + i) << 32) ^ (uint)(cj + j);
                        Komad d;
                        if (!komadi.TryGetValue(kljuc, out d))
                        {
                            if (!prvi && novih >= 2) continue;
                            novih++;
                            d = Zasadi(ci + i, cj + j);
                            komadi[kljuc] = d;
                        }
                        d.kadar = Time.frameCount;
                        if (GeometryUtility.TestPlanesAABB(ravni, d.okvir)) vidljivi.Add(d);
                    }
            prvi = false;

            if (komadi.Count > 260)
            {
                stari.Clear();
                foreach (var par in komadi) if (par.Value.kadar < Time.frameCount - 300) stari.Add(par.Key);
                foreach (var s in stari) komadi.Remove(s);
            }

            var okvir = new Bounds(c, Vector3.one * (domet * 2f + 40f));
            for (int v = 0; v < vrste.Length; v++)
            {
                int n = 0;
                foreach (var d in vidljivi)
                {
                    var izvor = d.m[v];
                    int od = 0;
                    while (od < izvor.Length)
                    {
                        int ide = Mathf.Min(izvor.Length - od, gomila.Length - n);
                        System.Array.Copy(izvor, od, gomila, n, ide);
                        od += ide;
                        n += ide;
                        if (n == gomila.Length) { Crtaj(vrste[v], n, okvir); n = 0; }
                    }
                }
                if (n > 0) Crtaj(vrste[v], n, okvir);
            }
        }

        void Crtaj(Vrsta v, int n, Bounds okvir)
        {
            for (int s = 0; s < v.materijali.Length; s++)
            {
                var rp = new RenderParams(v.materijali[s]) { receiveShadows = true, worldBounds = okvir, shadowCastingMode = v.senka ? ShadowCastingMode.On : ShadowCastingMode.Off };
                Graphics.RenderMeshInstanced(rp, v.mreza, s, gomila, n);
            }
        }

        Komad Zasadi(int ki, int kj)
        {
            var td = teren.terrainData;
            var nula = teren.transform.position;
            var vel = td.size;
            float x0 = ki * Deo, z0 = kj * Deo;
            var komad = new Komad { m = new Matrix4x4[vrste.Length][], kadar = Time.frameCount };
            float srednjaY = teren.SampleHeight(new Vector3(x0 + Deo / 2f, 0f, z0 + Deo / 2f)) + nula.y;
            komad.okvir = new Bounds(new Vector3(x0 + Deo / 2f, srednjaY, z0 + Deo / 2f), new Vector3(Deo + 4f, 14f, Deo + 4f));

            int aw = td.alphamapWidth, ah = td.alphamapHeight;
            float tx = vel.x / aw, tz = vel.z / ah;
            int ax = Mathf.Clamp(Mathf.FloorToInt((x0 - nula.x) / tx) - 1, 0, aw - 1), az = Mathf.Clamp(Mathf.FloorToInt((z0 - nula.z) / tz) - 1, 0, ah - 1);
            int sw = Mathf.Min(Mathf.CeilToInt(Deo / tx) + 3, aw - ax), sh = Mathf.Min(Mathf.CeilToInt(Deo / tz) + 3, ah - az);
            var sl = td.GetAlphamaps(ax, az, sw, sh);
            int slojeva = Mathf.Min(8, sl.GetLength(2));
            var igra = Igra.I;
            var w = new float[8];

            for (int v = 0; v < vrste.Length; v++)
            {
                var t = vrste[v];
                pomocna.Clear();
                int a0 = Mathf.CeilToInt(x0 / t.razmak), a1 = Mathf.CeilToInt((x0 + Deo) / t.razmak), b0 = Mathf.CeilToInt(z0 / t.razmak), b1 = Mathf.CeilToInt((z0 + Deo) / t.razmak);
                for (int b = b0; b < b1; b++)
                    for (int a = a0; a < a1; a++)
                    {
                        float x = (a + (Hes(a, b, v * 7 + 1) - 0.5f) * 0.9f) * t.razmak, z = (b + (Hes(a, b, v * 7 + 2) - 0.5f) * 0.9f) * t.razmak;
                        float u = (x - nula.x) / vel.x, q = (z - nula.z) / vel.z;
                        if (u <= 0f || q <= 0f || u >= 1f || q >= 1f) continue;
                        // bilinearno između tačaka mape slojeva
                        float fx = Mathf.Clamp(u * aw - 0.5f - ax, 0f, sw - 1.001f), fz = Mathf.Clamp(q * ah - 0.5f - az, 0f, sh - 1.001f);
                        int ix = (int)fx, iz = (int)fz, ix1 = Mathf.Min(ix + 1, sw - 1), iz1 = Mathf.Min(iz + 1, sh - 1);
                        fx -= ix; fz -= iz;
                        float sansa = 0f;
                        for (int l = 0; l < slojeva; l++)
                        {
                            w[l] = Mathf.Lerp(Mathf.Lerp(sl[iz, ix, l], sl[iz, ix1, l], fx), Mathf.Lerp(sl[iz1, ix, l], sl[iz1, ix1, l], fx), fz);
                            sansa += w[l] * t.podloge[l];
                        }
                        float staza = w[6];
                        // uz staze u pustinji i vulkanu rastu samo kamenčići
                        float zeleno = t.podloge[2] > 0.1f ? 1f : Mathf.Clamp01((w[0] + w[1]) * 4f);
                        sansa += t.uzStazu * zeleno * Mathf.Clamp01(staza * 6f) * Mathf.Clamp01(1.5f - staza * 4f);
                        if (t.podloge[6] <= 0f && staza > 0.42f) continue;
                        if (sansa <= 0.003f) continue;
                        float gr = Mathf.PerlinNoise(x * 0.11f + v * 17.3f, z * 0.11f + v * 5.1f) * 0.65f + Mathf.PerlinNoise(x * 0.29f + v * 3.7f, z * 0.29f + 40f) * 0.35f;
                        sansa *= Mathf.Lerp(1f, Mathf.Clamp01((gr - 0.44f) * 6f) * 1.7f, t.grupe);
                        if (Hes(a, b, v * 7 + 3) >= sansa) continue;

                        float y = td.GetInterpolatedHeight(u, q) + nula.y;
                        if (y < igra.more + 0.5f) continue;
                        var n = td.GetInterpolatedNormal(u, q);
                        if (n.y < 0.72f) continue;
                        var p = new Vector3(x, y - 0.02f, z);
                        bool lava;
                        if (p.y < igra.NivoVode(p, out lava) + 0.12f) continue;
                        var rot = Quaternion.Euler(0f, Hes(a, b, v * 7 + 4) * 360f, 0f);
                        rot = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, n), t.pratiNagib ? 1f : 0.35f) * rot;
                        float s = Mathf.Lerp(t.velicina.x, t.velicina.y, Hes(a, b, v * 7 + 5));
                        pomocna.Add(Matrix4x4.TRS(p, rot, new Vector3(s, s * Mathf.Lerp(0.85f, 1.2f, Hes(a, b, v * 7 + 6)), s)));
                    }
                komad.m[v] = pomocna.ToArray();
            }
            return komad;
        }

        void OnDisable() { Shader.SetGlobalVector("_IgraLik", Vector4.zero); }
    }
}
