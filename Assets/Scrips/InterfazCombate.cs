using UnityEngine;

public class InterfazCombate : MonoBehaviour
{
    public Jugador jugador;
    private GUIStyle texto, titulo;
    private void OnGUI()
    {
        if (jugador == null) return;
        if (texto == null)
        {
            texto = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            titulo = new GUIStyle(texto) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
        }
        float escala = Mathf.Clamp(Screen.height / 720f, 0.7f, 2f);
        GUI.matrix = Matrix4x4.Scale(Vector3.one * escala);
        float ancho = Screen.width / escala, alto = Screen.height / escala;
        if (jugador.Efecto != null && Time.time - jugador.Efecto.UltimoImpacto < 0.45f)
        {
            Color previo = GUI.color;
            float fuerza = 1f - (Time.time - jugador.Efecto.UltimoImpacto) / 0.45f;
            GUI.color = new Color(0.9f, 0.02f, 0.01f, fuerza * 0.13f);
            GUI.DrawTexture(new Rect(0, 0, ancho, alto), Texture2D.whiteTexture);
            GUI.color = new Color(0.9f, 0.02f, 0.01f, fuerza * 0.5f);
            GUI.DrawTexture(new Rect(0, 0, ancho, 14), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, alto - 14, ancho, 14), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, 14, 14, alto - 28), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(ancho - 14, 14, 14, alto - 28), Texture2D.whiteTexture);
            GUI.color = previo;
        }
        GUI.Box(new Rect(16, 16, 280, 110), GUIContent.none);
        GUI.Label(new Rect(28, 24, 250, 26), "Vida: " + Mathf.CeilToInt(jugador.VidaActual) + " / " + jugador.vidaMaxima, texto);
        Color anterior = GUI.color;
        GUI.color = new Color(0.75f, 0.15f, 0.12f);
        GUI.DrawTexture(new Rect(28, 56, 250 * Mathf.Clamp01(jugador.VidaActual / jugador.vidaMaxima), 14), Texture2D.whiteTexture);
        GUI.color = anterior;
        int vivos = 0;
        foreach (Enemigo enemigo in FindObjectsByType<Enemigo>(FindObjectsSortMode.None)) if (!enemigo.Muerto) vivos++;
        GUI.Label(new Rect(28, 82, 250, 28), "Enemigos: " + vivos, texto);
        GUI.Label(new Rect(18, alto - 42, ancho - 36, 32), "WASD: mover   Shift: correr   Espacio: saltar   Clic / F: atacar", texto);
        if (jugador.Muerto || vivos == 0)
        {
            GUI.Box(new Rect(ancho * 0.5f - 230, alto * 0.5f - 60, 460, 120), GUIContent.none);
            GUI.Label(new Rect(ancho * 0.5f - 225, alto * 0.5f - 45, 450, 48),
                jugador.Muerto ? "Has caido" : "Todos los enemigos derrotados", titulo);
            if (jugador.Muerto) GUI.Label(new Rect(ancho * 0.5f - 170, alto * 0.5f + 10, 340, 32), "Pulsa R para volver a intentarlo", texto);
        }
    }
}
