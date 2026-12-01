using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class Jugador : MonoBehaviour
{
    [Header("Componentes")]
    public Rigidbody rb;
    public Transform eje;
    public Animator ani;
    [Header("Configuraciones")]
    public float velocidad = 3f;
    public float velocidadCaminar = 3f;
    public float velocidadCorrer = 7f;
    public float fuerzaSalto = 8f;
    public bool enSuelo;
    public float velocidadGiro = 12f;
    public LayerMask capasSuelo = ~0;

    [Header("Ataque")]
    public float intervaloAtaque = 0.5f;
    public float danoAtaque = 34f;
    public float alcanceAtaque = 2.2f;
    [Range(0f, 180f)] public float anguloAtaque = 110f;

    [Header("Vida")]
    public float vidaMaxima = 100f;
    public float VidaActual { get; private set; }
    public bool Muerto => VidaActual <= 0f;
    public EfectoDano Efecto { get; private set; }

    private CapsuleCollider capsula;
    private Vector2 entrada;
    private float saltoPendienteHasta = -1f;
    private float siguienteAtaque;
    private bool golpePendiente;
    private float cancelarGolpe;
    private readonly RaycastHit[] impactos = new RaycastHit[16];

    public bool Atacando
    {
        get
        {
            return ani != null && (ani.GetCurrentAnimatorStateInfo(0).IsTag("Ataque") ||
                (ani.IsInTransition(0) && ani.GetNextAnimatorStateInfo(0).IsTag("Ataque")));
        }
    }

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (ani == null) ani = GetComponentInChildren<Animator>();
        if (eje == null && Camera.main != null) eje = Camera.main.transform;
        capsula = GetComponent<CapsuleCollider>();
        rb.constraints |= RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        if (ani != null) ani.applyRootMotion = false;
        velocidad = velocidadCaminar;
        VidaActual = vidaMaxima;
        Efecto = GetComponent<EfectoDano>();
        if (Efecto == null) Efecto = gameObject.AddComponent<EfectoDano>();
    }

    private void Update()
    {
        if (Muerto)
        {
            if (Input.GetKeyDown(KeyCode.R))
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            return;
        }
        ResolverGolpe();
        entrada = Vector2.ClampMagnitude(new Vector2(
            Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
        CambioVelocidad();
        Acciones();
    }

    private void FixedUpdate()
    {
        if (Muerto) return;
        ComprobarSuelo();
        if (saltoPendienteHasta >= Time.time && enSuelo && !Atacando)
        {
            saltoPendienteHasta = -1f;
            rb.velocity = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
            rb.AddForce(Vector3.up * fuerzaSalto, ForceMode.Impulse);
            enSuelo = false;
            if (ani != null) ani.SetTrigger("saltar");
        }
        Movimiento();
        if (ani != null)
        {
            ani.SetBool("enSuelo", enSuelo);
            ani.SetBool("descender", !enSuelo && rb.velocity.y < -0.1f);
        }
    }

    private void ComprobarSuelo()
    {
        enSuelo = false;
        if (rb.velocity.y > 0.1f) return;
        Vector3 escala = transform.lossyScale;
        float radio = capsula.radius * Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.z));
        float altura = Mathf.Max(capsula.height * Mathf.Abs(escala.y), radio * 2f);
        Vector3 centro = transform.TransformPoint(capsula.center);
        Vector3 origen = centro - Vector3.up * (altura * 0.5f - radio) + Vector3.up * 0.05f;
        int cantidad = Physics.SphereCastNonAlloc(origen, radio * 0.9f, Vector3.down,
            impactos, 0.12f + radio * 0.1f, capasSuelo, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cantidad; i++)
        {
            if (impactos[i].collider.transform.IsChildOf(transform)) continue;
            if (Vector3.Dot(impactos[i].normal, Vector3.up) >= 0.65f)
            {
                enSuelo = true;
                break;
            }
        }
    }

    public void Movimiento()
    {
        // Proyectar cada eje mantiene la velocidad al mirar arriba o abajo.
        Vector3 frente = eje != null ? Vector3.ProjectOnPlane(eje.forward, Vector3.up) : Vector3.forward;
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente);
        Vector3 direccion = frente * entrada.y + derecha * entrada.x;
        if (Atacando) direccion = Vector3.zero;
        if (direccion.sqrMagnitude > 0.001f)
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(direccion),
                1f - Mathf.Exp(-velocidadGiro * Time.fixedDeltaTime)));
        Vector3 movimiento = direccion * velocidad;
        rb.velocity = new Vector3(movimiento.x, rb.velocity.y, movimiento.z);
        if (ani != null) ani.SetBool("caminar", direccion.sqrMagnitude > 0.001f);
    }

    public void CambioVelocidad()
    {
        bool correr = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        velocidad = correr ? velocidadCorrer : velocidadCaminar;
        if (ani != null) ani.SetFloat("modMov", correr ? 1f : 0f);
    }

    public void Acciones()
    {
        if ((Input.GetButtonDown("Fire1") && Cursor.lockState == CursorLockMode.Locked) ||
            Input.GetKeyDown(KeyCode.F))
        {
            if (Atacar()) return;
        }
        if (Input.GetKeyDown(KeyCode.Space) && !Atacando)
            saltoPendienteHasta = Time.time + 0.15f;
    }

    public bool Atacar()
    {
        if (Muerto || ani == null || !enSuelo || Atacando || golpePendiente || Time.time < siguienteAtaque) return false;
        saltoPendienteHasta = -1f;
        siguienteAtaque = Time.time + Mathf.Max(0f, intervaloAtaque);
        ani.SetTrigger("atacar");
        golpePendiente = true;
        cancelarGolpe = Time.time + 2f;
        return true;
    }

    private void ResolverGolpe()
    {
        if (!golpePendiente) return;
        AnimatorStateInfo estado = ani.GetCurrentAnimatorStateInfo(0);
        if (estado.IsTag("Ataque") && estado.normalizedTime >= 0.35f)
        {
            golpePendiente = false;
            // Una sola aplicacion por enemigo y por golpe, aunque tenga varios colliders.
            foreach (Enemigo enemigo in FindObjectsByType<Enemigo>(FindObjectsSortMode.None))
            {
                if (enemigo.Muerto) continue;
                Vector3 diferencia = enemigo.transform.position - transform.position;
                if (Mathf.Abs(diferencia.y) > 2f) continue;
                diferencia.y = 0f;
                if (diferencia.magnitude > alcanceAtaque ||
                    Vector3.Angle(transform.forward, diferencia) > anguloAtaque * 0.5f) continue;
                if (Enemigo.LineaLibre(transform.position + Vector3.up,
                    enemigo.transform.position + Vector3.up, transform, enemigo.transform))
                    enemigo.RecibirDano(danoAtaque);
            }
            // Una sola reaccion por bola en el mismo instante del impacto de la animacion.
            foreach (Bola bola in FindObjectsByType<Bola>(FindObjectsSortMode.None))
                bola.IntentarGolpe(this);
        }
        else if (Time.time > cancelarGolpe) golpePendiente = false;
    }

    public void RecibirDano(float cantidad)
    {
        if (Muerto || cantidad <= 0f) return;
        Efecto.Mostrar(Mathf.Min(cantidad, VidaActual));
        VidaActual = Mathf.Max(0f, VidaActual - cantidad);
        if (!Muerto) return;
        golpePendiente = false;
        entrada = Vector2.zero;
        rb.velocity = Vector3.zero;
        if (ani != null) { ani.SetBool("caminar", false); ani.speed = 0f; }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDisable()
    {
        entrada = Vector2.zero;
        saltoPendienteHasta = -1f;
        golpePendiente = false;
    }
}
