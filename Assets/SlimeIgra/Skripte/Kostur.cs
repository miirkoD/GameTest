using System.Collections.Generic;
using UnityEngine;

namespace SlimeIgra
{
    // Delovi modela po imenu (telo, ruke, noge), da animacija iz koda zna šta da pomera.
    public class Kostur
    {
        readonly Dictionary<string, Transform> delovi = new Dictionary<string, Transform>();
        readonly List<Renderer> crtaci = new List<Renderer>();
        readonly List<Material[]> materijali = new List<Material[]>();
        readonly Animator animator;
        string stanje = "";

        // Novi likovi imaju pravi skelet i animacije; stari (vuk, sluz) se pomeraju iz koda.
        public bool ImaAnimacije { get { return animator != null; } }

        public Kostur(Transform koren)
        {
            animator = koren.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController == null) animator = null;
            foreach (var t in koren.GetComponentsInChildren<Transform>(true)) delovi[t.name] = t;
            foreach (var r in koren.GetComponentsInChildren<Renderer>(true))
            {
                crtaci.Add(r);
                materijali.Add(r.sharedMaterials);
            }
        }

        public Transform this[string ime]
        {
            get { Transform t; return delovi.TryGetValue(ime, out t) ? t : null; }
        }

        public void Pusti(string ime, float prelaz = 0.12f, float brzina = 1f, float od = 0f, bool iznova = false)
        {
            if (animator == null) return;
            animator.speed = brzina;
            if (stanje == ime && !iznova) return;
            stanje = ime;
            if (prelaz <= 0f) animator.Play(ime, 0, od);
            else animator.CrossFadeInFixedTime(ime, prelaz, 0, od); // od = sekunde od početka animacije
        }

        public void Rot(string ime, float x, float y = 0f, float z = 0f)
        {
            var t = this[ime];
            if (t != null) t.localRotation = Ugao(x, y, z);
        }

        // Uglovi su u radijanima.
        public static Quaternion Ugao(float x, float y, float z)
        {
            return Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up)
                * Quaternion.AngleAxis(-z * Mathf.Rad2Deg, Vector3.forward);
        }

        public void Bljesni(Material m)
        {
            for (int i = 0; i < crtaci.Count; i++)
            {
                if (m == null) { crtaci[i].sharedMaterials = materijali[i]; continue; }
                var niz = new Material[materijali[i].Length];
                for (int j = 0; j < niz.Length; j++) niz[j] = m;
                crtaci[i].sharedMaterials = niz;
            }
        }

        public void Vidljiv(bool da)
        {
            foreach (var r in crtaci) r.enabled = da;
        }
    }
}
