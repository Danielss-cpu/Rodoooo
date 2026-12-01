using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(CapsuleCollider))]
public class Enemigo : MonoBehaviour
{
    [Header("Componentes")]
    public Animator animador;
    public Jugador jugador;
    [Header("Patrulla y vision")]
    public float radioPatrulla = 10f;
    public float velocidadCaminar = 1.5f;
    public float velocidadCorrer = 4.5f;
    public float distanciaVision = 16f;
    [Range(0f, 360f)] public float anguloVision = 120f;
    public float memoria = 4f;
    [Header("Combate")]
    public float vidaMaxima = 100f;
    public float dano = 12f;
    public float alcanceAtaque = 1.65f;
    public float intervaloAtaque = 1.5f;
    public float instanteGolpe = 0.5f;
    public float duracionAtaque = 1.25f;
    public float segundosCadaver = 12f;
    public float VidaActual { get; private set; }
    public bool Muerto => VidaActual <= 0f;
    public bool Persiguiendo { get; private set; }
    public bool Atacando => finAtaque > Time.time;

    private NavMeshAgent agente;
    private Vector3 origenPatrulla, ultimaPosicion;
    private float ultimaVision = -100f, proximoDestino, proximoAtaque, finAtaque, momentoGolpe;
    private bool golpePendiente;
    private string estadoAnimacion;
    private NavMeshPath ruta;
    public EfectoDano Efecto { get; private set; }

    private void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        if (animador == null) animador = GetComponentInChildren<Animator>();
        if (animador != null) animador.applyRootMotion = false;
        VidaActual = vidaMaxima;
        Efecto = GetComponent<EfectoDano>();
        if (Efecto == null) Efecto = gameObject.AddComponent<EfectoDano>();
        ruta = new NavMeshPath();
    }

    private void Start()
    {
        if (jugador == null) jugador = FindFirstObjectByType<Jugador>();
        origenPatrulla = transform.position;
        // La navegacion se registra antes mediante NavegacionEnemigos.
        if (!agente.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit punto, 3f, NavMesh.AllAreas))
            agente.Warp(punto.position);
        if (!agente.isOnNavMesh)
        {
            Debug.LogError("El enemigo necesita estar sobre la navegacion del escenario.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (Muerto || !agente.isOnNavMesh) return;
        bool objetivoVivo = jugador != null && !jugador.Muerto;
        if (objetivoVivo && PuedeVerJugador())
        {
            ultimaVision = Time.time;
            ultimaPosicion = jugador.transform.position;
        }
        Persiguiendo = objetivoVivo && Time.time - ultimaVision < memoria;

        if (Atacando)
        {
            if (objetivoVivo) Mirar(jugador.transform.position);
            if (golpePendiente && Time.time >= momentoGolpe)
            {
                golpePendiente = false;
                if (objetivoVivo && Vector3.Distance(transform.position, jugador.transform.position) <= alcanceAtaque + 0.3f &&
                    LineaLibre(transform.position + Vector3.up, jugador.transform.position + Vector3.up, transform, jugador.transform))
                    jugador.RecibirDano(dano);
            }
            return;
        }
        golpePendiente = false;
        agente.isStopped = false;
        if (Persiguiendo)
        {
            agente.speed = velocidadCorrer;
            float distancia = Vector3.Distance(transform.position, jugador.transform.position);
            if (distancia <= alcanceAtaque && LineaLibre(transform.position + Vector3.up,
                jugador.transform.position + Vector3.up, transform, jugador.transform))
            {
                agente.isStopped = true;
                Mirar(jugador.transform.position);
                if (Time.time >= proximoAtaque)
                {
                    finAtaque = Time.time + duracionAtaque;
                    momentoGolpe = Time.time + instanteGolpe;
                    proximoAtaque = Time.time + intervaloAtaque;
                    golpePendiente = true;
                    Animar("Atacar", true);
                }
                else Animar("Reposo");
                return;
            }
            if (Time.time >= proximoDestino)
            {
                agente.stoppingDistance = alcanceAtaque * 0.8f;
                agente.SetDestination(ultimaPosicion);
                proximoDestino = Time.time + 0.2f;
            }
        }
        else
        {
            agente.speed = velocidadCaminar;
            agente.stoppingDistance = 0.3f;
            if (Time.time >= proximoDestino && (!agente.hasPath || (!agente.pathPending && agente.remainingDistance < 0.6f)))
            {
                ElegirDestinoPatrulla();
                proximoDestino = Time.time + Random.Range(1f, 2.5f);
            }
        }
        Animar(agente.velocity.sqrMagnitude > 0.05f ? (Persiguiendo ? "Correr" : "Caminar") : "Reposo");
    }

    public bool PuedeVerJugador()
    {
        if (jugador == null || jugador.Muerto) return false;
        Vector3 direccion = jugador.transform.position - transform.position;
        if (direccion.magnitude > distanciaVision) return false;
        direccion.y = 0f;
        if (direccion.magnitude > 2.5f && Vector3.Angle(transform.forward, direccion) > anguloVision * 0.5f) return false;
        return LineaLibre(transform.position + Vector3.up * 1.5f,
            jugador.transform.position + Vector3.up * 1.1f, transform, jugador.transform);
    }

    public static bool LineaLibre(Vector3 inicio, Vector3 fin, Transform emisor, Transform objetivo)
    {
        Vector3 direccion = fin - inicio;
        foreach (RaycastHit impacto in Physics.RaycastAll(inicio, direccion.normalized, direccion.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform objeto = impacto.collider.transform;
            if (objeto.IsChildOf(emisor) || objeto.IsChildOf(objetivo)) continue;
            // Otros combatientes no son paredes.
            if (objeto.GetComponentInParent<Enemigo>() != null) continue;
            return false;
        }
        return true;
    }

    private void ElegirDestinoPatrulla()
    {
        for (int i = 0; i < 12; i++)
        {
            Vector2 desplazamiento = Random.insideUnitCircle * radioPatrulla;
            Vector3 candidato = origenPatrulla + new Vector3(desplazamiento.x, 0f, desplazamiento.y);
            if (!NavMesh.SamplePosition(candidato, out NavMeshHit punto, 5f, agente.areaMask)) continue;
            if (agente.CalculatePath(punto.position, ruta) && ruta.status == NavMeshPathStatus.PathComplete)
            {
                agente.SetPath(ruta);
                return;
            }
        }
    }

    private void Mirar(Vector3 punto)
    {
        Vector3 direccion = punto - transform.position;
        direccion.y = 0f;
        if (direccion.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direccion), Time.deltaTime * 10f);
    }

    private void Animar(string estado, bool reiniciar = false)
    {
        if (animador == null || (!reiniciar && estadoAnimacion == estado)) return;
        estadoAnimacion = estado;
        animador.CrossFadeInFixedTime(estado, 0.12f, 0, 0f);
    }

    public void RecibirDano(float cantidad)
    {
        if (Muerto || cantidad <= 0f) return;
        Efecto.Mostrar(Mathf.Min(cantidad, VidaActual));
        VidaActual = Mathf.Max(0f, VidaActual - cantidad);
        if (!Muerto)
        {
            if (jugador != null)
            {
                ultimaVision = Time.time;
                ultimaPosicion = jugador.transform.position;
            }
            return;
        }
        golpePendiente = false;
        Persiguiendo = false;
        finAtaque = 0f;
        if (agente.isOnNavMesh) { agente.isStopped = true; agente.ResetPath(); }
        agente.enabled = false;
        foreach (Collider colision in GetComponentsInChildren<Collider>()) colision.enabled = false;
        Animar("Morir", true);
        Destroy(gameObject, segundosCadaver);
    }
}
