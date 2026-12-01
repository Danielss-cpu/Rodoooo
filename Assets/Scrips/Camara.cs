using UnityEngine;

[RequireComponent(typeof(Camera))]
public class Camara : MonoBehaviour
{
    public Transform jugador;
    public float distancia = 3f;
    public float altura = 1f;
    public float sensibilidad = 2f;
    public float inclinacionInicial = 15f;
    public float radioColision = 0.2f;
    public LayerMask capasObstaculos = ~0;
    private float rotacionX;
    private float rotacionY;
    private float distanciaActual;
    private readonly RaycastHit[] impactos = new RaycastHit[32];

    private void Start()
    {
        if (jugador == null)
        {
            Jugador objetivo = FindFirstObjectByType<Jugador>();
            if (objetivo != null) jugador = objetivo.transform;
        }
        if (jugador == null)
        {
            Debug.LogError("Asigna el jugador a la camara.", this);
            enabled = false;
            return;
        }
        rotacionY = jugador.eulerAngles.y;
        rotacionX = inclinacionInicial;
        distanciaActual = distancia;
        BloquearCursor(true);
        camara();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) BloquearCursor(false);
        else if (Input.GetMouseButtonDown(0)) BloquearCursor(true);
        if (Cursor.lockState != CursorLockMode.Locked) return;
        rotacionY += Input.GetAxis("Mouse X") * sensibilidad;
        rotacionX = Mathf.Clamp(rotacionX - Input.GetAxis("Mouse Y") * sensibilidad, -30f, 60f);
    }

    private void LateUpdate() { camara(); }

    public void camara()
    {
        if (jugador == null) return;
        Quaternion rotacion = Quaternion.Euler(rotacionX, rotacionY, 0f);
        Vector3 objetivo = jugador.position + Vector3.up * altura;
        Vector3 direccion = -(rotacion * Vector3.forward);
        float distanciaLibre = Mathf.Max(0.1f, distancia);
        int cantidad = Physics.SphereCastNonAlloc(objetivo, radioColision, direccion,
            impactos, distanciaLibre, capasObstaculos, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cantidad; i++)
        {
            if (impactos[i].collider.transform.IsChildOf(jugador)) continue;
            distanciaLibre = Mathf.Min(distanciaLibre, Mathf.Max(0.05f, impactos[i].distance - 0.05f));
        }
        // El rayo cubre el caso en que la esfera empieza solapando una pared cercana.
        cantidad = Physics.RaycastNonAlloc(objetivo, direccion, impactos, distancia,
            capasObstaculos, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cantidad; i++)
        {
            if (impactos[i].collider.transform.IsChildOf(jugador)) continue;
            distanciaLibre = Mathf.Min(distanciaLibre,
                Mathf.Max(0.05f, impactos[i].distance - radioColision - 0.05f));
        }
        // Acercar inmediatamente ante una pared y recuperar la distancia con suavidad.
        distanciaActual = distanciaLibre < distanciaActual ? distanciaLibre :
            Mathf.Lerp(distanciaActual, distanciaLibre, 1f - Mathf.Exp(-10f * Time.deltaTime));
        transform.SetPositionAndRotation(objetivo + direccion * distanciaActual, rotacion);
    }

    private void BloquearCursor(bool bloquear)
    {
        Cursor.lockState = bloquear ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !bloquear;
    }

    private void OnDisable() { BloquearCursor(false); }
    private void OnApplicationFocus(bool tieneFoco)
    {
        if (!tieneFoco) BloquearCursor(false);
    }
}
