using System;
using UnityEngine;

/// <summary>Tipo de origen de la lectura actual.</summary>
public enum OrigenDatos { SinDatos, Esp32, SimuladorLocal }

/// <summary>
/// Punto central de la escena: guarda la última lectura del suelo y de dónde vino
/// (ESP32 por UDP o simulador local). Los demás scripts leen de aquí.
/// </summary>
public class SoilMonitor : MonoBehaviour
{
    public SoilData Actual { get; private set; }
    public string Fuente { get; private set; } = "Sin datos";
    public OrigenDatos Origen { get; private set; } = OrigenDatos.SinDatos;
    public float UltimaActualizacion { get; private set; } = -1f;

    /// <summary>Se lanza cada vez que llega una lectura nueva.</summary>
    public event Action<SoilData, OrigenDatos> NuevaLectura;

    public void Publicar(SoilData datos, string fuente, OrigenDatos origen)
    {
        if (datos == null) return;
        Actual = datos;
        Fuente = fuente;
        Origen = origen;
        UltimaActualizacion = Time.realtimeSinceStartup;
        NuevaLectura?.Invoke(datos, origen);
    }
}
