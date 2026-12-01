using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class Bola : MonoBehaviour
{
    [Header("Reaccion al golpe")]
    [Min(0f)] public float fuerzaGolpe = 6f;
    [Min(0f)] public float impulsoVertical = 1.5f;

    private Rigidbody cuerpo;
    private SphereCollider esfera;

    public Vector3 Centro => transform.TransformPoint(esfera.center);

    private void Awake()
    {
        cuerpo = GetComponent<Rigidbody>();
        esfera = GetComponent<SphereCollider>();
    }

    public bool IntentarGolpe(Jugador jugador)
    {
        if (jugador == null || jugador.Muerto || cuerpo.isKinematic) return false;
        Vector3 diferencia = Centro - jugador.transform.position;
        if (Mathf.Abs(diferencia.y) > 2f) return false;
        diferencia.y = 0f;
        if (diferencia.magnitude > jugador.alcanceAtaque ||
            Vector3.Angle(jugador.transform.forward, diferencia) > jugador.anguloAtaque * 0.5f)
            return false;
        if (!Enemigo.LineaLibre(jugador.transform.position + Vector3.up,
            Centro, jugador.transform, transform)) return false;

        Vector3 direccion = diferencia.sqrMagnitude > 0.001f
            ? diferencia.normalized : jugador.transform.forward;
        Vector3 impulso = direccion * fuerzaGolpe + Vector3.up * impulsoVertical;
        // El punto bajo el centro tambien produce giro para que la bola ruede.
        float radio = esfera.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x),
            Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z));
        cuerpo.AddForceAtPosition(impulso, Centro - Vector3.up * radio * 0.5f, ForceMode.Impulse);
        return true;
    }
}
