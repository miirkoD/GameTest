using UnityEngine;

namespace SlimeIgra
{
    public class Neprijatelj : MonoBehaviour
    {
        public string vrsta = "goblin";
        public float zivot = 36f, steta = 8f, brzina = 4.1f, domet = 1.7f, velicina = 1f;
        public int iskustvo = 1;

        public bool Mrtav { get { return umire > 0f; } }

        Kostur k;
        float umire, osamucen, bljesak, zamahuje, pauza, vreme, rodjen, ugao;
        bool svetli;
        float zavrsava;
        Vector3 odbacen, lutanje;

        void Start()
        {
            k = new Kostur(transform);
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
                if (t != null) t.localRotation = Kostur.Ugao(-(1f - umire / 0.45f) * 1.4f, 0f, 0f);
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
                        if (d < domet + 0.7f && Mathf.Abs(dy) < 2f) igra.igrac.Povredi(steta * Random.Range(0.85f, 1.15f));
                        pauza = Random.Range(1.1f, 1.8f);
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
                    v = brzina * 0.3f;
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
            transform.rotation = Quaternion.Euler(0f, ugao, 0f);
            transform.localScale = Vector3.one * (velicina * Mathf.Clamp(rodjen * 3f, 0.01f, 1f));
            Animiraj(v);
        }

        void Animiraj(float v)
        {
            float w = zamahuje > 0f ? 1f - zamahuje / 0.48f : 0f, f = vreme * (v > 2f ? 11f : 5f), a = v > 0f ? (v > 2f ? 0.8f : 0.35f) : 0f;
            if (k.ImaAnimacije)
            {
                if (osamucen > 0f) k.Pusti("Hit_Chest", 0.05f, 1.4f);
                else if (zamahuje > 0f) { k.Pusti("Sword_Attack", 0.08f, 1.1f, 0.1f * 1.53f); zavrsava = 0.45f; }
                else if (zavrsava > 0f) zavrsava -= Time.deltaTime; // zamah se vidi do kraja
                else if (v > 2f) k.Pusti("Jog_Fwd_Loop", 0.15f, v / (3.4f * velicina));
                else if (v > 0f) k.Pusti("Walk_Loop", 0.2f);
                else k.Pusti("Idle_Loop", 0.2f);
                return;
            }
            var b = k["body"];
            if (k["blob"] != null) // sluz skače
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
