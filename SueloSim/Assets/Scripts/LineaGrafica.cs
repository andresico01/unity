using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gráfica de línea sencilla para UGUI (sin librerías externas).
/// Dibuja la franja del rango ideal y una línea con los últimos valores.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class LineaGrafica : MaskableGraphic
{
    public float minimo = 0f;
    public float maximo = 100f;
    public float idealMin = 20f;
    public float idealMax = 40f;
    public float grosor = 3f;
    public Color colorLinea = Color.white;
    public Color colorFranjaIdeal = new Color(0.3f, 0.85f, 0.35f, 0.12f);
    public Color colorFondo = new Color(0f, 0f, 0f, 0.25f);
    public int maxPuntos = 60;

    readonly List<float> valores = new List<float>();

    public void Agregar(float v)
    {
        valores.Add(v);
        while (valores.Count > maxPuntos) valores.RemoveAt(0);
        SetVerticesDirty();
    }

    /// <summary>Sustituye todos los puntos (por ejemplo al cambiar de planta).</summary>
    public void SetValores(IList<float> nuevos)
    {
        valores.Clear();
        if (nuevos != null)
            for (int i = Mathf.Max(0, nuevos.Count - maxPuntos); i < nuevos.Count; i++) valores.Add(nuevos[i]);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        if (r.width <= 0f || r.height <= 0f) return;

        // Fondo y franja ideal
        Rectangulo(vh, r.xMin, r.yMin, r.xMax, r.yMax, colorFondo);
        float yIdealMin = Y(r, idealMin), yIdealMax = Y(r, idealMax);
        Rectangulo(vh, r.xMin, Mathf.Min(yIdealMin, yIdealMax), r.xMax, Mathf.Max(yIdealMin, yIdealMax), colorFranjaIdeal);

        if (valores.Count < 2) return;

        float paso = r.width / (maxPuntos - 1);
        // Se alinea a la derecha: el último valor siempre está en el borde derecho
        float x0 = r.xMax - paso * (valores.Count - 1);
        for (int i = 0; i < valores.Count - 1; i++)
        {
            var a = new Vector2(x0 + paso * i, Y(r, valores[i]));
            var b = new Vector2(x0 + paso * (i + 1), Y(r, valores[i + 1]));
            Segmento(vh, a, b, grosor, colorLinea);
        }
    }

    float Y(Rect r, float v)
    {
        float t = Mathf.InverseLerp(minimo, maximo, v);
        return Mathf.Lerp(r.yMin + grosor, r.yMax - grosor, t);
    }

    static void Rectangulo(VertexHelper vh, float x0, float y0, float x1, float y1, Color c)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(x0, y0), c, Vector4.zero);
        vh.AddVert(new Vector3(x0, y1), c, Vector4.zero);
        vh.AddVert(new Vector3(x1, y1), c, Vector4.zero);
        vh.AddVert(new Vector3(x1, y0), c, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }

    static void Segmento(VertexHelper vh, Vector2 a, Vector2 b, float grosor, Color c)
    {
        Vector2 dir = (b - a).normalized;
        Vector2 normal = new Vector2(-dir.y, dir.x) * (grosor * 0.5f);
        int i = vh.currentVertCount;
        vh.AddVert(a - normal, c, Vector4.zero);
        vh.AddVert(a + normal, c, Vector4.zero);
        vh.AddVert(b + normal, c, Vector4.zero);
        vh.AddVert(b - normal, c, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }
}
