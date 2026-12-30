using UnityEngine;

namespace SlimeIgra
{
    public class Neprijatelj : MonoBehaviour
    {
        public string vrsta = "goblin";
        public float zivot = 36f, steta = 8f, brzina = 4.1f, domet = 1.7f, velicina = 1f;
        public int iskustvo = 1;

        public bool Mrtav { get { return umire > 0f; } }

        bool Vuk { get { return vrsta == "wolf"; } }

        Kostur k;
        float umire, osamucen, bljesak, zamahuje, pauza, vreme, rodjen, ugao, nagib;
        bool svetli;
        float zavrsava;
        Vector3 odbacen, lutanje, kapaMesto;

        void Start()
        {
            k = new Kostur(transform);
            if (k["kapa"] != null) kapaMesto = k["kapa"].localPosition;
            vreme = Random.value * 9f;
            ugao = Random.value * 360f;
            lutanje = transform.position;
            transform.localScale = Vector3.one * 0.01f;
        }

        public void Pogodjen(float kolicina, Vector3 smer)
        {
            zivot -= kolicina;
            osamucen = 0.22f;
            bljesak = 0.12f;
            zamahuje = 0f;
            odbacen = smer * (9f / velicina);
            Igra.I.Broj(transform.position + Vector3.up * (1.6f * velicina), Mathf.RoundToInt(kolicina).ToString(), new Color(1f, 0.95f, 0.77f));
            Igra.I.Zvuk(false, 1f);
            if (zivot > 0f) return;
            umire = k != null && k.ImaAnimacije ? 1.5f : 0.45f;
            Igra.I.Pobedjen(this);
        }

        // Igrač je dočekao udarac štitom.
        public void Odbijen(Vector3 smer)
        {
            osamucen = 0.4f;
            pauza = 1.1f;
            odbacen = smer * (7f / velicina);
        }

        void Idi(Vector3 pomak)
        {
            var igra = Igra.I;
            var p = igra.UGranicama(transform.position + pomak);
            bool lava;
            if (igra.Visina(p) < igra.NivoVode(new Vector3(p.x, igra.Visina(p), p.z), out lava) - 0.5f) { lutanje = transform.position - pomak.normalized * 8f; return; }
            transform.position = p;
        }

        void Update()
        {
            var igra = Igra.I;
            if (igra == null || igra.Pauza) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            vreme += dt;
            rodjen += dt;

            if (Mrtav)
            {
                umire -= dt;
                k.Bljesni(null);
                k.Pusti("Death01", 0.08f, 1.8f);
                var t = k["body"];
                if (k["kapa"] != null) // med se razlije, pečurka padne
                {
                    float q = 1f - Mathf.Clamp01(umire / 0.45f);
                    k["blob"].localScale = new Vector3(1f + q * 0.7f, 1f - q * 0.85f, 1f + q * 0.7f);
                    k["kapa"].localPosition = kapaMesto + Vector3.down * (kapaMesto.y * 0.85f * q);
                    k.Rot("kapa", q * 1.2f);
                    k["ruka0"].localScale = k["ruka1"].localScale = Vector3.one * (1f - q);
                }
                else if (t != null) t.localRotation = Kostur.Ugao(-(1f - umire / 0.45f) * 1.4f, 0f, 0f);
                if (umire <= 0f) igra.Ukloni(this);
                return;
            }

            bljesak -= dt; pauza -= dt; osamucen -= dt;
            if (bljesak > 0f != svetli) { svetli = !svetli; k.Bljesni(svetli ? igra.bljesak : null); }

            var ka = igra.igrac.transform.position - transform.position;
            float dy = ka.y;
            ka.y = 0f;
            float d = ka.magnitude, v = 0f;
            if (d > 75f) { igra.Ukloni(this); return; }

            if (odbacen.sqrMagnitude > 0.01f) { Idi(odbacen * dt); odbacen *= Mathf.Exp(-8f * dt); }
            if (osamucen <= 0f && !igra.igrac.Mrtav)
            {
                if (zamahuje > 0f)
                {
                    zamahuje -= dt;
                    if (zamahuje <= 0f)
                    {
                        if (d < domet + 0.7f && Mathf.Abs(dy) < 2f) { pauza = Random.Range(1.1f, 1.8f); igra.igrac.Povredi(steta * Random.Range(0.85f, 1.15f), false, this); }
                        else pauza = Random.Range(1.1f, 1.8f);
                    }
                }
                else if (d < 21f)
                {
                    ugao = Mathf.LerpAngle(ugao, Mathf.Atan2(ka.x, ka.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-8f * dt));
                    if (d > domet) v = brzina;
                    else if (pauza <= 0f) zamahuje = 0.48f;
                }
                else
                {
                    var do_ = lutanje - transform.position;
                    do_.y = 0f;
                    if (do_.magnitude < 1f || Random.value < dt * 0.15f)
                        lutanje = transform.position + new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
                    ugao = Mathf.LerpAngle(ugao, Mathf.Atan2(do_.x, do_.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-4f * dt));
                    v = brzina * (Vuk ? 0.22f : 0.3f);
                }
                if (v > 0f) Idi(Quaternion.Euler(0f, ugao, 0f) * Vector3.forward * (v * dt));

                foreach (var n in igra.neprijatelji)
                {
                    if (n == this || n.Mrtav) continue;
                    var o = transform.position - n.transform.position;
                    o.y = 0f;
                    float q = o.magnitude, m = 0.55f * (velicina + n.velicina);
                    if (q < m && q > 0.01f) transform.position += o / q * ((m - q) * 0.5f);
                }
            }

            var p = transform.position;
            p.y = igra.Tlo(p);
            transform.position = p;
            if (Vuk && k.ImaAnimacije) // četiri noge: telo prati nagib terena
            {
                var f = Quaternion.Euler(0f, ugao, 0f) * Vector3.forward * (0.45f * velicina);
                float n = Mathf.Atan2(igra.Tlo(p - f) - igra.Tlo(p + f), 0.9f * velicina) * Mathf.Rad2Deg;
                nagib = Mathf.Lerp(nagib, Mathf.Clamp(n, -32f, 32f), 1f - Mathf.Exp(-9f * dt));
            }
            transform.rotation = Quaternion.Euler(nagib, ugao, 0f);
            transform.localScale = Vector3.one * (velicina * Mathf.Clamp(rodjen * 3f, 0.01f, 1f));
            Animiraj(v);
        }

        void Animiraj(float v)
        {
            float w = zamahuje > 0f ? 1f - zamahuje / 0.48f : 0f, f = vreme * (v > 2f ? 11f : 5f), a = v > 0f ? (v > 2f ? 0.8f : 0.35f) : 0f;
            if (k.ImaAnimacije)
            {
                if (osamucen > 0f) k.Pusti("Hit_Chest", 0.05f, 1.4f);
                else if (zamahuje > 0f) { k.Pusti("Sword_Attack", 0.08f, Vuk ? 1.1f : 0.95f, Vuk ? 0.04f : 0.02f); zavrsava = 0.45f; }
                else if (zavrsava > 0f) zavrsava -= Time.deltaTime; // zamah se vidi do kraja
                else if (v > 2f) k.Pusti("Jog_Fwd_Loop", 0.15f, v / ((Vuk ? 3.8f : 3.4f) * velicina));
                else if (v > 0f) k.Pusti("Walk_Loop", 0.2f, Vuk ? v / (1.05f * velicina) : 1f);
                else k.Pusti("Idle_Loop", 0.2f);
                return;
            }
            var b = k["body"];
            if (k["kapa"] != null) // sluz sa pečurkom: skakuće, gnječi se, kapa i ručice kasne
            {
                float faza = v > 0f ? f * 0.55f : vreme * 2.4f, sk = v > 0f ? Mathf.Abs(Mathf.Sin(faza)) : 0f, brz = v > 0f ? Mathf.Cos(faza) * Mathf.Sign(Mathf.Sin(faza)) : 0f;
                float dah = v > 0f ? 0f : Mathf.Sin(faza) * 0.03f, dole = v > 0f ? Mathf.Clamp01(1f - sk * 3.5f) : 0f;
                float ist = 1f + dah + Mathf.Abs(brz) * 0.10f * sk - dole * 0.20f, nap = w > 0f ? Mathf.Sin(w * Mathf.PI) : 0f;
                float zamah = w > 0f ? (w < 0.5f ? -w * 0.5f : (w - 0.5f) * 1.6f) : 0f;
                ist -= w > 0f && w < 0.5f ? w * 0.5f : 0f;
                float sir = 1f / Mathf.Sqrt(Mathf.Max(0.3f, ist));
                b.localPosition = new Vector3(0f, sk * 0.34f + (w > 0.5f ? Mathf.Sin((w - 0.5f) * 2f * Mathf.PI) * 0.25f : 0f), zamah * 0.7f);
                b.localScale = new Vector3(sir, ist, sir);
                b.localRotation = Kostur.Ugao((v > 0f ? brz * -0.14f : 0f) + zamah * 0.35f, 0f, v > 0f ? 0f : Mathf.Sin(vreme * 1.3f) * 0.03f);
                k.Rot("kapa", -0.13f + (v > 0f ? brz * 0.22f : Mathf.Sin(faza - 0.9f) * 0.05f) - nap * 0.2f, 0f, Mathf.Sin(vreme * (v > 0f ? 6f : 1.3f) - 0.8f) * 0.07f);
                float ruke = v > 0f ? sk * 0.9f : 0.06f * Mathf.Sin(faza) + nap * 1.1f;
                k.Rot("ruka0", 0f, 0f, 0.32f + ruke);
                k.Rot("ruka1", 0f, 0f, -0.32f - ruke);
            }
            else if (k["blob"] != null) // stari sluz
            {
                float h = v > 0f ? Mathf.Abs(Mathf.Sin(f * 0.55f)) : 0.1f + 0.05f * Mathf.Sin(vreme * 3f), l = w > 0f ? 1f + Mathf.Sin(w * Mathf.PI) * 0.35f : 1f;
                b.localPosition = new Vector3(0f, (v > 0f ? h * 0.55f : 0f) + (w > 0.6f ? (w - 0.6f) * 1.2f : 0f), 0f);
                b.localScale = new Vector3((1.12f - h * 0.2f) * l, (0.86f + h * 0.3f) / l, (1.12f - h * 0.2f) * l);
            }
            else if (k["legs0"] != null) // vuk
            {
                for (int i = 0; i < 4; i++) k.Rot("legs" + i, Mathf.Sin(f + (i == 1 || i == 2 ? Mathf.PI : 0f)) * a);
                k.Rot("body", w > 0f ? -0.35f * Mathf.Sin(w * Mathf.PI) : 0f);
                b.localPosition = new Vector3(0f, b.localPosition.y, w > 0.6f ? (w - 0.6f) * 1.5f : 0f);
            }
            else
            {
                float s = Mathf.Sin(f) * a;
                k.Rot("lL", s);
                k.Rot("lR", -s);
                k.Rot("aL", -s);
                k.Rot("aR", w > 0f ? -2.6f * Mathf.Sin(Mathf.Min(1f, w * 1.4f) * Mathf.PI / 2f) + (w > 0.8f ? (w - 0.8f) * 11f : 0f) : s * 0.6f - 0.35f);
                k.Rot("body", a * 0.18f);
            }
        }
    }
}
