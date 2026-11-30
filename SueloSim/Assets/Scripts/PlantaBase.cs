using UnityEngine;

/// <summary>
/// Base común de las plantas (procedural o del Tree Editor): guarda el modelo de salud
/// y lo hace avanzar con las lecturas del suelo. Las clases hijas solo se ocupan del aspecto.
/// </summary>
public abstract class PlantaBase : MonoBehaviour
{
    public SoilMonitor monitor;
    [Tooltip("1 s real = N horas simuladas (igual que el ESP32)")]
    public float horasPorSegundo = 1f;

    public PlantModel Modelo { get; } = new PlantModel();
    public string Estado => Modelo.Estado(monitor != null ? monitor.Actual : null);

    /// <summary>Avanza la salud de la planta; llamar una vez por cuadro.</summary>
    protected SoilData AvanzarModelo()
    {
        var d = monitor != null ? monitor.Actual : null;
        Modelo.Avanzar(Time.deltaTime * horasPorSegundo, d);
        return d;
    }
}
