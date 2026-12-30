using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace SlimeIgra
{
    public enum Dugme { Skok, Vrtlog, Kamera, Mapa, Stil, Pomoc, Jedan, Dva, Tri, Cetiri, Izlaz }

    // Jedno mesto za sve komande. Radi i sa novim i sa starim Unity sistemom za unos.
    public static class Unos
    {
        // Komande iz alata Mapa > Alati (probe bez tastature).
        public static bool Proba, ProbaTrci;
        public static Vector2 ProbaKretanje;
        public static int ProbaDugme = -1;
#if ENABLE_LEGACY_INPUT_MANAGER
        static readonly KeyCode[] Tasteri = { KeyCode.Space, KeyCode.E, KeyCode.C, KeyCode.M, KeyCode.R, KeyCode.H,
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Escape };
        static float Osa(KeyCode a, KeyCode b, KeyCode c, KeyCode d)
        {
            return (Input.GetKey(a) || Input.GetKey(b) ? 1f : 0f) - (Input.GetKey(c) || Input.GetKey(d) ? 1f : 0f);
        }
        public static Vector2 Kretanje
        {
            get
            {
                if (ProbaKretanje != Vector2.zero) return ProbaKretanje;
                return new Vector2(Osa(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow),
                    Osa(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow));
            }
        }
        public static bool Trci { get { return ProbaTrci || Input.GetKey(KeyCode.LeftShift); } }
        public static bool Udarac { get { return Proba || Input.GetMouseButton(0); } }
        public static bool Klik { get { return Input.GetMouseButtonDown(0); } }
        public static bool OkreceKameru { get { return Input.GetMouseButton(1); } }
        public static float MisX { get { return Input.GetAxisRaw("Mouse X") * 12f; } }
        public static float Tockic { get { return Mathf.Clamp(Input.mouseScrollDelta.y, -1f, 1f); } }
        public static Vector2 Mis { get { return Input.mousePosition; } }
        public static bool Pritisnuto(Dugme d) { return ProbaDugme == (int)d || Input.GetKeyDown(Tasteri[(int)d]); }
#else
        static readonly Key[] Tasteri = { Key.Space, Key.E, Key.C, Key.M, Key.R, Key.H,
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Escape };
        static bool Drzi(Key k) { return Keyboard.current != null && Keyboard.current[k].isPressed; }
        static float Osa(Key a, Key b, Key c, Key d)
        {
            return (Drzi(a) || Drzi(b) ? 1f : 0f) - (Drzi(c) || Drzi(d) ? 1f : 0f);
        }
        public static Vector2 Kretanje
        {
            get { return ProbaKretanje != Vector2.zero ? ProbaKretanje : new Vector2(Osa(Key.D, Key.RightArrow, Key.A, Key.LeftArrow), Osa(Key.W, Key.UpArrow, Key.S, Key.DownArrow)); }
        }
        public static bool Trci { get { return ProbaTrci || Drzi(Key.LeftShift); } }
        public static bool Udarac { get { return Proba || (Mouse.current != null && Mouse.current.leftButton.isPressed); } }
        public static bool Klik { get { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; } }
        public static bool OkreceKameru { get { return Mouse.current != null && Mouse.current.rightButton.isPressed; } }
        public static float MisX { get { return Mouse.current != null ? Mouse.current.delta.ReadValue().x : 0f; } }
        public static float Tockic { get { return Mouse.current != null ? Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1f, 1f) : 0f; } }
        public static Vector2 Mis { get { return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero; } }
        public static bool Pritisnuto(Dugme d) { return ProbaDugme == (int)d || (Keyboard.current != null && Keyboard.current[Tasteri[(int)d]].wasPressedThisFrame); }
#endif
    }
}
