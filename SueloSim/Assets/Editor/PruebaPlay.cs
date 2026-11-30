using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Prueba en modo Play (pensada para batchmode): abre la escena Main, pulsa Play,
/// comprueba que el simulador local publica datos, aplica "sequía" y verifica que
/// el color del suelo cambia hacia beige. Sale con código 0 (OK) o 1 (fallo).
/// Ejecutar con -executeMethod PruebaPlay.Ejecutar (sin -quit).
/// </summary>
[InitializeOnLoad]
public static class PruebaPlay
{
    const string Clave = "SueloSim.PruebaPlay";
    static double inicio;
    static int fase;
    static Color colorAntes;

    static PruebaPlay()
    {
        if (SessionState.GetBool(Clave, false))
            EditorApplication.update += Paso;
    }

    public static void Ejecutar()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        SessionState.SetBool(Clave, true);
        fase = 0;
        EditorApplication.update += Paso;
        EditorApplication.EnterPlaymode();
    }

    static void Paso()
    {
        if (!EditorApplication.isPlaying) return;

        var sim = Estacion.Obtener(0)?.simulador;
        var monitor = Estacion.Obtener(0)?.monitor;
        var col = Estacion.Obtener(0)?.colorizador;
        if (sim == null || monitor == null || col == null) { Terminar(false, "Faltan componentes en la escena"); return; }

        if (fase == 0) { inicio = EditorApplication.timeSinceStartup; fase = 1; return; }
        double t = EditorApplication.timeSinceStartup - inicio;

        if (fase == 1 && t > 7.0)
        {
            if (!sim.Activo || monitor.Actual == null) { Terminar(false, "El simulador local no publica datos"); return; }
            Debug.Log($"[PruebaPlay] Fuente: {monitor.Fuente}, humedad {monitor.Actual.humedad:0.0} %, t={monitor.Actual.t:0.0} h, estado: {col.Motivo}");
            colorAntes = col.ColorActual;
            sim.Aplicar(EventoSuelo.Sequia);
            fase = 2;
        }
        else if (fase == 2 && t > 10.0)
        {
            Color despues = col.ColorActual;
            Debug.Log($"[PruebaPlay] Tras sequía: humedad {monitor.Actual.humedad:0.0} %, estado: {col.Motivo}, color #{ColorUtility.ToHtmlStringRGB(colorAntes)} -> #{ColorUtility.ToHtmlStringRGB(despues)}");
            bool cambio = despues.r > colorAntes.r + 0.2f && col.Motivo.StartsWith("Seco");
            Terminar(cambio, cambio ? "OK: en Play el simulador funciona y el suelo cambia de color" : "El color no cambió tras la sequía");
        }
    }

    static void Terminar(bool ok, string mensaje)
    {
        EditorApplication.update -= Paso;
        SessionState.EraseBool(Clave);
        if (ok) Debug.Log("[PruebaPlay] " + mensaje); else Debug.LogError("[PruebaPlay] FALLO: " + mensaje);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
