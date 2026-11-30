using UnityEngine;

/// <summary>
/// Gestiona qué planta está seleccionada:
///   - la tablet muestra los datos de esa planta y sus botones actúan sobre ella
///   - la cámara "camina" hasta ponerse delante de ella
///   - un aro de luz bajo la maceta marca la seleccionada
/// Se elige con las pestañas de la tablet o con las teclas 1, 2 y 3.
/// Si la tablet está en su soporte al caminar, se toma en la mano automáticamente
/// (así la llevas contigo).
/// </summary>
public class GestorPlantas : MonoBehaviour
{
    public Estacion[] estaciones;
    public PantallaTablet tablet;
    public CamaraRaton camara;
    public TabletMano mano;

    public int Seleccion { get; private set; }

    void Start()
    {
        Seleccionar(0, false);
    }

    void Update()
    {
        for (int i = 0; i < estaciones.Length && i < 9; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) Seleccionar(i);
    }

    /// <summary>Selecciona una planta y, si caminar es true, la cámara va andando hasta ella.</summary>
    public void Seleccionar(int i, bool caminar = true)
    {
        if (estaciones == null || i < 0 || i >= estaciones.Length) return;
        Seleccion = i;
        for (int k = 0; k < estaciones.Length; k++) estaciones[k].Resaltar(k == i);
        if (tablet != null) tablet.MostrarEstacion(i);
        if (camara != null)
        {
            camara.CaminarHacia(estaciones[i].centro.position, !caminar);
            if (caminar && mano != null && !mano.EnLaMano) mano.Alternar();
        }
        Debug.Log($"[Plantas] Seleccionada {estaciones[i].nombre}");
    }
}
