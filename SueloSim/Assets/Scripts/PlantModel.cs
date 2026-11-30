using System;

/// <summary>
/// Salud de la planta en C# puro (sin MonoBehaviour), a partir de las lecturas del suelo.
/// El daño por agua se acumula con el tiempo simulado:
///   - Marchitez (poca agua): empieza por debajo de ~22 % de humedad y es total hacia el 10 %.
///     Sube en ~12 h y se recupera en ~6 h al regar.
///   - Podredumbre (exceso de agua): crece mientras la humedad supera el 45 %
///     (más rápido cuanto más encharcado) y se recupera muy despacio por debajo del 40 %.
/// Los nutrientes no se acumulan: dependen de la lectura actual.
/// </summary>
public class PlantModel
{
    public float Marchitez { get; private set; }    // 0..1
    public float Podredumbre { get; private set; }  // 0..1

    // Umbrales
    public const float HumMarchitezInicio = 22f;  // por debajo empieza a marchitarse
    public const float HumMarchitezTotal = 10f;   // marchitez máxima
    public const float HumPodredumbre = 45f;      // por encima empieza a pudrirse
    public const float HumRecuperaPodredumbre = 40f;

    // Velocidades (por hora simulada)
    const float VelMarchitar = 1f / 12f;
    const float VelRecuperarMarchitez = 1f / 6f;
    const float VelPudrir = 1f / 36f;
    const float VelRecuperarPodredumbre = 1f / 96f;

    public void Reiniciar() { Marchitez = 0f; Podredumbre = 0f; }

    public void Avanzar(float dtHoras, SoilData d)
    {
        if (d == null || dtHoras <= 0f) return;

        // Marchitez: se acerca al nivel que corresponde a la humedad actual
        float objetivo = Clamp01((HumMarchitezInicio - d.humedad) / (HumMarchitezInicio - HumMarchitezTotal));
        if (objetivo > Marchitez) Marchitez = Math.Min(objetivo, Marchitez + VelMarchitar * dtHoras);
        else Marchitez = Math.Max(objetivo, Marchitez - VelRecuperarMarchitez * dtHoras);

        // Podredumbre: se acumula con el encharcamiento
        if (d.humedad > HumPodredumbre)
            Podredumbre = Clamp01(Podredumbre + VelPudrir * (1f + (d.humedad - HumPodredumbre) / 10f) * dtHoras);
        else if (d.humedad < HumRecuperaPodredumbre)
            Podredumbre = Clamp01(Podredumbre - VelRecuperarPodredumbre * dtHoras);
    }

    // ---------- Síntomas de nutrientes (0..1 según la gravedad) ----------
    public static float FaltaN(SoilData d) => d == null ? 0f : Clamp01((SoilColor.NLimiteBajo - d.n) / 10f);
    public static float FaltaP(SoilData d) => d == null ? 0f : Clamp01((SoilColor.PLimiteBajo - d.p) / 7f);
    public static float FaltaK(SoilData d) => d == null ? 0f : Clamp01((SoilColor.KLimiteBajo - d.k) / 40f);
    public static float ExcesoSales(SoilData d) => d == null ? 0f :
        Math.Max(Clamp01((d.ec - SoilColor.EcLimite) / 1000f), Clamp01((d.n - SoilColor.NLimiteAlto) / 40f));

    /// <summary>
    /// Quemadura de las puntas por exceso de fertilizante/sales (0..1). Empieza en la banda de aviso
    /// (N > 50 o EC > 1200) y es máxima al llegar a N 80 / EC 2000.
    /// </summary>
    public static float QuemaduraPuntas(SoilData d) => d == null ? 0f :
        Math.Max(Clamp01((d.ec - SoilColor.EcIdealMax) / (SoilColor.EcLimite - SoilColor.EcIdealMax)),
                 Clamp01((d.n - SoilColor.NIdealMax) / (SoilColor.NLimiteAlto - SoilColor.NIdealMax)));

    /// <summary>Estado de la planta en texto. El agua tiene prioridad sobre los nutrientes.</summary>
    public string Estado(SoilData d)
    {
        if (d == null) return "Sin datos";
        if (Podredumbre > 0.1f) return Podredumbre > 0.6f ? "Raíces podridas" : "Pudriéndose (exceso de agua)";
        if (Marchitez > 0.1f) return Marchitez > 0.7f ? "Muy marchita (falta agua)" : "Marchitándose (falta agua)";
        if (FaltaN(d) > 0f) return "Hojas amarillas: falta nitrógeno";
        if (FaltaP(d) > 0f) return "Tono morado: falta fósforo";
        if (FaltaK(d) > 0f) return "Bordes quemados: falta potasio";
        if (ExcesoSales(d) > 0f) return "Puntas amarillas: exceso de fertilizante";
        if (QuemaduraPuntas(d) > 0.3f) return "Puntas amarillentas: mucho fertilizante";
        return "Planta sana";
    }

    /// <summary>true si el estado es bueno.</summary>
    public bool Sana(SoilData d) => Estado(d) == "Planta sana";

    static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
}
