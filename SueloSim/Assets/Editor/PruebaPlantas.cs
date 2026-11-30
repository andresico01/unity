using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Prueba de las tres plantas en modo Play (batchmode con gráficos):
///  1. Hay 3 macetas (Planta 1, 2 y 3), cada una con su simulación.
///  2. Pulsar la pestaña "Planta 2" de la tablet: la tablet muestra la Planta 2, la cámara
///     camina hasta ella y la tablet pasa a la mano.
///  3. El botón Sequía solo afecta a la planta elegida.
///  4. Guarda capturas: vista general y Planta 2 seleccionada.
/// Ejecutar con -executeMethod PruebaPlantas.Ejecutar
/// </summary>
[InitializeOnLoad]
public static class PruebaPlantas
{
    const string Clave = "SueloSim.PruebaPlantas";
    static double inicio, tFase;
    static int fase;
    static float[] humedadAntes;

    static PruebaPlantas()
    {
        if (SessionState.GetBool(Clave, false)) EditorApplication.update += Paso;
    }

    public static void Ejecutar()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        SessionState.SetBool(Clave, true);
        EditorApplication.update += Paso;
        EditorApplication.EnterPlaymode();
    }

    static void Paso()
    {
        if (!EditorApplication.isPlaying) return;
        var est = Object.FindObjectsByType<Estacion>(FindObjectsSortMode.None).OrderBy(e => e.indice).ToArray();
        var tablet = Object.FindFirstObjectByType<PantallaTablet>();
        var camara = Object.FindFirstObjectByType<CamaraRaton>();
        var mano = Object.FindFirstObjectByType<TabletMano>();
        if (tablet == null || camara == null || mano == null) { Terminar(false, "Faltan componentes"); return; }

        if (fase == 0) { inicio = EditorApplication.timeSinceStartup; fase = 1; return; }
        double t = EditorApplication.timeSinceStartup - inicio;

        if (fase == 1 && t > 8)
        {
            Debug.Log($"[PruebaPlantas] Macetas: {string.Join(", ", est.Select(e => e.nombre))}");
            if (est.Length != 3) { Terminar(false, $"Debería haber 3 plantas y hay {est.Length}"); return; }
            if (est.Any(e => e.monitor.Actual == null)) { Terminar(false, "Alguna planta no tiene datos"); return; }
            Debug.Log("[PruebaPlantas] Humedad inicial: " + string.Join(" / ", est.Select(e => e.monitor.Actual.humedad.ToString("0.0"))));
            camara.Reiniciar();          // vista general
            fase = 2; tFase = t;
        }
        else if (fase == 2 && t > tFase + 2.5)
        {
            Capturar("Capturas/tres_plantas.png");
            // Pulsar la pestaña "Planta 2" de la tablet
            var tab = tablet.Lienzo.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "Tab Planta 2");
            if (tab == null) { Terminar(false, "No se encontró la pestaña Planta 2"); return; }
            tab.onClick.Invoke();
            if (!camara.Caminando) { Terminar(false, "La cámara no empezó a caminar"); return; }
            fase = 3; tFase = t;
        }
        else if (fase == 3 && t > tFase + 3.5)
        {
            Vector3 pc = Camera.main.transform.position;
            float d1 = Vector3.Distance(pc, est[0].centro.position), d2 = Vector3.Distance(pc, est[1].centro.position);
            Debug.Log($"[PruebaPlantas] Tras elegir Planta 2: tablet muestra {tablet.EstacionActual.nombre}, cámara a {d2:0.00} m de la Planta 2 y {d1:0.00} m de la Planta 1, tablet en la mano: {mano.EnLaMano}");
            if (tablet.Seleccion != 1 || tablet.EstacionActual != est[1]) { Terminar(false, "La tablet no muestra la Planta 2"); return; }
            if (d2 > 3.2f || d2 >= d1) { Terminar(false, "La cámara no llegó a la Planta 2"); return; }
            if (!mano.EnLaMano) { Terminar(false, "La tablet debería ir en la mano al caminar"); return; }
            if (!est[1].resaltado.enabled || est[0].resaltado.enabled) { Terminar(false, "El resaltado no cambió a la Planta 2"); return; }

            humedadAntes = est.Select(e => e.monitor.Actual.humedad).ToArray();
            var sequia = tablet.Lienzo.GetComponentsInChildren<Button>().First(b => b.name.Contains("Sequía"));
            sequia.onClick.Invoke();
            fase = 4; tFase = t;
        }
        else if (fase == 4 && t > tFase + 1.5)
        {
            var ahora = est.Select(e => e.monitor.Actual.humedad).ToArray();
            Debug.Log($"[PruebaPlantas] Sequía en la Planta 2: humedad " +
                      string.Join(" / ", Enumerable.Range(0, 3).Select(i => $"{humedadAntes[i]:0.0}->{ahora[i]:0.0}")));
            if (humedadAntes[1] - ahora[1] < 15f) { Terminar(false, "La sequía no afectó a la Planta 2"); return; }
            if (Mathf.Abs(humedadAntes[0] - ahora[0]) > 3f || Mathf.Abs(humedadAntes[2] - ahora[2]) > 3f)
            { Terminar(false, "La sequía afectó a otra planta"); return; }
            Capturar("Capturas/planta2_seleccionada.png");
            Terminar(true, "OK: tres plantas, la tablet cambia de planta, la cámara camina y los eventos van a la planta elegida");
        }
    }

    static void Capturar(string ruta)
    {
        var cam = Camera.main;
        var rt = new RenderTexture(1600, 1000, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta));
        File.WriteAllBytes(ruta, tex.EncodeToPNG());
        Debug.Log($"[PruebaPlantas] Captura guardada: {Path.GetFullPath(ruta)}");
    }

    static void Terminar(bool ok, string mensaje)
    {
        EditorApplication.update -= Paso;
        SessionState.EraseBool(Clave);
        if (ok) Debug.Log("[PruebaPlantas] " + mensaje); else Debug.LogError("[PruebaPlantas] FALLO: " + mensaje);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
