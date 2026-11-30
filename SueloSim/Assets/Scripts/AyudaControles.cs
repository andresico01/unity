using UnityEngine;

/// <summary>Una línea pequeña de ayuda en la esquina inferior izquierda con los controles.</summary>
public class AyudaControles : MonoBehaviour
{
    public string texto = "Plantas: 1 / 2 / 3 o pestañas de la tablet = ir a esa planta · R = ver las tres · Cámara: arrastrar = girar · rueda = zoom · botón derecho = mover · T = ver tablet\nTablet: H = tomar / soltar · en la mano: arrastrarla = moverla · rueda o Mayús+rueda = acercar · botón derecho o Q/E = girar";
    GUIStyle estilo;

    void OnGUI()
    {
        if (estilo == null)
        {
            estilo = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = false };
            estilo.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
        }
        Vector2 tam = estilo.CalcSize(new GUIContent(texto));
        var r = new Rect(10, Screen.height - tam.y - 8, Screen.width - 20, tam.y);
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(r.x - 4, r.y - 2, tam.x + 8, tam.y + 4), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(r, texto, estilo);
    }
}
