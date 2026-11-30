using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Prueba de la tablet 3D en modo Play (batchmode con gráficos):
///  1. La pantalla de la tablet existe y es un Canvas en el mundo.
///  2. Pulsar su botón "Sequía" baja la humedad del simulador local.
///  3. Guarda capturas de la vista inicial y de la vista acercada a la tablet (tecla T).
/// Ejecutar con -executeMethod PruebaTablet.Ejecutar
/// </summary>
[InitializeOnLoad]
public static class PruebaTablet
{
    const string Clave = "SueloSim.PruebaTablet3D";
    static double inicio;
    static int fase;
    static float humedadAntes;

    static PruebaTablet()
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
        var tablet = Object.FindFirstObjectByType<PantallaTablet>();
        var monitor = Estacion.Obtener(0)?.monitor;
        var camara = Object.FindFirstObjectByType<CamaraRaton>();
        if (tablet == null || monitor == null || camara == null) { Terminar(false, "Faltan componentes"); return; }

        if (fase == 0) { inicio = EditorApplication.timeSinceStartup; fase = 1; return; }
        double t = EditorApplication.timeSinceStartup - inicio;

        if (fase == 1 && t > 8)
        {
            if (tablet.Lienzo == null || tablet.Lienzo.renderMode != RenderMode.WorldSpace)
            { Terminar(false, "La pantalla de la tablet no es un Canvas en el mundo"); return; }
            var botones = tablet.Lienzo.GetComponentsInChildren<Button>();
            Debug.Log($"[PruebaTablet] Canvas en el mundo con {botones.Length} botones: {string.Join(", ", botones.Select(b => b.name))}");
            var sequia = botones.FirstOrDefault(b => b.name.Contains("Sequía"));
            if (sequia == null || monitor.Actual == null) { Terminar(false, "No se encontró el botón Sequía o no hay datos"); return; }
            humedadAntes = monitor.Actual.humedad;
            sequia.onClick.Invoke();
            fase = 2;
        }
        else if (fase == 2)
        {
            float despues = monitor.Actual.humedad;
            Debug.Log($"[PruebaTablet] Botón Sequía: humedad {humedadAntes:0.0} % -> {despues:0.0} %");
            if (humedadAntes - despues < 15f) { Terminar(false, "El botón Sequía no aplicó el evento"); return; }
            Capturar("Capturas/tablet_vista_general.png");
            camara.EnfocarTablet();
            fase = 3;
        }
        else if (fase == 3 && t > 12)
        {
            Capturar("Capturas/tablet_de_cerca.png");
            camara.Reiniciar();
            fase = 4;
        }
        else if (fase == 4 && t > 14)
        {
            // Tomar la tablet con la mano
            var mano = Object.FindFirstObjectByType<TabletMano>();
            if (mano == null) { Terminar(false, "No hay TabletMano"); return; }
            mano.Alternar();
            fase = 5;
        }
        else if (fase == 5 && t > 16.5)
        {
            var mano = Object.FindFirstObjectByType<TabletMano>();
            var cam = Camera.main.transform;
            float dist = Vector3.Distance(mano.cuerpo.position, cam.position);
            float mira = Vector3.Dot(mano.cuerpo.forward, cam.forward);
            Debug.Log($"[PruebaTablet] En la mano: a {dist:0.00} m de la cámara, orientación {mira:0.00} (1 = de frente)");
            if (!mano.EnLaMano || dist < 0.9f || dist > 1.5f || mira < 0.9f) { Terminar(false, "La tablet no llegó a la mano"); return; }
            Capturar("Capturas/tablet_en_la_mano.png");
            var regar = tablet.Lienzo.GetComponentsInChildren<Button>().First(b => b.name.Contains("Regar"));
            humedadAntes = monitor.Actual.humedad;
            regar.onClick.Invoke();
            Debug.Log($"[PruebaTablet] Botón Regar con la tablet en la mano: humedad {humedadAntes:0.0} % -> {monitor.Actual.humedad:0.0} %");
            if (monitor.Actual.humedad - humedadAntes < 10f) { Terminar(false, "Los botones no funcionan con la tablet en la mano"); return; }
            mano.Alternar();
            fase = 6;
        }
        else if (fase == 6 && t > 18.5)
        {
            var mano = Object.FindFirstObjectByType<TabletMano>();
            var soporte = mano.cuerpo.parent;
            Debug.Log($"[PruebaTablet] Tras soltarla: posición local {mano.cuerpo.localPosition}");
            if (mano.EnLaMano || mano.cuerpo.localPosition.y < 0.2f || Mathf.Abs(mano.cuerpo.localPosition.z) > 0.01f)
            { Terminar(false, "La tablet no volvió a su soporte"); return; }
            Terminar(true, "OK: la tablet muestra los datos, sus botones funcionan y se puede tomar y soltar");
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
        Debug.Log($"[PruebaTablet] Captura guardada: {Path.GetFullPath(ruta)}");
    }

    static void Terminar(bool ok, string mensaje)
    {
        EditorApplication.update -= Paso;
        SessionState.EraseBool(Clave);
        if (ok) Debug.Log("[PruebaTablet] " + mensaje); else Debug.LogError("[PruebaTablet] FALLO: " + mensaje);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
