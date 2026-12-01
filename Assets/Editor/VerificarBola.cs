using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class VerificarBola
{
    private static Jugador jugador;
    private static Bola bola;
    private static Rigidbody cuerpo;
    private static int fase;
    private static float desde;
    private static Vector3 inicio;

    static VerificarBola() { EditorApplication.update += Actualizar; }

    [MenuItem("Herramientas/Bola/Verificar reaccion en Play Mode")]
    public static void Iniciar()
    {
        File.WriteAllText("Logs/BolaPruebas.txt", "Pruebas de bola en Unity Play Mode\n");
        SessionState.SetBool("Bola.Verificando", true);
        fase = 0;
        EditorApplication.isPlaying = true;
    }

    private static void Exigir(bool condicion, string mensaje)
    {
        if (!condicion) throw new Exception(mensaje);
        File.AppendAllText("Logs/BolaPruebas.txt", "OK: " + mensaje + "\n");
    }

    private static void Actualizar()
    {
        if (!SessionState.GetBool("Bola.Verificando", false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || Time.time < 0.5f) return;
        try { Probar(); }
        catch (Exception error)
        {
            File.AppendAllText("Logs/BolaPruebas.txt", "ERROR: " + error + "\n");
            Terminar();
        }
    }

    private static void Probar()
    {
        if (fase == 0)
        {
            jugador = UnityEngine.Object.FindFirstObjectByType<Jugador>();
            var bolas = UnityEngine.Object.FindObjectsByType<Bola>(FindObjectsSortMode.None);
            Exigir(jugador != null && bolas.Length == 1, "Una bola y el jugador presentes en la escena");
            bola = bolas[0];
            cuerpo = bola.GetComponent<Rigidbody>();
            Exigir(!cuerpo.isKinematic && cuerpo.useGravity && !bola.GetComponent<Collider>().isTrigger,
                "Bola dinamica con gravedad y colision solida");
            foreach (var enemigo in UnityEngine.Object.FindObjectsByType<Enemigo>(FindObjectsSortMode.None))
                enemigo.gameObject.SetActive(false);
            // Plataforma temporal aislada: no modifica la escena guardada.
            var piso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piso.transform.position = new Vector3(0f, 99.5f, 0f);
            piso.transform.localScale = new Vector3(30f, 1f, 30f);
            jugador.transform.SetPositionAndRotation(new Vector3(0f, 100.05f, 0f), Quaternion.identity);
            jugador.rb.position = jugador.transform.position;
            jugador.rb.rotation = jugador.transform.rotation;
            jugador.rb.velocity = Vector3.zero;

            Colocar(new Vector3(0f, 100.42f, -1.65f));
            Exigir(!bola.IntentarGolpe(jugador), "No golpea una bola a espaldas del jugador");
            Colocar(new Vector3(0f, 100.42f, 5f));
            Exigir(!bola.IntentarGolpe(jugador), "No golpea fuera del alcance");
            Colocar(new Vector3(0f, 104f, 1f));
            Exigir(!bola.IntentarGolpe(jugador), "No golpea fuera de la altura del ataque");
            Colocar(new Vector3(0f, 100.42f, 1.65f));
            var pared = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pared.transform.position = new Vector3(0f, 101f, 0.8f);
            pared.transform.localScale = new Vector3(3f, 3f, 0.15f);
            Physics.SyncTransforms();
            Exigir(!bola.IntentarGolpe(jugador), "Las paredes bloquean el golpe");
            UnityEngine.Object.DestroyImmediate(pared);
            Physics.SyncTransforms();
            desde = Time.time;
            fase = 1;
        }
        else if (fase == 1 && Time.time - desde > 0.5f)
        {
            inicio = cuerpo.position;
            jugador.enSuelo = true;
            Exigir(jugador.Atacar(), "Inicia el ataque real del jugador");
            desde = Time.time;
            fase = 2;
        }
        else if (fase == 2)
        {
            if (cuerpo.velocity.z > 1f)
            {
                Exigir(cuerpo.angularVelocity.magnitude > 0.1f, "El impacto tambien hace girar la bola");
                desde = Time.time;
                fase = 3;
            }
            else if (Time.time - desde > 3f) throw new Exception("La animacion del jugador no impulso la bola.");
        }
        else if (fase == 3 && Time.time - desde > 0.5f)
        {
            Exigir(cuerpo.position.z - inicio.z > 1f, "La bola se desplaza tras recibir el ataque animado");
            Exigir(cuerpo.position.y > 100.3f, "La bola colisiona con el suelo sin atravesarlo");
            File.AppendAllText("Logs/BolaPruebas.txt", "TODAS_LAS_PRUEBAS_OK\n");
            Terminar();
        }
    }

    private static void Colocar(Vector3 posicion)
    {
        bola.transform.position = posicion;
        cuerpo.position = posicion;
        cuerpo.velocity = Vector3.zero;
        cuerpo.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
    }

    private static void Terminar()
    {
        SessionState.SetBool("Bola.Verificando", false);
        EditorApplication.isPlaying = false;
    }
}
