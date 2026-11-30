using System.Linq;
using UnityEngine;

/// <summary>
/// Una maceta con su planta, su sensor y su propia simulación. Hay tres en la escena
/// (Planta 1, 2 y 3). Agrupa las referencias para que la tablet y el gestor las usen.
/// </summary>
public class Estacion : MonoBehaviour
{
    public int indice;
    public string nombre = "Planta 1";
    public SoilMonitor monitor;
    public SimuladorLocal simulador;
    public SoilColorizer colorizador;
    public PlantaBase planta;
    [Tooltip("Centro de la maceta (adonde camina la cámara)")]
    public Transform centro;
    [Tooltip("Aro de luz bajo la maceta que indica la planta seleccionada")]
    public Renderer resaltado;

    public void Resaltar(bool activo)
    {
        if (resaltado != null) resaltado.enabled = activo;
    }

    /// <summary>Estado general (para el punto de color de la pestaña de la tablet).</summary>
    public NivelValor NivelGeneral()
    {
        var d = monitor != null ? monitor.Actual : null;
        if (d == null) return NivelValor.Aviso;
        var m = planta != null ? planta.Modelo : null;
        string suelo = SoilColor.Evaluar(d).motivo;
        bool plantaSana = planta == null || planta.Estado == "Planta sana";
        if (plantaSana && suelo == "Suelo sano") return NivelValor.Ideal;
        if ((m != null && (m.Podredumbre > 0.6f || m.Marchitez > 0.7f)) || (!suelo.StartsWith("Aviso") && suelo != "Suelo sano"))
            return NivelValor.Critico;
        return NivelValor.Aviso;
    }

    /// <summary>Busca la estación con ese índice en la escena (0 = Planta 1).</summary>
    public static Estacion Obtener(int i) =>
        FindObjectsByType<Estacion>(FindObjectsSortMode.None).FirstOrDefault(e => e.indice == i);
}
