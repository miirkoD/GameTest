using System.Collections.Generic;
using UnityEngine;

namespace SlimeIgra
{
    // Vodi igru: pravi neprijatelje, računa evoluciju i crta ekran (život, mapa, poruke).
    public class Igra : MonoBehaviour
    {
        public static Igra I { get; private set; }

        [System.Serializable]
        public class Mesto { public string naziv; public Vector3 polozaj; public Vector2 velicina; }

        [Header("Pravila")]
        [Tooltip("Koliko iskustva treba za viteza i za izbor paladin ili mračni vitez")]
        public int[] zaEvoluciju = { 8, 25 };
        public int najviseNeprijatelja = 9;
        public float razmakStvaranja = 0.45f;
        public bool magla = true;

        [Header("Veze (popunjava ih meni Mapa > Napravi igru)")]
        public Terrain teren;
        public Igrac igrac;
        public KameraPrati kamera;
        public float more = 40f;
        public GameObject[] vrste;      // goblin, sluz, vuk, demon, trol
        public Mesto[] mesta;
        public Texture2D slikaMape;
        public Material bljesak;
        public Mesh[] ukrasi;           // trava, cveće, kamen
        public Material[] ukrasMaterijali;
        public int[] ukrasBrojMaterijala;

        public readonly List<Neprijatelj> neprijatelji = new List<Neprijatelj>();
        public bool Pauza { get { return mapaOtvorena || biraEvoluciju; } }

        static readonly string[] Rangovi = { "Štitonoša", "Vitez", "Paladin", "Mračni vitez" };
        static readonly string[] Stilovi = { "Anime, bež", "Anime, plavi", "Low poly" };

        class BrojNaEkranu { public Vector3 p; public string t; public Color c; public float v; }
        readonly List<BrojNaEkranu> brojevi = new List<BrojNaEkranu>();
        readonly RaycastHit[] pogoci = new RaycastHit[8];
        AudioSource zvuk;
        AudioClip zamahZvuk, udarZvuk, stitZvuk;
        [System.NonSerialized] public bool sledeciStop; // samo za probe
        bool mapaOtvorena, biraEvoluciju, pomoc = true;
        int iskustvo, pobedjeno;
        float sledeci = 1.2f, porukaDo;
        string poruka = "", poslednjeMesto = "";
        Texture2D belo;
        GUIStyle tekst;
        Rect okvir;

        void Awake()
        {
            I = this;
            Physics.IgnoreLayerCollision(2, 4, true); // lik (2) prolazi kroz površinu vode (4)
            zvuk = gameObject.AddComponent<AudioSource>();
            zamahZvuk = NapraviZvuk("zamah", 0.18f, true);
            udarZvuk = NapraviZvuk("udarac", 0.14f, false);
            stitZvuk = NapraviZveket();
            belo = Texture2D.whiteTexture;
        }

        void Start()
        {
            var r = teren.terrainData.size;
            okvir = new Rect(teren.transform.position.x, teren.transform.position.z, r.x, r.z);
            RenderSettings.fog = magla;
            kamera.Odmah();
        }

        void OnDestroy() { if (I == this) I = null; }

        // ---------- teren i voda ----------
        public float Visina(Vector3 p) { return teren.SampleHeight(p) + teren.transform.position.y; }

        public Vector3 UGranicama(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, okvir.xMin + 20f, okvir.xMax - 20f);
            p.z = Mathf.Clamp(p.z, okvir.yMin + 20f, okvir.yMax - 20f);
            float dno = Visina(p);
            if (p.y < dno - 1f) p.y = dno + 0.1f; // ne može da propadne ispod terena
            return p;
        }

        public float NivoVode(Vector3 p, out bool lava)
        {
            lava = false;
            float y = more;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 40f, Vector3.down, pogoci, 80f, 1 << 4);
            for (int i = 0; i < n; i++)
            {
                if (pogoci[i].point.y > y) y = pogoci[i].point.y;
                if (pogoci[i].collider.name.StartsWith("Lava")) lava = true;
            }
            return y;
        }

        // Teren ili most, za neprijatelje.
        public float Tlo(Vector3 p)
        {
            float y = Visina(p);
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 1.8f, Vector3.down, out h, 4f, 1) && h.normal.y > 0.6f && h.point.y > y) y = h.point.y;
            return y;
        }

        float Nagib(Vector3 p)
        {
            var o = teren.transform.position;
            return teren.terrainData.GetSteepness((p.x - o.x) / okvir.width, (p.z - o.z) / okvir.height);
        }

        int Podloga(Vector3 p)
        {
            var td = teren.terrainData;
            int n = td.alphamapWidth;
            int x = Mathf.Clamp((int)((p.x - okvir.xMin) / okvir.width * n), 0, n - 1), z = Mathf.Clamp((int)((p.z - okvir.yMin) / okvir.height * n), 0, n - 1);
            var a = td.GetAlphamaps(x, z, 1, 1);
            int b = 0;
            for (int i = 1; i < a.GetLength(2); i++) if (a[0, 0, i] > a[0, 0, b]) b = i;
            return b; // trava, šuma, kamen, sneg, pesak, polje, put, vulkan
        }

        // ---------- neprijatelji ----------
        public Neprijatelj Najblizi(Vector3 p, float domet)
        {
            Neprijatelj b = null;
            foreach (var n in neprijatelji)
            {
                if (n.Mrtav) continue;
                float d = Vector3.Distance(n.transform.position, p);
                if (d < domet) { domet = d; b = n; }
            }
            return b;
        }

        public void Ukloni(Neprijatelj n) { neprijatelji.Remove(n); Destroy(n.gameObject); }

        public void Pobedjen(Neprijatelj n)
        {
            pobedjeno++;
            iskustvo += n.iskustvo;
            if (igrac.Rang == 0 && iskustvo >= zaEvoluciju[0]) { igrac.Evoluiraj(1); Poruka(Rangovi[1]); }
            else if (igrac.Rang == 1 && iskustvo >= zaEvoluciju[1]) biraEvoluciju = true;
        }

        void Stvori()
        {
            var p = igrac.transform.position + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(15f, 30f);
            if (!okvir.Contains(new Vector2(p.x, p.z))) return;
            p.y = Visina(p);
            bool lava;
            if (p.y < NivoVode(p, out lava) + 0.4f || p.y < more + 1f || Nagib(p) > 38f) return;
            foreach (var m in mesta)
            {
                if (m.velicina.x < 100f || m.naziv.StartsWith("Ruš") || m.naziv.Contains("drvo") || m.naziv.Contains("kristal")) continue;
                float dx = (p.x - m.polozaj.x) / Mathf.Min(m.velicina.x, 215f), dz = (p.z - m.polozaj.z) / Mathf.Min(m.velicina.y, 140f);
                if (dx * dx + dz * dz < 1f) return; // u gradovima je mirno
            }
            int tlo = Podloga(p), v;
            float q = Random.value;
            if (tlo == 7) v = q < 0.8f ? 3 : 4;
            else if (tlo == 1) v = q < 0.45f ? 0 : q < 0.72f ? 2 : q < 0.94f || igrac.Rang == 0 ? 1 : 4;
            else if (tlo == 2 || tlo == 3) v = q < 0.6f || igrac.Rang == 0 ? 2 : 4;
            else v = q < 0.55f ? 1 : 0;
            if (v == 4) foreach (var n in neprijatelji) if (n.vrsta == "troll") v = 0;
            neprijatelji.Add(Instantiate(vrste[v], p, Quaternion.identity).GetComponent<Neprijatelj>());
        }

        // ---------- putovanje ----------
        public void IdiNaNajblize()
        {
            Mesto b = null;
            foreach (var m in mesta)
                if (m.velicina.x > 0f && (b == null || (m.polozaj - igrac.transform.position).sqrMagnitude < (b.polozaj - igrac.transform.position).sqrMagnitude)) b = m;
            if (b != null) Idi(b);
        }

        public void Idi(Mesto m)
        {
            var c = m.polozaj;
            c.z -= m.naziv.Contains("drvo") ? 62f : m.velicina.x > 100f ? Mathf.Min(m.velicina.y * 0.86f, 120f) + 18f : 34f;
            for (int i = 0; i < 60; i++)
            {
                var p = c + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (i * 3f);
                p.y = Visina(p);
                bool lava;
                if (p.y < more + 1.5f || p.y < NivoVode(p, out lava) + 0.3f || Nagib(p) > 30f || Physics.CheckSphere(p + Vector3.up * 1.6f, 0.9f, 1)) continue;
                c = p;
                break;
            }
            c.y = Visina(c) + 0.1f;
            igrac.Prebaci(c);
            foreach (var n in neprijatelji) Destroy(n.gameObject);
            neprijatelji.Clear();
            sledeci = 1.2f;
            kamera.Odmah();
            Poruka(m.naziv);
            poslednjeMesto = m.naziv;
        }

        public void Poruka(string t) { poruka = t; porukaDo = Time.unscaledTime + 2.4f; }
        public void Broj(Vector3 p, string t, Color c) { brojevi.Add(new BrojNaEkranu { p = p, t = t, c = c, v = 0.8f }); }
        public void Zvuk(bool zamah, float jacina) { zvuk.PlayOneShot(zamah ? zamahZvuk : udarZvuk, jacina * 0.5f); }

        public void ZvukStita() { zvuk.PlayOneShot(stitZvuk, 0.55f); }

        // Kratak metalni udarac.
        static AudioClip NapraviZveket()
        {
            const int Hz = 22050;
            var d = new float[(int)(Hz * 0.28f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Hz, g = Mathf.Exp(-t * 16f), v = 0f;
                foreach (var f in new[] { 410f, 873f, 1490f, 2310f }) v += Mathf.Sin(t * f * 2f * Mathf.PI) * 0.2f;
                d[i] = (v + Random.Range(-1f, 1f) * 0.5f * Mathf.Exp(-t * 90f)) * g;
            }
            var c = AudioClip.Create("stit", d.Length, 1, Hz, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip NapraviZvuk(string ime, float trajanje, bool sum)
        {
            const int Hz = 22050;
            var d = new float[(int)(Hz * trajanje)];
            float s = 0f, faza = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)d.Length;
                s = Mathf.Lerp(s, Random.Range(-1f, 1f), Mathf.Lerp(0.5f, 0.1f, t));
                faza += Mathf.Lerp(220f, 80f, t) / Hz * 2f * Mathf.PI;
                d[i] = (sum ? s * Mathf.Sin(t * Mathf.PI) : Mathf.Sin(faza) * 0.8f + s * 0.4f) * (1f - t);
            }
            var c = AudioClip.Create(ime, d.Length, 1, Hz, false);
            c.SetData(d, 0);
            return c;
        }

        void Update()
        {
            if (Unos.Pritisnuto(Dugme.Mapa) && !biraEvoluciju) mapaOtvorena = !mapaOtvorena;
            if (Unos.Pritisnuto(Dugme.Izlaz)) mapaOtvorena = false;
            if (Unos.Pritisnuto(Dugme.Pomoc)) pomoc = !pomoc;
            if (biraEvoluciju)
            {
                if (Unos.Pritisnuto(Dugme.Jedan)) Izaberi(2);
                else if (Unos.Pritisnuto(Dugme.Dva)) Izaberi(3);
            }
            else if (!Pauza)
            {
                if (Unos.Pritisnuto(Dugme.Kamera)) Poruka(kamera.Sledeci());
                if (Unos.Pritisnuto(Dugme.Stil)) { igrac.Obuci(igrac.Rang, (igrac.Stil + 1) % 3); Poruka(Stilovi[igrac.Stil]); }
                for (int i = 0; i < 4; i++)
                    if (Unos.Pritisnuto(Dugme.Jedan + i))
                    {
                        igrac.Evoluiraj(i);
                        iskustvo = i == 0 ? 0 : i == 1 ? zaEvoluciju[0] : zaEvoluciju[1];
                        Poruka(Rangovi[i]);
                    }
                sledeci -= Time.deltaTime;
                if (!sledeciStop && sledeci < 0f && neprijatelji.Count < najviseNeprijatelja) { Stvori(); sledeci = razmakStvaranja; }
                string ovde = "";
                foreach (var m in mesta)
                {
                    if (m.velicina.x <= 0f) continue;
                    float dx = (igrac.transform.position.x - m.polozaj.x) / (m.velicina.x + 40f), dz = (igrac.transform.position.z - m.polozaj.z) / (m.velicina.y + 40f);
                    if (dx * dx + dz * dz < 1f) { ovde = m.naziv; break; }
                }
                if (ovde != poslednjeMesto) { poslednjeMesto = ovde; if (ovde != "") Poruka(ovde); }
            }
            for (int i = brojevi.Count - 1; i >= 0; i--)
            {
                brojevi[i].v -= Time.deltaTime;
                brojevi[i].p.y += Time.deltaTime * 1.2f;
                if (brojevi[i].v <= 0f) brojevi.RemoveAt(i);
            }
            Ukrasi();
        }

        void Izaberi(int rang) { biraEvoluciju = false; igrac.Evoluiraj(rang); Poruka(Rangovi[rang]); }

        // ---------- trava, cveće i kamenje oko lika ----------
        List<Matrix4x4>[] trava;
        Vector3 travaOko = new Vector3(1e9f, 0f, 0f);

        static float Hes(int a, int b) { return Mathf.Repeat(Mathf.Sin(a * 12.71f + b * 31.17f) * 4375.85f, 1f); }

        void Ukrasi()
        {
            if (ukrasi == null || ukrasi.Length < 3) return;
            var c = igrac.transform.position;
            if (trava == null || (c - travaOko).sqrMagnitude > 25f)
            {
                travaOko = c;
                if (trava == null) trava = new[] { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
                foreach (var t in trava) t.Clear();
                var td = teren.terrainData;
                float poTexelu = okvir.width / td.alphamapWidth, poTexeluZ = okvir.height / td.alphamapHeight;
                int ax = Mathf.Clamp((int)((c.x - 50f - okvir.xMin) / poTexelu), 0, td.alphamapWidth - 1), az = Mathf.Clamp((int)((c.z - 50f - okvir.yMin) / poTexeluZ), 0, td.alphamapHeight - 1);
                int aw = Mathf.Min((int)(100f / poTexelu) + 2, td.alphamapWidth - ax), ah = Mathf.Min((int)(100f / poTexeluZ) + 2, td.alphamapHeight - az);
                var slojevi = td.GetAlphamaps(ax, az, aw, ah);
                const float S = 1.75f;
                const int L = 26;
                int ci = Mathf.FloorToInt(c.x / S), cj = Mathf.FloorToInt(c.z / S);
                for (int j = cj - L; j <= cj + L; j++)
                    for (int i = ci - L; i <= ci + L; i++)
                    {
                        float r = Hes(i, j);
                        if (r > 0.42f || (i - ci) * (i - ci) + (j - cj) * (j - cj) > L * L) continue;
                        var p = new Vector3((i + Hes(i, j + 9)) * S, 0f, (j + Hes(i + 5, j)) * S);
                        if (!okvir.Contains(new Vector2(p.x, p.z))) continue;
                        p.y = Visina(p);
                        bool lava;
                        if (p.y < more + 0.7f || p.y < NivoVode(p, out lava) + 0.2f) continue;
                        int sx = Mathf.Clamp((int)((p.x - okvir.xMin) / poTexelu) - ax, 0, aw - 1), sz = Mathf.Clamp((int)((p.z - okvir.yMin) / poTexeluZ) - az, 0, ah - 1);
                        bool zeleno = slojevi[sz, sx, 0] + slojevi[sz, sx, 1] > 0.4f;
                        if (r >= 0.022f && !zeleno) continue;
                        int k = r < 0.022f ? 2 : r < 0.07f ? 1 : 0;
                        trava[k].Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, r * 5000f, 0f), Vector3.one * (0.7f + 0.7f * Hes(j, i))));
                    }
            }
            int m = 0;
            for (int k = 0; k < 3; k++)
                for (int s = 0; s < ukrasBrojMaterijala[k]; s++, m++)
                {
                    if (trava[k].Count == 0) continue;
                    var rp = new RenderParams(ukrasMaterijali[m]) { receiveShadows = true, worldBounds = new Bounds(c, Vector3.one * 200f) };
                    Graphics.RenderMeshInstanced(rp, ukrasi[k], s, trava[k], Mathf.Min(trava[k].Count, 1000));
                }
        }

        // ---------- ekran ----------
        float skala;
        bool klik;
        Vector2 mis;
        int klikKadar = -1;

        void Polje(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, belo); GUI.color = Color.white; }

        void Pisi(Rect r, string t, int vel, TextAnchor a, Color c)
        {
            tekst.fontSize = vel;
            tekst.alignment = a;
            tekst.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.7f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t, tekst);
            tekst.normal.textColor = c;
            GUI.Label(r, t, tekst);
        }

        bool Taster(Rect r, string t, int vel, Color boja, Color slova)
        {
            bool nad = r.Contains(mis);
            Polje(r, nad ? Color.Lerp(boja, Color.white, 0.2f) : boja);
            Pisi(r, t, vel, TextAnchor.MiddleCenter, slova);
            if (!nad || !klik) return false;
            klik = false;
            return true;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (tekst == null) tekst = new GUIStyle { fontStyle = FontStyle.Bold, wordWrap = true };
            skala = Screen.height / 900f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(skala, skala, 1f));
            float w = Screen.width / skala, h = 900f;
            mis = new Vector2(Unos.Mis.x / skala, h - Unos.Mis.y / skala);
            klik = Unos.Klik && klikKadar != Time.frameCount;
            klikKadar = Time.frameCount;

            var svetlo = new Color(0.95f, 0.94f, 0.89f);
            var zlatno = new Color(0.94f, 0.75f, 0.31f);
            var tamno = new Color(0.09f, 0.19f, 0.16f, 0.9f);

            foreach (var b in brojevi)
            {
                var e = Camera.main.WorldToScreenPoint(b.p);
                if (e.z <= 0f) continue;
                var c = b.c;
                c.a = Mathf.Clamp01(b.v * 3f);
                Pisi(new Rect(e.x / skala - 50f, h - e.y / skala - 20f, 100f, 40f), b.t, 28, TextAnchor.MiddleCenter, c);
            }

            Pisi(new Rect(20f, 14f, 400f, 40f), Rangovi[igrac.Rang], 32, TextAnchor.UpperLeft, svetlo);
            Polje(new Rect(20f, 58f, 300f, 18f), tamno);
            Polje(new Rect(20f, 58f, 300f * igrac.Zivot / igrac.MaxZivot, 18f), new Color(0.85f, 0.32f, 0.24f));
            if (igrac.Rang < 2)
            {
                int od = igrac.Rang == 1 ? zaEvoluciju[0] : 0, cilj = zaEvoluciju[igrac.Rang];
                Polje(new Rect(20f, 82f, 300f, 9f), tamno);
                Polje(new Rect(20f, 82f, 300f * Mathf.Clamp01((iskustvo - od) / (float)(cilj - od)), 9f), zlatno);
                Pisi(new Rect(20f, 96f, 400f, 30f), "Do evolucije: " + Mathf.Max(0, cilj - iskustvo), 20, TextAnchor.UpperLeft, svetlo);
            }
            else Pisi(new Rect(20f, 84f, 400f, 30f), "Pobeđeno: " + pobedjeno, 20, TextAnchor.UpperLeft, svetlo);
            Pisi(new Rect(20f, 124f, 400f, 30f), igrac.VrtlogZa > 0f ? "Vrtlog za " + Mathf.CeilToInt(igrac.VrtlogZa) : "Vrtlog spreman (E)", 20, TextAnchor.UpperLeft, svetlo);

            if (pomoc)
                Pisi(new Rect(20f, h - 74f, w - 40f, 60f), "WASD kretanje   Shift trčanje   Levi klik udarac   Desni klik štit   E vrtlog   Space skok   Miš okreće kameru   Točkić zum\n"
                    + "C kamera   M mapa   1 2 3 4 mač i oprema   R stil mača   H sakrij pomoć   Esc oslobađa miš", 18, TextAnchor.LowerCenter, svetlo);

            if (Time.unscaledTime < porukaDo)
            {
                var c = svetlo;
                c.a = Mathf.Clamp01((porukaDo - Time.unscaledTime) * 2f);
                Pisi(new Rect(0f, 160f, w, 60f), poruka, 46, TextAnchor.MiddleCenter, c);
            }

            if (biraEvoluciju)
            {
                Polje(new Rect(0f, 0f, w, h), new Color(0.05f, 0.12f, 0.1f, 0.85f));
                Pisi(new Rect(0f, 270f, w, 70f), "Izaberi evoluciju", 52, TextAnchor.MiddleCenter, svetlo);
                if (Taster(new Rect(w / 2f - 410f, 370f, 400f, 150f), "1  Paladin\nViše života i lagano lečenje", 26, new Color(0.91f, 0.89f, 0.8f), new Color(0.13f, 0.19f, 0.29f))) Izaberi(2);
                if (Taster(new Rect(w / 2f + 10f, 370f, 400f, 150f), "2  Mračni vitez\nJači udarac i krađa života", 26, new Color(0.22f, 0.13f, 0.28f), svetlo)) Izaberi(3);
            }
            else if (mapaOtvorena) CrtajMapu(w, h, svetlo, zlatno, tamno);
        }

        void CrtajMapu(float w, float h, Color svetlo, Color zlatno, Color tamno)
        {
            Polje(new Rect(0f, 0f, w, h), new Color(0.05f, 0.12f, 0.1f, 0.92f));
            float mh = 780f, mw = mh * okvir.width / okvir.height;
            if (mw > w - 40f) { mh *= (w - 40f) / mw; mw = w - 40f; }
            var r = new Rect((w - mw) / 2f, 70f, mw, mh);
            Pisi(new Rect(0f, 12f, w, 50f), "Mapa: klikni mesto da se prebaciš, M za zatvaranje", 28, TextAnchor.MiddleCenter, svetlo);
            GUI.DrawTexture(r, slikaMape);
            Mesto izabrano = null;
            foreach (var m in mesta)
            {
                float x = r.x + (m.polozaj.x - okvir.xMin) / okvir.width * r.width, y = r.y + (1f - (m.polozaj.z - okvir.yMin) / okvir.height) * r.height;
                bool veliko = m.velicina.x >= 150f;
                float sirina = veliko ? 30f + m.naziv.Length * 9.2f : 18f;
                var d = new Rect(x - sirina / 2f, y - (veliko ? 14f : 9f), sirina, veliko ? 28f : 18f);
                if (!veliko && d.Contains(mis)) Pisi(new Rect(x - 150f, y - 40f, 300f, 28f), m.naziv, 20, TextAnchor.MiddleCenter, svetlo);
                if (Taster(d, veliko ? m.naziv : "", 16, veliko ? tamno : svetlo, svetlo)) izabrano = m;
            }
            var p = igrac.transform.position;
            Polje(new Rect(r.x + (p.x - okvir.xMin) / okvir.width * r.width - 8f, r.y + (1f - (p.z - okvir.yMin) / okvir.height) * r.height - 8f, 16f, 16f), zlatno);
            if (izabrano != null) { mapaOtvorena = false; Idi(izabrano); }
        }
    }
}
