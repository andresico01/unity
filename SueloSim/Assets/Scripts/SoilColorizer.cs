using UnityEngine;

/// <summary>
/// Aplica al material del suelo el color calculado por SoilColor,
/// con una transición suave de aproximadamente 1 segundo.
/// </summary>
public class SoilColorizer : MonoBehaviour
{
    public SoilMonitor monitor;
    public Renderer sueloRenderer;
    [Tooltip("Duración aproximada de la transición de color (s)")]
    public float duracionTransicion = 1f;

    public Color ColorActual { get; private set; } = SoilColor.Sano;
    public string Motivo { get; private set; } = "Sin datos";

    Material material;
    float brilloActual = 0.15f;

    static readonly int IdColor = Shader.PropertyToID("_Color");
    static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int IdGlossiness = Shader.PropertyToID("_Glossiness");
    static readonly int IdSmoothness = Shader.PropertyToID("_Smoothness");

    void Start()
    {
        if (sueloRenderer != null) material = sueloRenderer.material; // copia propia del material
    }

    void Update()
    {
        var objetivo = SoilColor.Evaluar(monitor != null ? monitor.Actual : null);
        Motivo = objetivo.motivo;

        // Interpolación exponencial: llega a ~95 % del objetivo en 'duracionTransicion'
        float k = 1f - Mathf.Exp(-3f * Time.deltaTime / Mathf.Max(0.01f, duracionTransicion));
        ColorActual = Color.Lerp(ColorActual, objetivo.color, k);
        brilloActual = Mathf.Lerp(brilloActual, objetivo.brillo, k);

        if (material == null) return;
        if (material.HasProperty(IdColor)) material.SetColor(IdColor, ColorActual);
        if (material.HasProperty(IdBaseColor)) material.SetColor(IdBaseColor, ColorActual);
        if (material.HasProperty(IdGlossiness)) material.SetFloat(IdGlossiness, brilloActual);
        if (material.HasProperty(IdSmoothness)) material.SetFloat(IdSmoothness, brilloActual);
    }
}
