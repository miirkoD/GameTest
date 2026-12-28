using UnityEngine;

// Oznaka lokacije. Vidi se samo u Scene prozoru, ne i u igri.
public class MestoNaMapi2 : MonoBehaviour
{
    public Vector2 poluprecnik;

    void OnDrawGizmos()
    {
        Vector3 vrh = transform.position + Vector3.up * 40f;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, vrh);
        Gizmos.DrawSphere(vrh, 4f);
        if (poluprecnik.x > 0f)
            Gizmos.DrawWireCube(transform.position, new Vector3(poluprecnik.x * 2f, 1f, poluprecnik.y * 2f));
#if UNITY_EDITOR
        UnityEditor.Handles.Label(vrh + Vector3.up * 8f, name);
#endif
    }
}
