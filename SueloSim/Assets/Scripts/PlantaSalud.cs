using System;
using UnityEngine;

/// <summary>
/// Aspecto y animación de la planta según la salud calculada por PlantModel:
///   - sana: hojas verdes y erguidas que se mecen con el viento
///   - marchita: hojas amarillo-marrón que se caen y se enrollan; el tallo se dobla
///   - podrida: hojas y base del tallo marrón oscuro / negro; las hojas cuelgan y,
///     si la podredumbre avanza, algunas se desprenden y caen al suelo
///   - nutrientes (si el agua está bien): falta de N amarillea las hojas de abajo,
///     falta de P da tono morado, falta de K quema los bordes; el exceso de fertilizante pone
///     la hoja verde en la base, verde amarillento en el centro y amarilla en la punta.
/// Animación:
///   - viento: ráfagas suaves (seno + ruido Perlin) comunes a toda la planta y un
///     aleteo propio de cada hoja; una planta marchita o podrida se mueve menos
///   - caída de las hojas con un muelle amortiguado (rebota un poco al regar)
///   - las hojas caídas se encogen y vuelven a brotar cuando la planta se recupera
/// </summary>
public class PlantaSalud : PlantaBase
{
    public enum EstadoHoja { Unida, Cayendo, EnSuelo, Desapareciendo, Brotando }

    [Serializable]
    public class Hoja
    {
        public Transform pivote;
        public Renderer renderer;
        public float yaw;          // orientación alrededor del tallo
        public float pitchBase;    // inclinación cuando está sana (negativo = hacia arriba)
        public bool inferior;      // hojas viejas (de abajo): las primeras en amarillear por falta de N
        public bool lacia;         // cuelga más cuando se pudre y es candidata a desprenderse

        [NonSerialized] public Material material;
        [NonSerialized] public Color color;
        // Tramos de la lámina: 0 = base (junto al tallo), 1 = centro, 2 = punta
        [NonSerialized] public Material[] tramos;
        [NonSerialized] public Color[] colorTramo;
        [NonSerialized] public float caida, velCaida;      // muelle de la caída
        [NonSerialized] public float fase, frecuencia;     // aleteo propio
        [NonSerialized] public float umbralDesprender;     // podredumbre a la que se suelta
        [NonSerialized] public Vector3 escalaBase, posLamina;
        [NonSerialized] public Quaternion rotLamina;
        [NonSerialized] internal EstadoHoja estado;
        [NonSerialized] public Vector3 velocidad, giro;
        [NonSerialized] public float temporizador;
    }

    public Transform pivoteSuperior;   // parte alta del tallo (se dobla al marchitarse)
    public Renderer talloBase;
    public Renderer talloSuperior;
    public Hoja[] hojas;

    [Tooltip("Segundos aproximados de la transición de color")]
    public float transicion = 1.5f;
    [Header("Viento")]
    [Tooltip("0 = sin viento, 1 = brisa normal")]
    public float viento = 1f;
    [Tooltip("Grados de balanceo de las hojas con viento 1")]
    public float amplitudHojas = 9f;
    [Tooltip("Grados de balanceo del tallo con viento 1")]
    public float amplitudTallo = 3f;
    [Header("Muelle de las hojas")]
    public float rigidez = 14f;
    [Range(0f, 1f)] public float amortiguacion = 0.55f;

    // Colores
    static readonly Color Verde = new Color(0.20f, 0.52f, 0.16f);
    static readonly Color VerdeTallo = new Color(0.28f, 0.50f, 0.20f);
    static readonly Color Marchita = new Color(0.66f, 0.55f, 0.24f);
    static readonly Color Podrida = new Color(0.16f, 0.11f, 0.05f);
    static readonly Color Amarilla = new Color(0.80f, 0.75f, 0.22f);
    static readonly Color Morada = new Color(0.38f, 0.22f, 0.40f);
    static readonly Color Quemada = new Color(0.50f, 0.32f, 0.12f);
    static readonly Color PuntaAmarilla = new Color(0.95f, 0.85f, 0.18f);
    static readonly Color CentroAmarillento = new Color(0.50f, 0.66f, 0.16f);
    static readonly Color PuntaQuemada = new Color(0.62f, 0.42f, 0.12f);

    /// <summary>Color medio actual de cada tramo de las hojas (para las pruebas).</summary>
    public Color ColorBases { get; private set; } = Verde;
    public Color ColorCentros { get; private set; } = Verde;
    public Color ColorPuntas { get; private set; } = Verde;

    Material matTalloBase, matTalloSup;
    Color colTalloBase = VerdeTallo, colTalloSup = VerdeTallo;
    float doblez;
    float alturaSuelo;
    readonly System.Random rng = new System.Random(7);

    void Start()
    {
        alturaSuelo = transform.position.y;
        foreach (var h in hojas)
        {
            if (h.renderer == null) continue;
            h.tramos = h.renderer.materials;      // copias propias: base, centro, punta
            h.material = h.tramos[0];
            h.colorTramo = new[] { Verde, Verde, Verde };
            h.color = Verde;
            var lam = h.renderer.transform;
            h.escalaBase = lam.localScale;
            h.posLamina = lam.localPosition;
            h.rotLamina = lam.localRotation;
            h.fase = (float)rng.NextDouble() * 10f;
            h.frecuencia = 1.6f + (float)rng.NextDouble() * 1.4f;
            h.umbralDesprender = 0.6f + (float)rng.NextDouble() * 0.35f;
            h.caida = 0f;
            h.estado = EstadoHoja.Unida;
        }
        if (talloBase != null) matTalloBase = talloBase.material;
        if (talloSuperior != null) matTalloSup = talloSuperior.material;
    }

    void Update()
    {
        var d = AvanzarModelo();
        float dt = Time.deltaTime;
        float t = Time.time;

        float m = Modelo.Marchitez, r = Modelo.Podredumbre;
        float agua = Mathf.Max(m, r);           // el agua tiene prioridad
        float nutr = 1f - Mathf.Clamp01(agua * 2f);
        float fN = PlantModel.FaltaN(d), fP = PlantModel.FaltaP(d), fK = PlantModel.FaltaK(d), fS = PlantModel.ExcesoSales(d);
        // Quemadura de puntas: se combina con el estado del agua; solo la podredumbre fuerte la tapa
        float quemadura = PlantModel.QuemaduraPuntas(d) * (1f - Mathf.Clamp01((r - 0.3f) * 2f));
        float intensidad = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(quemadura * 1.2f));
        // Amarilla al pasar del ideal; se va tostando solo si se supera mucho el límite
        Color colorPunta = Color.Lerp(PuntaAmarilla, PuntaQuemada, Mathf.InverseLerp(0.5f, 1f, fS) * 0.7f);
        var suma = new Color[3]; int n = 0;
        float k = 1f - Mathf.Exp(-3f * dt / Mathf.Max(0.05f, transicion));

        // Viento común: brisa lenta + ráfagas con ruido Perlin
        float rafaga = Mathf.Sin(t * 0.8f) * 0.5f + (Mathf.PerlinNoise(t * 0.35f, 0.5f) - 0.5f) * 1.6f;
        // Una planta marchita está flácida y una podrida, pesada: se mueven menos
        float vigor = Mathf.Lerp(1f, 0.35f, agua);

        foreach (var h in hojas)
        {
            if (h.material == null) continue;

            // ---- Color: nutrientes (atenuados si hay problema de agua) y luego agua ----
            Color c = Verde;
            c = Color.Lerp(c, Amarilla, nutr * fN * (h.inferior ? 0.9f : 0.35f));
            c = Color.Lerp(c, Morada, nutr * fP * 0.55f);
            c = Color.Lerp(c, Quemada, nutr * fK * 0.45f);
            c = Color.Lerp(c, Marchita, Mathf.SmoothStep(0f, 1f, m));
            c = Color.Lerp(c, Podrida, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(r * (h.inferior ? 1.3f : 1f))));
            if (h.estado == EstadoHoja.Brotando) c = Color.Lerp(Verde, c, 0.3f); // brote nuevo: verde
            h.color = Color.Lerp(h.color, c, k);

            // Exceso de fertilizante: degradado de la base (verde) a la punta (amarilla).
            // Los demás efectos (agua, otros nutrientes) ya van en "c" y tiñen los tres tramos.
            var objetivoTramo = new[]
            {
                c,                                                          // base: se mantiene
                Color.Lerp(c, CentroAmarillento, intensidad * 0.75f),       // centro: verde amarillento
                Color.Lerp(c, colorPunta, intensidad)                       // punta: amarilla
            };
            for (int i = 0; i < 3 && i < h.tramos.Length; i++)
            {
                h.colorTramo[i] = Color.Lerp(h.colorTramo[i], objetivoTramo[i], k);
                h.tramos[i].color = h.colorTramo[i];
                h.tramos[i].SetFloat("_Glossiness", Mathf.Lerp(0.25f, 0.5f, r));
                suma[i] += h.colorTramo[i];
            }
            n++;

            switch (h.estado)
            {
                case EstadoHoja.Unida:
                case EstadoHoja.Brotando:
                    AnimarHojaUnida(h, m, r, agua, rafaga, vigor, t, dt);
                    // Se desprende si la podredumbre es fuerte (solo las hojas lacias o de abajo)
                    if (h.estado == EstadoHoja.Unida && (h.lacia || h.inferior) && r > h.umbralDesprender) Desprender(h);
                    break;
                case EstadoHoja.Cayendo:
                    AnimarCaida(h, dt);
                    break;
                case EstadoHoja.EnSuelo:
                    // Cuando la planta se ha recuperado, la hoja caída se descompone y brota otra
                    if (r < 0.15f && m < 0.3f) { h.estado = EstadoHoja.Desapareciendo; h.temporizador = 0f; }
                    break;
                case EstadoHoja.Desapareciendo:
                    h.temporizador += dt;
                    h.renderer.transform.localScale = h.escalaBase * Mathf.Max(0f, 1f - h.temporizador);
                    if (h.temporizador >= 1f) Rebrotar(h);
                    break;
            }
        }

        if (n > 0) { ColorBases = suma[0] / n; ColorCentros = suma[1] / n; ColorPuntas = suma[2] / n; }

        // Tallo: se dobla al marchitarse (y un poco al pudrirse) y se mece con el viento
        doblez = Mathf.Lerp(doblez, 18f * m + 8f * r, k);
        float mecido = viento * amplitudTallo * vigor * rafaga;
        if (pivoteSuperior != null)
            pivoteSuperior.localRotation = Quaternion.Euler(doblez + mecido, 0f, mecido * 0.6f);

        colTalloBase = Color.Lerp(colTalloBase, Color.Lerp(Color.Lerp(VerdeTallo, Marchita, m * 0.7f), Podrida, Mathf.Clamp01(r * 1.5f)), k);
        colTalloSup = Color.Lerp(colTalloSup, Color.Lerp(Color.Lerp(VerdeTallo, Marchita, m * 0.8f), Podrida, r * 0.7f), k);
        if (matTalloBase != null) { matTalloBase.color = colTalloBase; matTalloBase.SetFloat("_Glossiness", Mathf.Lerp(0.2f, 0.5f, r)); }
        if (matTalloSup != null) matTalloSup.color = colTalloSup;
    }

    void AnimarHojaUnida(Hoja h, float m, float r, float agua, float rafaga, float vigor, float t, float dt)
    {
        // Muelle amortiguado hacia la caída que toca (suave, con un pequeño rebote)
        float objetivo = 55f * m + 55f * r + (h.lacia ? 35f * r : 0f) + (h.inferior ? 10f * agua : 0f);
        float c = 2f * Mathf.Sqrt(rigidez) * amortiguacion;
        h.velCaida += (rigidez * (objetivo - h.caida) - c * h.velCaida) * dt;
        h.caida += h.velCaida * dt;

        // Viento: ráfaga común + aleteo propio de cada hoja
        float aleteo = Mathf.Sin(t * h.frecuencia + h.fase) * 0.35f + (Mathf.PerlinNoise(t * 1.3f, h.fase) - 0.5f) * 0.8f;
        float balanceo = viento * amplitudHojas * vigor * (rafaga * 0.7f + aleteo);
        float alabeo = viento * amplitudHojas * 0.6f * vigor * aleteo;

        if (h.pivote != null)
            h.pivote.localRotation = Quaternion.Euler(h.pitchBase + h.caida + balanceo, h.yaw, alabeo);

        // Al secarse la hoja se enrolla (se estrecha) y se acorta un poco
        var lam = h.renderer.transform;
        float enrollado = 1f - 0.5f * m;
        Vector3 escala = new Vector3(h.escalaBase.x * enrollado, h.escalaBase.y, h.escalaBase.z * (1f - 0.12f * m));
        if (h.estado == EstadoHoja.Brotando)
        {
            h.temporizador += dt / 3f;                    // brota en ~3 s
            escala *= Mathf.SmoothStep(0f, 1f, h.temporizador);
            if (h.temporizador >= 1f) h.estado = EstadoHoja.Unida;
        }
        lam.localScale = escala;
    }

    void Desprender(Hoja h)
    {
        var lam = h.renderer.transform;
        lam.SetParent(transform, true);   // conserva la posición en el mundo
        h.estado = EstadoHoja.Cayendo;
        h.velocidad = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.15f;
        h.giro = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 220f;
    }

    void AnimarCaida(Hoja h, float dt)
    {
        var lam = h.renderer.transform;
        // Cae despacio (la hoja frena en el aire) balanceándose de lado a lado
        h.velocidad.y = Mathf.Max(h.velocidad.y - 2.5f * dt, -0.45f);
        Vector3 vaiven = new Vector3(Mathf.Sin(Time.time * 4f + h.fase), 0f, Mathf.Cos(Time.time * 3f + h.fase)) * 0.12f;
        lam.position += (h.velocidad + vaiven) * dt;
        lam.Rotate(h.giro * dt, Space.World);

        if (lam.position.y <= alturaSuelo + 0.008f)
        {
            // Queda tumbada sobre la tierra
            lam.position = new Vector3(lam.position.x, alturaSuelo + 0.006f, lam.position.z);
            lam.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            h.estado = EstadoHoja.EnSuelo;
        }
    }

    void Rebrotar(Hoja h)
    {
        var lam = h.renderer.transform;
        lam.SetParent(h.pivote, false);
        lam.localPosition = h.posLamina;
        lam.localRotation = h.rotLamina;
        lam.localScale = Vector3.zero;
        h.caida = 0f; h.velCaida = 0f;
        h.color = Verde;
        for (int i = 0; i < h.colorTramo.Length; i++) h.colorTramo[i] = Verde;
        h.estado = EstadoHoja.Brotando;
        h.temporizador = 0f;
        h.umbralDesprender = 0.6f + (float)rng.NextDouble() * 0.35f;
    }

    /// <summary>Número de hojas que se han caído (para el panel y las pruebas).</summary>
    public int HojasCaidas
    {
        get
        {
            int n = 0;
            if (hojas == null) return 0;
            foreach (var h in hojas) if (h.estado == EstadoHoja.Cayendo || h.estado == EstadoHoja.EnSuelo) n++;
            return n;
        }
    }
}
