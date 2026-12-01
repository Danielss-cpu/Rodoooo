using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEditor;

// Puente local para ejecutar la preparacion y comprobar el combate en el editor abierto.
[InitializeOnLoad]
public static class VerificarEnemigos
{
    private static double siguiente;
    private static int fase, golpes;
    private static float desde, vidaAnterior;
    private static Jugador jugador;
    private static Enemigo enemigo;
    private static Vector3 inicioPatrulla, posicionJugador;
    private static bool ejecutando;
    private static bool capturaGolpe;
    static VerificarEnemigos() { EditorApplication.update += Actualizar; }

    private static void Exigir(bool condicion, string mensaje)
    {
        if (!condicion) throw new Exception(mensaje);
        File.AppendAllText("Logs/EnemigosPruebas.txt", "OK: " + mensaje + "\n");
    }

    [MenuItem("Herramientas/Enemigos/Verificar combate en Play Mode")]
    public static void Iniciar()
    {
        File.WriteAllText("Logs/EnemigosPruebas.txt", "Prueba de combate en Unity Play Mode\n");
        SessionState.SetBool("Enemigos.Verificando", true);
        EditorApplication.isPlaying = true;
    }

    private static void Actualizar()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (EditorApplication.timeSinceStartup < siguiente) return;
            siguiente = EditorApplication.timeSinceStartup + 1;
            string archivo = "Logs/EnemigosAccion.txt";
            if (!File.Exists(archivo)) return;
            string accion = File.ReadAllText(archivo).Trim();
            File.Delete(archivo);
            try
            {
                if (accion == "preparar") ConfigurarEnemigos.Preparar();
                if (accion == "verificar") Iniciar();
                if (accion == "reubicar") ConfigurarEnemigos.Reubicar();
                if (accion == "ataque") ConfigurarEnemigos.ActualizarAtaque();
                if (accion == "bola") ConfigurarBola.Preparar();
                if (accion == "verificar-bola") VerificarBola.Iniciar();
            }
            catch (Exception error) { File.WriteAllText("Logs/EnemigosError.txt", error.ToString()); Debug.LogException(error); }
            return;
        }
        if (!EditorApplication.isPlaying || !SessionState.GetBool("Enemigos.Verificando", false)) return;
        try { Probar(); }
        catch (Exception error)
        {
            File.AppendAllText("Logs/EnemigosPruebas.txt", "ERROR: " + error + "\n");
            Terminar();
        }
    }

    private static void Probar()
    {
        if (!ejecutando)
        {
            if (Time.time < 0.7f) return;
            ejecutando = true;
            fase = 0;
            jugador = UnityEngine.Object.FindFirstObjectByType<Jugador>();
            var enemigos = UnityEngine.Object.FindObjectsByType<Enemigo>(FindObjectsSortMode.None);
            Exigir(enemigos.Length == 8, "Ocho enemigos presentes en la escena");
            Exigir(enemigos.All(e => e.GetComponent<NavMeshAgent>().isOnNavMesh), "Todos los enemigos sobre NavMesh");
            Exigir(enemigos.All(e => e.animador.avatar.isHuman && e.animador.avatar.isValid), "Avatares humanoides validos");
            Exigir(enemigos.All(e => e.animador.HasState(0, Animator.StringToHash("Morir"))), "Animacion de muerte disponible");
            Exigir(enemigos.All(e => e.Efecto != null) && jugador.Efecto != null, "Efectos de dano presentes en jugador y enemigos");
            Exigir(enemigos.All(e => e.animador.runtimeAnimatorController.animationClips.Any(c =>
                AssetDatabase.GetAssetPath(c).Contains("Standing Melee Attack Backhand"))), "Nuevo ataque Backhand asignado a todos los enemigos");
            enemigo = enemigos[0];
            foreach (var otro in enemigos) if (otro != enemigo) otro.gameObject.SetActive(false);
            posicionJugador = jugador.transform.position;
            jugador.enabled = false;
            jugador.rb.isKinematic = true;
            jugador.transform.position += Vector3.right * 85f;
            enemigo.jugador = null;
            inicioPatrulla = enemigo.transform.position;
            desde = Time.time;
        }
        if (fase == 0 && Time.time - desde > 3f)
        {
            Exigir(Vector3.Distance(inicioPatrulla, enemigo.transform.position) > 0.4f && !enemigo.Persiguiendo, "Patrulla caminando antes de detectar al jugador");
            var agente = enemigo.GetComponent<NavMeshAgent>();
            bool encontrado = false;
            for (int i = 0; i < 36 && !encontrado; i++)
            {
                Vector3 candidato = posicionJugador + Quaternion.Euler(0, i * 10f, 0) * Vector3.forward * 7f;
                if (!NavMesh.SamplePosition(candidato, out NavMeshHit punto, 2f, NavMesh.AllAreas)) continue;
                if (!Enemigo.LineaLibre(punto.position + Vector3.up * 1.5f, posicionJugador + Vector3.up * 1.1f, enemigo.transform, jugador.transform)) continue;
                agente.Warp(punto.position);
                encontrado = true;
            }
            Exigir(encontrado, "Ubicacion despejada para prueba de vision");
            jugador.transform.position = posicionJugador;
            Physics.SyncTransforms();
            enemigo.jugador = jugador;
            Vector3 direccion = jugador.transform.position - enemigo.transform.position;
            direccion.y = 0;
            enemigo.transform.rotation = Quaternion.LookRotation(-direccion);
            Exigir(!enemigo.PuedeVerJugador(), "No detecta al jugador fuera del campo visual");
            enemigo.transform.rotation = Quaternion.LookRotation(direccion);
            Exigir(enemigo.PuedeVerJugador(), "Detecta al jugador dentro del campo visual");
            var pared = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pared.transform.position = (jugador.transform.position + enemigo.transform.position) * 0.5f + Vector3.up;
            pared.transform.localScale = new Vector3(3, 4, 3);
            Physics.SyncTransforms();
            Exigir(!enemigo.PuedeVerJugador(), "Las paredes bloquean la deteccion");
            UnityEngine.Object.DestroyImmediate(pared);
            Physics.SyncTransforms();
            fase = 1;
            desde = Time.time;
            vidaAnterior = jugador.VidaActual;
        }
        else if (fase == 1)
        {
            if (Time.time - desde > 0.5f)
                ExigirUnaVezPersecucion();
            if (jugador.VidaActual < vidaAnterior)
            {
                Exigir(true, "El enemigo persigue, alcanza y hace dano al jugador");
                Exigir(jugador.Efecto.DestelloActivo && jugador.Efecto.UltimoDano > 0f, "El dano al jugador activa el destello y el indicador de impacto");
                ScreenCapture.CaptureScreenshot("Logs/JugadorRecibeDano.png");
                enemigo.enabled = false;
                var agente = enemigo.GetComponent<NavMeshAgent>();
                agente.isStopped = true;
                agente.ResetPath();
                agente.Warp(jugador.transform.position + jugador.transform.forward * 1.2f);
                Physics.SyncTransforms();
                jugador.enabled = true;
                jugador.rb.isKinematic = false;
                jugador.enSuelo = true;
                vidaAnterior = enemigo.VidaActual;
                Exigir(jugador.Atacar(), "El ataque existente del jugador inicia correctamente");
                fase = 2;
                golpes = 1;
                capturaGolpe = false;
                desde = Time.time;
            }
            else if (Time.time - desde > 12f) throw new Exception("El enemigo no alcanzo al jugador o no hizo dano.");
        }
        else if (fase == 2)
        {
            if (!capturaGolpe && enemigo.VidaActual < vidaAnterior)
            {
                Exigir(enemigo.Efecto.DestelloActivo && enemigo.Efecto.UltimoDano > 0f, "El impacto al enemigo activa el destello, el numero de dano y la barra de vida");
                ScreenCapture.CaptureScreenshot("Logs/EnemigoRecibeDano.png");
                capturaGolpe = true;
            }
            if (Time.time - desde < 2.1f) return;
            Exigir(Mathf.Approximately(enemigo.VidaActual, Mathf.Max(0f, vidaAnterior - jugador.danoAtaque)), "Un solo impacto por animacion de ataque, golpe " + golpes);
            if (enemigo.Muerto)
            {
                Exigir(!enemigo.GetComponent<NavMeshAgent>().enabled && !enemigo.GetComponent<Collider>().enabled, "La muerte desactiva movimiento y colisiones");
                Exigir(enemigo.animador.GetCurrentAnimatorStateInfo(0).IsName("Morir"), "Se reproduce la animacion de muerte");
                jugador.RecibirDano(1000f);
                Exigir(jugador.Muerto && !jugador.Atacar(), "El jugador tambien puede morir y deja de atacar");
                File.AppendAllText("Logs/EnemigosPruebas.txt", "TODAS_LAS_PRUEBAS_OK\n");
                Terminar();
            }
            else
            {
                vidaAnterior = enemigo.VidaActual;
                jugador.enSuelo = true;
                Exigir(jugador.Atacar(), "Se puede repetir el ataque tras terminar el anterior");
                golpes++;
                desde = Time.time;
            }
        }
    }

    private static bool persecucionVerificada;
    private static void ExigirUnaVezPersecucion()
    {
        if (persecucionVerificada) return;
        Exigir(enemigo.Persiguiendo && enemigo.GetComponent<NavMeshAgent>().speed == enemigo.velocidadCorrer, "Persigue corriendo al detectar al jugador");
        persecucionVerificada = true;
    }
    private static void Terminar()
    {
        SessionState.SetBool("Enemigos.Verificando", false);
        ejecutando = false;
        persecucionVerificada = false;
        EditorApplication.isPlaying = false;
    }
}
