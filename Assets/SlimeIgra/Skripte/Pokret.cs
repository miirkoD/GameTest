using UnityEngine;

namespace SlimeIgra
{
    // Krila vetrenjače se okreću, čamci se ljuljaju na vodi.
    public class Pokret : MonoBehaviour
    {
        public enum Vrsta { Krila, Camac }
        public Vrsta vrsta;
        public float brzina = 14f;

        Vector3 mesto;
        Quaternion ugao;

        void Start()
        {
            mesto = transform.localPosition;
            ugao = transform.localRotation;
        }

        void Update()
        {
            if (vrsta == Vrsta.Krila) { transform.Rotate(0f, brzina * Time.deltaTime, 0f, Space.Self); return; }
            float t = Time.time + mesto.x * 0.7f;
            transform.localPosition = mesto + Vector3.up * (Mathf.Sin(t * 1.1f) * 0.07f);
            transform.localRotation = ugao * Quaternion.Euler(Mathf.Sin(t * 0.9f) * 3f, 0f, Mathf.Sin(t * 0.7f) * 1.5f);
        }
    }
}
