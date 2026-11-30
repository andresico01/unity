using UnityEngine;

/// <summary>Estado de un valor respecto a su rango ideal.</summary>
public enum NivelValor { Ideal, Aviso, Critico }

/// <summary>
/// Decide el color del suelo según la lectura y clasifica cada valor
/// (verde / amarillo / rojo).
///
/// Prioridad (gana la primera condición que se cumpla):
///   1. humedad > 45            -> marrón muy oscuro y brillante (encharcado)
///   2. humedad < 20            -> beige claro (seco)
///   3. ec > 2000 o n > 80      -> costra blanquecina (exceso de sales)
///   4. ph < 5.5 -> rojizo / ph > 7.8 -> grisáceo
///   5. n < 20                  -> amarillento
///   6. p < 15                  -> violáceo
///   7. k < 80                  -> anaranjado
///   si no                      -> marrón oscuro sano
///
/// Bandas de aviso: si ningún valor llega al límite, pero alguno está entre su
/// rango ideal y el límite, se usa el color de esa regla mezclado al 50 % con el
/// marrón sano (misma prioridad).
/// </summary>
public static class SoilColor
{
    // Colores
    public static readonly Color Sano = new Color(0.30f, 0.19f, 0.10f);
    public static readonly Color Encharcado = new Color(0.13f, 0.08f, 0.04f);
    public static readonly Color Seco = new Color(0.80f, 0.70f, 0.52f);
    public static readonly Color Costra = new Color(0.86f, 0.84f, 0.79f);
    public static readonly Color Acido = new Color(0.55f, 0.22f, 0.12f);
    public static readonly Color Alcalino = new Color(0.50f, 0.48f, 0.45f);
    public static readonly Color FaltaN = new Color(0.62f, 0.52f, 0.20f);
    public static readonly Color FaltaP = new Color(0.38f, 0.22f, 0.35f);
    public static readonly Color FaltaK = new Color(0.72f, 0.42f, 0.15f);

    // Rangos ideales
    public const float HumIdealMin = 20f, HumIdealMax = 40f;
    public const float NIdealMin = 20f, NIdealMax = 50f;
    public const float PIdealMin = 15f, PIdealMax = 40f;
    public const float KIdealMin = 80f, KIdealMax = 200f;
    public const float PhIdealMin = 6.0f, PhIdealMax = 7.0f;
    public const float TempIdealMin = 15f, TempIdealMax = 28f;
    public const float EcIdealMin = 200f, EcIdealMax = 1200f;

    // Límites (a partir de aquí el color cambia del todo)
    public const float HumLimiteAlto = 45f, HumLimiteBajo = 20f;
    public const float EcLimite = 2000f, NLimiteAlto = 80f;
    public const float PhLimiteBajo = 5.5f, PhLimiteAlto = 7.8f;
    public const float NLimiteBajo = 20f, PLimiteBajo = 15f, KLimiteBajo = 80f;

    // Límites usados solo por el semáforo de la interfaz
    public const float PLimiteAlto = 60f, KLimiteAlto = 300f;
    public const float TempLimiteBajo = 10f, TempLimiteAlto = 35f;
    public const float EcLimiteBajo = 100f;

    /// <summary>Resultado del cálculo de color.</summary>
    public struct Resultado
    {
        public Color color;
        public float brillo;     // suavidad del material (0 = mate, 1 = brillante)
        public string motivo;    // explicación en texto
    }

    public static Resultado Evaluar(SoilData d)
    {
        if (d == null) return new Resultado { color = Sano, brillo = 0.15f, motivo = "Sin datos" };

        // --- Condiciones completas (por prioridad) ---
        if (d.humedad > HumLimiteAlto) return R(Encharcado, 0.85f, "Encharcado (humedad muy alta)");
        if (d.humedad < HumLimiteBajo) return R(Seco, 0.05f, "Seco (humedad baja)");
        if (d.ec > EcLimite || d.n > NLimiteAlto) return R(Costra, 0.1f, "Costra de sales (EC o N muy altos)");
        if (d.ph < PhLimiteBajo) return R(Acido, 0.15f, "Suelo ácido (pH bajo)");
        if (d.ph > PhLimiteAlto) return R(Alcalino, 0.15f, "Suelo alcalino (pH alto)");
        if (d.n < NLimiteBajo) return R(FaltaN, 0.15f, "Falta nitrógeno");
        if (d.p < PLimiteBajo) return R(FaltaP, 0.15f, "Falta fósforo");
        if (d.k < KLimiteBajo) return R(FaltaK, 0.15f, "Falta potasio");

        // --- Bandas de aviso (entre ideal y límite), misma prioridad, mezcla 50 % ---
        if (d.humedad > HumIdealMax) return Aviso(Encharcado, 0.5f, "Aviso: humedad alta");
        if (d.ec > EcIdealMax || d.n > NIdealMax) return Aviso(Costra, 0.12f, "Aviso: EC o N altos");
        if (d.ph < PhIdealMin) return Aviso(Acido, 0.15f, "Aviso: pH algo ácido");
        if (d.ph > PhIdealMax) return Aviso(Alcalino, 0.15f, "Aviso: pH algo alcalino");

        return R(Sano, 0.15f, "Suelo sano");
    }

    static Resultado R(Color c, float brillo, string motivo) =>
        new Resultado { color = c, brillo = brillo, motivo = motivo };

    static Resultado Aviso(Color c, float brillo, string motivo) =>
        new Resultado { color = Color.Lerp(Sano, c, 0.5f), brillo = Mathf.Lerp(0.15f, brillo, 0.5f), motivo = motivo };

    // ---------- Clasificación de cada valor para la interfaz ----------

    /// <summary>Verde dentro del ideal, amarillo entre ideal y límite, rojo fuera del límite.</summary>
    public static NivelValor Clasificar(float v, float idealMin, float idealMax, float limiteMin, float limiteMax)
    {
        if (v >= idealMin && v <= idealMax) return NivelValor.Ideal;
        if (v >= limiteMin && v <= limiteMax) return NivelValor.Aviso;
        return NivelValor.Critico;
    }

    public static NivelValor Humedad(float v) => Clasificar(v, HumIdealMin, HumIdealMax, HumLimiteBajo, HumLimiteAlto);
    public static NivelValor N(float v) => Clasificar(v, NIdealMin, NIdealMax, NLimiteBajo, NLimiteAlto);
    public static NivelValor P(float v) => Clasificar(v, PIdealMin, PIdealMax, PLimiteBajo, PLimiteAlto);
    public static NivelValor K(float v) => Clasificar(v, KIdealMin, KIdealMax, KLimiteBajo, KLimiteAlto);
    public static NivelValor Ph(float v) => Clasificar(v, PhIdealMin, PhIdealMax, PhLimiteBajo, PhLimiteAlto);
    public static NivelValor Temp(float v) => Clasificar(v, TempIdealMin, TempIdealMax, TempLimiteBajo, TempLimiteAlto);
    public static NivelValor Ec(float v) => Clasificar(v, EcIdealMin, EcIdealMax, EcLimiteBajo, EcLimite);

    public static Color ColorNivel(NivelValor n)
    {
        switch (n)
        {
            case NivelValor.Ideal: return new Color(0.30f, 0.85f, 0.35f);
            case NivelValor.Aviso: return new Color(1.00f, 0.82f, 0.20f);
            default: return new Color(1.00f, 0.35f, 0.30f);
        }
    }
}
