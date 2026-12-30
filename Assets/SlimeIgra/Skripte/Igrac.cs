using System.Collections.Generic;
using UnityEngine;

namespace SlimeIgra
{
    [RequireComponent(typeof(CharacterController))]
    public class Igrac : MonoBehaviour
    {
        [Header("Brzine (metara u sekundi)")]
        public float hod = 5f;
        public float trk = 8.6f;
        public float plivanje = 3.2f;
        public float skok = 8.6f;
        public float gravitacija = 24f;

        [Header("Borba, po rangu: štitonoša, vitez, paladin, mračni vitez")]
        public float[] zivotPoRangu = { 100f, 140f, 220f, 170f };
        public float[] stetaPoRangu = { 14f, 21f, 28f, 38f };
        public float trajanjeUdarca = 0.4f;
        public float pauzaVrtloga = 5f;
        public float velicinaMaca = 0.88f;

        [HideInInspector] public GameObject[] likovi;   // 4 bež, 4 plava
        [HideInInspector] public GameObject[] macevi;   // 4 bež, 4 plava, 4 low poly
        [HideInInspector] public GameObject zamah;

        public int Rang { get; private set; }
        public int Stil { get; private set; }
        public float Zivot { get; private set; }
        public float MaxZivot { get { return zivotPoRangu[Rang]; } }
        public float VrtlogZa { get; private set; }
        public bool Mrtav { get { return mrtav > 0f; } }

        CharacterController telo;
        Kostur k;
        GameObject model;
        readonly HashSet<Neprijatelj> pogodjeni = new HashSet<Neprijatelj>();
        float brzina, vy, ugao, smer, napad = -1f, vrtlog, ranjen, mrtav, korak, uVazduhu;
        int strana = 1;
        bool noviNapad;

        void Awake()
        {
            telo = GetComponent<CharacterController>();
            Obuci(0, 0);
            Zivot = MaxZivot;
        }

        public void Obuci(int rang, int stil)
        {
            Rang = rang;
            Stil = stil;
            if (model != null) Destroy(model);
            model = Instantiate(likovi[(stil == 1 ? 4 : 0) + rang], transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // Mač se stavlja u šaku pre pravljenja kostura, da i on bljesne kad lik primi udarac.
            Transform saka = null;
            foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name == "mac_r" || (saka == null && t.name == "hand")) saka = t;
            var mac = Instantiate(macevi[stil * 4 + rang], saka);
            mac.transform.localPosition = Vector3.zero;
            mac.transform.localRotation = Quaternion.identity;
            if (saka.name == "mac_r") mac.transform.localScale = Vector3.one * (velicinaMaca / Mathf.Max(0.0001f, saka.lossyScale.x));
            k = new Kostur(model.transform);
            Zivot = Mathf.Min(Zivot, MaxZivot);
        }

        public void Evoluiraj(int rang)
        {
            Obuci(rang, Stil);
            Zivot = MaxZivot;
        }

        public void Prebaci(Vector3 p)
        {
            telo.enabled = false;
            transform.position = p;
            telo.enabled = true;
            vy = 0f;
            napad = -1f;
            vrtlog = 0f;
        }

        public void Izleci(float koliko) { Zivot = Mathf.Min(MaxZivot, Zivot + koliko); }

        public void Povredi(float steta, bool stalno = false)
        {
            if (Mrtav || (!stalno && ranjen > 0f)) return;
            Zivot -= steta;
            if (!stalno)
            {
                ranjen = 0.55f;
                Igra.I.Broj(transform.position + Vector3.up * 2f, Mathf.RoundToInt(steta).ToString(), new Color(1f, 0.55f, 0.45f));
                Igra.I.Zvuk(false, 0.5f);
            }
            if (Zivot > 0f) return;
            Zivot = 0f;
            mrtav = 2.2f;
            zamah.SetActive(false);
            Igra.I.Poruka("Pao si u borbi");
        }

        void Update()
        {
            var igra = Igra.I;
            if (igra == null || igra.Pauza) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (Mrtav)
            {
                mrtav -= dt;
                k.Vidljiv(true);
                k.Pusti("Death01", 0.1f);
                var b = k["body"];
                if (b != null) b.localRotation = Quaternion.Slerp(b.localRotation, Kostur.Ugao(-1.5f, 0f, 0f), 6f * dt);
                if (b != null) b.localPosition = Vector3.Lerp(b.localPosition, new Vector3(0f, 0.25f, 0f), 6f * dt);
                if (mrtav <= 0f)
                {
                    igra.IdiNaNajblize();
                    Zivot = MaxZivot;
                }
                return;
            }

            // --- kretanje ---
            var unos = Vector2.ClampMagnitude(Unos.Kretanje, 1f);
            var poz = transform.position;
            bool lava;
            float voda = igra.NivoVode(poz, out lava), tlo = igra.Visina(poz);
            bool pliva = !lava && voda - tlo > 1.15f && poz.y < voda - 0.85f;
            bool trci = Unos.Trci;
            float cilj = pliva ? plivanje : trci ? trk : hod;
            brzina = Mathf.Lerp(brzina, unos.magnitude > 0.08f ? cilj * unos.magnitude : 0f, 1f - Mathf.Exp(-12f * dt));
            if (unos.magnitude > 0.08f)
                smer = Mathf.Atan2(unos.x, unos.y) * Mathf.Rad2Deg + igra.kamera.okret;
            if (napad < 0f) ugao = Mathf.LerpAngle(ugao, smer, 1f - Mathf.Exp(-14f * dt));

            var pomak = Quaternion.Euler(0f, smer, 0f) * Vector3.forward * (brzina * (napad >= 0f ? 0.45f : 1f));
            if (pliva)
            {
                vy = Mathf.Lerp(vy, (voda - 1.12f - poz.y) * 6f, 0.3f);
                uVazduhu = 0f;
            }
            else
            {
                if (telo.isGrounded) { uVazduhu = 0f; if (vy < 0f) vy = -4f; }
                else uVazduhu += dt;
                if (Unos.Pritisnuto(Dugme.Skok) && uVazduhu < 0.15f) { vy = skok; uVazduhu = 1f; }
                vy -= gravitacija * dt;
            }
            pomak.y = vy;
            telo.Move(pomak * dt);
            poz = igra.UGranicama(transform.position);
            if ((poz - transform.position).sqrMagnitude > 1e-6f) { telo.enabled = false; transform.position = poz; telo.enabled = true; }

            if (lava && poz.y < voda + 0.4f) Povredi(22f * dt, true);
            if (Rang == 2) Izleci(2.4f * dt);
            if (Mrtav) return;

            // --- borba ---
            VrtlogZa = Mathf.Max(0f, VrtlogZa - dt);
            if (Unos.Pritisnuto(Dugme.Vrtlog) && VrtlogZa <= 0f && !pliva)
            {
                vrtlog = 0.62f;
                VrtlogZa = pauzaVrtloga;
                napad = -1f;
                pogodjeni.Clear();
                igra.Zvuk(true, 0.6f);
            }
            if (Unos.Udarac && napad < 0f && vrtlog <= 0f && !pliva)
            {
                napad = 0f;
                noviNapad = true;
                strana = -strana;
                pogodjeni.Clear();
                var n = igra.Najblizi(poz, 5.2f);
                if (n != null)
                {
                    var d = n.transform.position - poz;
                    ugao = smer = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                }
                igra.Zvuk(true, 1f);
            }
            float domet = 2.35f + 0.22f * Rang;
            if (napad >= 0f)
            {
                napad += dt / trajanjeUdarca;
                if (napad > 0.3f && napad < 0.7f) Pogodi(domet, 66f, 1f);
                if (napad >= 1f) napad = -1f;
            }
            if (vrtlog > 0f)
            {
                vrtlog -= dt;
                Pogodi(domet + 0.5f, 180f, 1.35f);
            }

            ranjen = Mathf.Max(0f, ranjen - dt);
            k.Vidljiv(ranjen <= 0f || (int)(ranjen * 18f) % 2 == 0);
            float okretVrtloga = vrtlog > 0f ? (0.62f - vrtlog) / 0.62f * 720f : 0f;
            transform.rotation = Quaternion.Euler(0f, ugao + okretVrtloga, 0f);
            Animiraj(dt, pliva, trci);

            bool vidiSe = vrtlog > 0f || (napad > 0.3f && napad < 0.75f);
            zamah.SetActive(vidiSe);
            if (vidiSe) zamah.transform.localScale = Vector3.one * (domet / 2.35f);
        }

        void Pogodi(float domet, float luk, float mnozilac)
        {
            var igra = Igra.I;
            for (int i = igra.neprijatelji.Count - 1; i >= 0; i--)
            {
                var n = igra.neprijatelji[i];
                if (n.Mrtav || pogodjeni.Contains(n)) continue;
                var d = n.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 2.6f) continue;
                d.y = 0f;
                if (d.magnitude > domet + n.velicina * 0.35f) continue;
                if (luk < 180f && Mathf.Abs(Mathf.DeltaAngle(ugao, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) > luk) continue;
                pogodjeni.Add(n);
                if (Rang == 3) Izleci(3f);
                n.Pogodjen(stetaPoRangu[Rang] * mnozilac * Random.Range(0.88f, 1.12f), d.normalized);
            }
        }

        void Animiraj(float dt, bool pliva, bool trci)
        {
            if (k.ImaAnimacije)
            {
                if (vrtlog > 0f) k.Pusti("Sword_Attack", 0f, 0f, 0.55f);
                else if (napad >= 0f)
                {
                    // Od 0.21 s (mač ide gore) do 0.76 s (mač je dole). Sečivo prolazi kad i Pogodi.
                    k.Pusti("Sword_Attack", 0.05f, 0.55f / trajanjeUdarca, 0.21f, noviNapad);
                    noviNapad = false;
                }
                else if (pliva) k.Pusti(brzina > 0.4f ? "Swim_Fwd_Loop" : "Swim_Idle_Loop", 0.25f);
                else if (uVazduhu > 0.2f) k.Pusti("Jump_Loop", 0.12f);
                else if (brzina > 6.2f) k.Pusti("Sprint_Loop", 0.15f, brzina / 7.6f);
                else if (brzina > 2.6f) k.Pusti("Jog_Fwd_Loop", 0.15f, brzina / 4.6f);
                else if (brzina > 0.3f) k.Pusti("Walk_Loop", 0.15f, Mathf.Max(0.7f, brzina / 1.6f));
                else k.Pusti("Idle_Loop", 0.2f);
                return;
            }
            if (k["body"] == null) return;
            korak += dt * (3.2f + brzina * 1.25f);
            float a = Mathf.Min(1f, brzina / 5f) * (trci ? 0.95f : 0.65f), s = Mathf.Sin(korak), c = Mathf.Cos(korak);
            bool skace = uVazduhu > 0.2f && !pliva;
            float teloY = 0f;

            k.Rot("lL", skace ? -0.7f : -s * a);
            k.Rot("lR", skace ? 0.3f : s * a);
            k.Rot("kL", skace ? 1f : Mathf.Max(0f, c) * a * 1.3f);
            k.Rot("kR", skace ? 0.7f : Mathf.Max(0f, -c) * a * 1.3f);
            k.Rot("aL", s * a * 0.9f, 0f, 0.12f);
            k.Rot("fL", -0.35f - a * 0.5f);
            k.Rot("aR", -s * a * 0.45f - 0.12f, 0f, -0.16f);
            k.Rot("fR", -0.55f);
            k.Rot("cape", 0.12f + Mathf.Min(1.05f, brzina * 0.1f) + Mathf.Sin(korak * 1.3f) * 0.05f * (1f + a) + (skace ? 0.4f : 0f));
            k.Rot("head", 0f, Mathf.Sin(Time.time * 0.7f) * 0.12f * (1f - a));

            if (napad >= 0f)
            {
                float e = napad < 0.28f ? -napad / 0.28f * 0.6f
                    : napad < 0.66f ? Mathf.Lerp(-0.6f, 1f, (napad - 0.28f) / 0.38f)
                    : Mathf.Lerp(1f, 0f, (napad - 0.66f) / 0.34f);
                k.Rot("aR", -1.45f, e * 1.25f * strana, -0.1f);
                k.Rot("fR", -0.12f);
                k.Rot("aL", 0.5f, 0f, 0.12f);
                teloY = e * 0.6f * strana;
            }
            if (vrtlog > 0f)
            {
                k.Rot("aR", -1.5f, 0f, -1.2f);
                k.Rot("fR", 0f);
                k.Rot("aL", 0f, 0f, 1.2f);
            }
            k.Rot("body", pliva ? 0.75f : a * (trci ? 0.2f : 0.08f), teloY);
            k["body"].localPosition = new Vector3(0f, 0.86f + Mathf.Abs(c) * a * 0.06f, 0f);
        }
    }
}
