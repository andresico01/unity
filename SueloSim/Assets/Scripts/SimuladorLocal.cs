using UnityEngine;

/// <summary>
/// Genera los mismos datos que el ESP32 dentro de Unity cuando no llega nada por UDP.
/// Se activa solo si pasan más de 'segundosSinDatosParaActivar' sin paquetes,
/// y se desactiva en cuanto vuelven a llegar.
/// </summary>
public class SimuladorLocal : MonoBehaviour
{
    public SoilMonitor monitor;
    public UdpReceiver receptor;

    [Tooltip("1 s real = N horas simuladas (igual que el ESP32)")]
    public float horasPorSegundo = 1f;
    [Tooltip("Cada cuánto se publica una lectura (s reales)")]
    public float intervaloEnvio = 2f;
    [Tooltip("Segundos sin datos antes de activar el simulador local")]
    public float segundosSinDatosParaActivar = 5f;

    [Header("Diferencias entre plantas")]
    [Tooltip("Semilla del ruido (0 = aleatoria)")]
    public int semilla = 0;
    [Tooltip("Variación de los valores de partida (0.05 = ±5 %)")]
    public float variacionInicial = 0f;
    public float factorEvaporacion = 1f, factorConsumo = 1f;

    public bool Activo { get; private set; }

    SoilModel modelo;

    void Awake()
    {
        modelo = new SoilModel(semilla) { factorEvaporacion = factorEvaporacion, factorConsumo = factorConsumo };
        if (variacionInicial > 0f) modelo.VariarInicio(variacionInicial);
    }
    float proximoEnvio;

    void Update()
    {
        bool hayDatosExternos = receptor != null && receptor.SegundosSinDatosPara(monitor) <= segundosSinDatosParaActivar;

        if (!hayDatosExternos && !Activo)
        {
            Activo = true;
            // Continúa desde la última lectura recibida, si la hay
            if (monitor != null && monitor.Actual != null) modelo.FijarEstado(monitor.Actual);
            proximoEnvio = 0f;
            Debug.Log("[Simulador] No llegan datos por UDP: se activa el simulador local");
        }
        else if (hayDatosExternos && Activo)
        {
            Activo = false;
            Debug.Log("[Simulador] Llegan datos por UDP: se desactiva el simulador local");
        }

        if (!Activo) return;

        modelo.Avanzar(Time.deltaTime * horasPorSegundo);

        if (Time.time >= proximoEnvio)
        {
            proximoEnvio = Time.time + intervaloEnvio;
            Publicar();
        }
    }

    void Publicar()
    {
        if (monitor != null) monitor.Publicar(modelo.Leer(), "Simulador local", OrigenDatos.SimuladorLocal);
    }

    /// <summary>Aplica un evento al simulador local y publica la lectura al momento.</summary>
    public void Aplicar(EventoSuelo ev)
    {
        modelo.Aplicar(ev);
        Publicar();
        Debug.Log($"[Simulador] Evento aplicado: {SoilModel.Nombre(ev)}");
    }

    public void Reiniciar()
    {
        modelo.Reiniciar();
        if (variacionInicial > 0f) modelo.VariarInicio(variacionInicial);
        Publicar();
    }
}
