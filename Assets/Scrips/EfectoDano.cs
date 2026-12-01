using System.Collections.Generic;
using UnityEngine;

// Se agrega al combatiente; nunca modifica los materiales compartidos del proyecto.
public class EfectoDano : MonoBehaviour
{
    public float UltimoImpacto { get; private set; } = -100f;
    public float UltimoDano { get; private set; }
    public bool DestelloActivo => Time.time - UltimoImpacto < 0.22f;
    private Jugador jugador;
    private Enemigo enemigo;
    private readonly List<Superficie> superficies = new List<Superficie>();
    private readonly List<Golpe> golpes = new List<Golpe>();
    private GUIStyle numero, sombra;
    private bool restaurar;
    private class Superficie
    {
        public Renderer render;
        public int indice;
        public Color color;
        public MaterialPropertyBlock original, efecto;
    }
    private struct Golpe { public float cantidad, instante; }

    private void Awake()
    {
        jugador = GetComponent<Jugador>();
        enemigo = GetComponent<Enemigo>();
        foreach (Renderer render in GetComponentsInChildren<Renderer>())
        {
            var materiales = render.sharedMaterials;
            for (int i = 0; i < materiales.Length; i++)
            {
                if (materiales[i] == null || !materiales[i].HasProperty("_Color")) continue;
                var original = new MaterialPropertyBlock();
                render.GetPropertyBlock(original, i);
                var efecto = new MaterialPropertyBlock();
                render.GetPropertyBlock(efecto, i);
                superficies.Add(new Superficie { render = render, indice = i,
                    color = materiales[i].color, original = original, efecto = efecto });
            }
        }
    }

    public void Mostrar(float cantidad)
    {
        UltimoImpacto = Time.time;
        UltimoDano = cantidad;
        if (golpes.Count >= 8) golpes.RemoveAt(0);
        golpes.Add(new Golpe { cantidad = cantidad, instante = Time.time });
        Pintar(1f);
        restaurar = true;
    }

    private void Update()
    {
        golpes.RemoveAll(g => Time.time - g.instante > 1.1f);
        if (!restaurar) return;
        if (DestelloActivo) Pintar(1f - (Time.time - UltimoImpacto) / 0.22f);
        else Restaurar();
    }

    private void Pintar(float intensidad)
    {
        foreach (var superficie in superficies)
        {
            if (superficie.render == null) continue;
            superficie.efecto.SetColor("_Color", Color.Lerp(superficie.color, new Color(1f, 0.12f, 0.08f), intensidad * 0.85f));
            superficie.render.SetPropertyBlock(superficie.efecto, superficie.indice);
        }
    }

    private void Restaurar()
    {
        foreach (var superficie in superficies)
            if (superficie.render != null) superficie.render.SetPropertyBlock(superficie.original, superficie.indice);
        restaurar = false;
    }
    private void OnDisable() { Restaurar(); golpes.Clear(); }

    private bool SinObstaculos(Camera camara)
    {
        Vector3 direccion = transform.position + Vector3.up - camara.transform.position;
        foreach (var impacto in Physics.RaycastAll(camara.transform.position, direccion.normalized,
            direccion.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (impacto.collider.GetComponentInParent<Jugador>() != null ||
                impacto.collider.GetComponentInParent<Enemigo>() != null) continue;
            return false;
        }
        return true;
    }

    private void OnGUI()
    {
        Camera camara = Camera.main;
        if (camara == null) return;
        if (numero == null)
        {
            numero = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sombra = new GUIStyle(numero);
        }
        Matrix4x4 matrizAnterior = GUI.matrix;
        Color colorAnterior = GUI.color;
        GUI.matrix = Matrix4x4.identity;
        Vector3 ancla = camara.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
        bool visible = ancla.z > 0 && ancla.x > 0 && ancla.x < Screen.width &&
            Vector3.Distance(camara.transform.position, transform.position) < 40f &&
            SinObstaculos(camara);
        if (enemigo != null && visible && !enemigo.Muerto && Time.time - UltimoImpacto < 5f)
        {
            float x = ancla.x - 47, y = Screen.height - ancla.y;
            GUI.color = new Color(0.06f, 0.06f, 0.06f, 0.95f);
            GUI.DrawTexture(new Rect(x - 2, y - 2, 98, 12), Texture2D.whiteTexture);
            GUI.color = new Color(0.95f, 0.2f, 0.12f);
            GUI.DrawTexture(new Rect(x, y, 94f * Mathf.Clamp01(enemigo.VidaActual / enemigo.vidaMaxima), 8), Texture2D.whiteTexture);
        }
        if (jugador != null || visible)
        for (int i = 0; i < golpes.Count; i++)
        {
            float progreso = (Time.time - golpes[i].instante) / 1.1f;
            float x = jugador != null ? Screen.width * 0.5f : ancla.x;
            float y = jugador != null ? Screen.height * 0.6f : Screen.height - ancla.y - 30f;
            var rect = new Rect(x - 55 + (i % 3 - 1) * 16, y - progreso * 55, 110, 36);
            string texto = "-" + Mathf.CeilToInt(golpes[i].cantidad);
            GUI.color = new Color(0, 0, 0, 1f - progreso);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), texto, sombra);
            GUI.color = jugador != null ? new Color(1, 0.25f, 0.18f, 1f - progreso) : new Color(1, 0.85f, 0.25f, 1f - progreso);
            GUI.Label(rect, texto, numero);
        }
        GUI.color = colorAnterior;
        GUI.matrix = matrizAnterior;
    }
}
