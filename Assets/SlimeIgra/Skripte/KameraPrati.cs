using UnityEngine;

namespace SlimeIgra
{
    public class KameraPrati : MonoBehaviour
    {
        [System.Serializable]
        public class Pogled { public string naziv; public float nagib; public float daljina; public float visina; }

        public Pogled[] pogledi =
        {
            new Pogled { naziv = "Kao Diablo", nagib = 53f, daljina = 17f, visina = 1f },
            new Pogled { naziv = "Pravo odozgo", nagib = 86f, daljina = 24f, visina = 1f },
            new Pogled { naziv = "Iza leđa", nagib = 17f, daljina = 7f, visina = 1.7f }
        };
        public int izabran;
        public float okret = 35f;
        public float zum = 1f;

        Vector3 meta;
        float nagib = 53f, daljina = 17f;

        public string Sledeci()
        {
            izabran = (izabran + 1) % pogledi.Length;
            zum = 1f;
            return pogledi[izabran].naziv;
        }

        public void Odmah()
        {
            var p = pogledi[izabran];
            nagib = p.nagib;
            daljina = p.daljina * zum;
            if (Igra.I != null) meta = Igra.I.igrac.transform.position + Vector3.up * p.visina;
        }

        void LateUpdate()
        {
            var igra = Igra.I;
            if (igra == null) return;
            var p = pogledi[izabran];
            if (!igra.Pauza)
            {
                if (Unos.OkreceKameru) okret += Unos.MisX * 0.25f;
                zum = Mathf.Clamp(zum * (1f - Unos.Tockic * 0.1f), 0.5f, 2.2f);
            }
            float dt = Time.unscaledDeltaTime;
            nagib = Mathf.Lerp(nagib, p.nagib, 1f - Mathf.Exp(-7f * dt));
            daljina = Mathf.Lerp(daljina, p.daljina * zum, 1f - Mathf.Exp(-7f * dt));
            meta = Vector3.Lerp(meta, igra.igrac.transform.position + Vector3.up * p.visina, 1f - Mathf.Exp(-12f * dt));

            var rot = Quaternion.Euler(nagib, okret, 0f);
            var poz = meta - rot * Vector3.forward * daljina;
            poz.y = Mathf.Max(poz.y, igra.Visina(poz) + 0.7f, igra.more + 0.6f);
            transform.position = poz;
            transform.rotation = Quaternion.LookRotation(meta - poz, rot * Vector3.up);

            // Šejder pravi rupu u drveću i zgradama koje zaklanjaju lika.
            Shader.SetGlobalVector("_IgraRupa", new Vector4(Vector3.Distance(poz, meta), 3.2f / Mathf.Max(daljina, 1f), 0f, 0f));
        }

        void OnDisable() { Shader.SetGlobalVector("_IgraRupa", Vector4.zero); }
    }
}
