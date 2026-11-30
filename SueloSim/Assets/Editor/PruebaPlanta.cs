using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Prueba de la planta en modo Play (batchmode con gráficos): pasa por los estados
/// sano, seco y encharcado con el simulador local y guarda una captura de cada uno
/// en Capturas/. Ejecutar con -executeMethod PruebaPlanta.Ejecutar
/// </summary>
[InitializeOnLoad]
public static class PruebaPlanta
{
    const string Clave = "SueloSim.PruebaPlanta";
    static double inicio;
    static int fase;

    static PruebaPlanta()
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
        var sim = Estacion.Obtener(0)?.simulador;
        var planta = Estacion.Obtener(0)?.planta;
        var monitor = Estacion.Obtener(0)?.monitor;
        if (sim == null || planta == null || monitor == null) { Terminar(false, "Faltan componentes"); return; }

        if (fase == 0) { inicio = EditorApplication.timeSinceStartup; fase = 1; return; }
        double t = EditorApplication.timeSinceStartup - inicio;

        if (fase == 1 && t > 8)
        {
            Registrar("sano", planta, monitor);
            if (planta.Estado != "Planta sana") { Terminar(false, "Al inicio la planta debería estar sana"); return; }
            Capturar("Capturas/planta_sana.png");
            sim.Aplicar(EventoSuelo.Sobrefertilizar);
            fase = 15;
        }
        else if (fase == 15 && t > 12)
        {
            Registrar("sobrefertilizado", planta, monitor);
            var ps = planta as PlantaSalud;
            if (ps == null) { Terminar(false, "No es PlantaSalud"); return; }
            Color cb = ps.ColorBases, cc = ps.ColorCentros, cp = ps.ColorPuntas;
            Debug.Log($"[PruebaPlanta] Hoja sobrefertilizada: base #{ColorUtility.ToHtmlStringRGB(cb)}, centro #{ColorUtility.ToHtmlStringRGB(cc)}, punta #{ColorUtility.ToHtmlStringRGB(cp)}");
            bool baseVerde = cb.g > cb.r * 1.8f;                                  // verde
            bool centroAmarillento = cc.g > cc.r && cc.r > cb.r + 0.1f;           // verde, pero más amarillo que la base
            bool puntaAmarilla = cp.r > 0.7f && cp.g > 0.6f && cp.b < 0.35f;      // amarilla
            if (!baseVerde || !centroAmarillento || !puntaAmarilla)
            { Terminar(false, $"Degradado incorrecto (base verde {baseVerde}, centro amarillento {centroAmarillento}, punta amarilla {puntaAmarilla})"); return; }
            Capturar("Capturas/planta_sobrefertilizada.png");
            sim.Aplicar(EventoSuelo.Sequia); sim.Aplicar(EventoSuelo.Sequia);
            fase = 2;
        }
        else if (fase == 2 && t > 28)
        {
            Registrar("seco", planta, monitor);
            if (!planta.Estado.StartsWith("Muy marchita")) { Terminar(false, "Tras la sequía debería estar muy marchita"); return; }
            Capturar("Capturas/planta_seca.png");
            for (int i = 0; i < 5; i++) sim.Aplicar(EventoSuelo.Regar);
            fase = 3;
        }
        else if (fase == 3 && t > 48)
        {
            Registrar("encharcado", planta, monitor);
            if (!planta.Estado.StartsWith("Raíces podridas") && !planta.Estado.StartsWith("Pudriéndose"))
            { Terminar(false, "Encharcada debería pudrirse"); return; }
            int caidas = (planta as PlantaSalud) != null ? ((PlantaSalud)planta).HojasCaidas : -1;
            Debug.Log($"[PruebaPlanta] Hojas caídas al suelo: {caidas}");
            if (caidas == 0) { Terminar(false, "Con la planta podrida deberían caerse algunas hojas"); return; }
            Capturar("Capturas/planta_encharcada.png");
            Terminar(true, "OK: la planta se marchita con sequía y se pudre encharcada");
        }
    }

    static void Registrar(string paso, PlantaBase p, SoilMonitor m)
    {
        Debug.Log($"[PruebaPlanta] {paso}: humedad {m.Actual?.humedad:0.0} %, {p.Estado} (marchitez {p.Modelo.Marchitez:0.00}, podredumbre {p.Modelo.Podredumbre:0.00})");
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
        Debug.Log($"[PruebaPlanta] Captura guardada: {Path.GetFullPath(ruta)}");
    }

    static void Terminar(bool ok, string mensaje)
    {
        EditorApplication.update -= Paso;
        SessionState.EraseBool(Clave);
        if (ok) Debug.Log("[PruebaPlanta] " + mensaje); else Debug.LogError("[PruebaPlanta] FALLO: " + mensaje);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
