using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Prueba rápida de la lógica (sin Play): simula unas horas con el modelo local,
/// aplica eventos y comprueba que el color del suelo cambia.
/// Ejecutar con -executeMethod PruebaLogica.Ejecutar (sale con código 1 si falla).
/// </summary>
public static class PruebaLogica
{
    [MenuItem("SueloSim/Probar lógica del simulador")]
    public static void Ejecutar()
    {
        var errores = new List<string>();
        var m = new SoilModel(1234);

        void Log(string paso)
        {
            var d = m.Estado;
            var c = SoilColor.Evaluar(d);
            Debug.Log($"[Prueba] {paso,-22} t={d.t,5:0.0}h hum={d.humedad,5:0.0} N={d.n,5:0.0} P={d.p,5:0.0} K={d.k,6:0.0} pH={d.ph:0.00} T={d.temp,5:0.0} EC={d.ec,6:0} -> {c.motivo} {ColorUtility.ToHtmlStringRGB(c.color)}");
        }

        Log("inicio");
        if (SoilColor.Evaluar(m.Estado).motivo != "Suelo sano") errores.Add("El estado inicial debería ser 'Suelo sano'");

        // 6 horas simuladas en pasos de 0,1 h
        for (int i = 0; i < 60; i++) m.Avanzar(0.1f);
        Log("tras 6 h");
        if (Mathf.Abs(m.Estado.humedad - 29f) > 0.05f) errores.Add($"Humedad tras 6 h: {m.Estado.humedad} (esperado 29)");

        // Lecturas con ruido: no deben ser idénticas
        var l1 = m.Leer(); var l2 = m.Leer();
        if (l1.humedad == l2.humedad && l1.ec == l2.ec) errores.Add("Las lecturas no tienen ruido");

        m.Aplicar(EventoSuelo.Sequia); Log("sequía");
        if (SoilColor.Evaluar(m.Estado).motivo != "Seco (humedad baja)") errores.Add("Tras la sequía debería verse seco");

        m.Aplicar(EventoSuelo.Regar); m.Aplicar(EventoSuelo.Regar); m.Aplicar(EventoSuelo.Regar);
        Log("3 riegos");
        if (!SoilColor.Evaluar(m.Estado).motivo.StartsWith("Encharcado")) errores.Add("Tras 3 riegos debería verse encharcado");

        m.Reiniciar();
        m.Aplicar(EventoSuelo.Sobrefertilizar); Log("sobrefertilizar");
        if (!SoilColor.Evaluar(m.Estado).motivo.StartsWith("Costra")) errores.Add("Tras sobrefertilizar debería verse costra de sales");

        m.Reiniciar();
        m.Aplicar(EventoSuelo.Fertilizar); Log("fertilizar");

        // Temperatura: ciclo de 24 h entre 14 y 30 °C
        m.Reiniciar();
        float tMin = 99f, tMax = -99f;
        for (int i = 0; i < 240; i++) { m.Avanzar(0.1f); tMin = Mathf.Min(tMin, m.Estado.temp); tMax = Mathf.Max(tMax, m.Estado.temp); }
        Debug.Log($"[Prueba] Temperatura en 24 h: mín {tMin:0.0} °C, máx {tMax:0.0} °C");
        if (tMin < 13.9f || tMax > 30.1f || tMax - tMin < 15f) errores.Add("El ciclo de temperatura no está entre 14 y 30 °C");

        // JSON del ESP32 -> SoilData
        var json = "{\"id\":\"esp32-01\",\"t\":12.0,\"humedad\":26.1,\"n\":39.2,\"p\":21.4,\"k\":147.6,\"ph\":6.51,\"temp\":26.0,\"ec\":768}";
        var d = JsonUtility.FromJson<SoilData>(json);
        if (d == null || d.id != "esp32-01" || Mathf.Abs(d.k - 147.6f) > 0.01f) errores.Add("No se pudo leer el JSON del ESP32");
        else Debug.Log($"[Prueba] JSON leído: id={d.id} humedad={d.humedad} ec={d.ec}");

        // ---------- Planta ----------
        var pl = new PlantModel();
        var sueloSano = new SoilData { humedad = 32f, n = 41f, p = 22f, k = 150f, ph = 6.5f, temp = 23f, ec = 780f };
        for (int i = 0; i < 24; i++) pl.Avanzar(1f, sueloSano);
        Debug.Log($"[Prueba] Planta 24 h en suelo sano: {pl.Estado(sueloSano)} (marchitez {pl.Marchitez:0.00}, podredumbre {pl.Podredumbre:0.00})");
        if (!pl.Sana(sueloSano)) errores.Add("La planta debería estar sana en suelo ideal");

        var seco = sueloSano.Clonar(); seco.humedad = 8f;
        for (int i = 0; i < 6; i++) pl.Avanzar(1f, seco);
        Debug.Log($"[Prueba] Planta 6 h en suelo seco: {pl.Estado(seco)} (marchitez {pl.Marchitez:0.00})");
        if (pl.Marchitez < 0.45f || pl.Marchitez > 0.55f) errores.Add($"Marchitez tras 6 h secas: {pl.Marchitez} (esperado ~0.5)");
        for (int i = 0; i < 12; i++) pl.Avanzar(1f, seco);
        Debug.Log($"[Prueba] Planta 18 h en suelo seco: {pl.Estado(seco)} (marchitez {pl.Marchitez:0.00})");
        if (!pl.Estado(seco).StartsWith("Muy marchita")) errores.Add("Tras 18 h secas debería estar muy marchita");
        for (int i = 0; i < 8; i++) pl.Avanzar(1f, sueloSano);
        Debug.Log($"[Prueba] Planta tras regar 8 h: {pl.Estado(sueloSano)} (marchitez {pl.Marchitez:0.00})");
        if (!pl.Sana(sueloSano)) errores.Add("La planta debería recuperarse de la marchitez al regar");

        var encharcado = sueloSano.Clonar(); encharcado.humedad = 55f;
        for (int i = 0; i < 6; i++) pl.Avanzar(1f, encharcado);
        Debug.Log($"[Prueba] Planta 6 h encharcada: {pl.Estado(encharcado)} (podredumbre {pl.Podredumbre:0.00})");
        if (!pl.Estado(encharcado).StartsWith("Pudriéndose")) errores.Add("Tras 6 h encharcada debería estar pudriéndose");
        for (int i = 0; i < 12; i++) pl.Avanzar(1f, encharcado);
        Debug.Log($"[Prueba] Planta 18 h encharcada: {pl.Estado(encharcado)} (podredumbre {pl.Podredumbre:0.00})");
        if (!pl.Estado(encharcado).StartsWith("Raíces podridas")) errores.Add("Tras 18 h encharcada debería tener raíces podridas");
        float podAntes = pl.Podredumbre;
        for (int i = 0; i < 24; i++) pl.Avanzar(1f, sueloSano);
        Debug.Log($"[Prueba] Planta 24 h después de secarse: podredumbre {podAntes:0.00} -> {pl.Podredumbre:0.00} (se recupera despacio)");
        if (pl.Podredumbre >= podAntes || pl.Podredumbre < podAntes - 0.3f) errores.Add("La podredumbre debería bajar despacio");

        pl.Reiniciar();
        var sinN = sueloSano.Clonar(); sinN.n = 10f;
        Debug.Log($"[Prueba] Planta con N=10: {pl.Estado(sinN)}");
        if (!pl.Estado(sinN).Contains("nitrógeno")) errores.Add("Con N bajo debería indicar falta de nitrógeno");
        var sinNSeca = sinN.Clonar(); sinNSeca.humedad = 5f;
        for (int i = 0; i < 6; i++) pl.Avanzar(1f, sinNSeca);
        if (!pl.Estado(sinNSeca).StartsWith("Marchit")) errores.Add("El agua debe tener prioridad sobre los nutrientes");

        // Sobrefertilizar una vez desde el inicio debe quemar (amarillear) las puntas
        var mf = new SoilModel(5);
        mf.Aplicar(EventoSuelo.Sobrefertilizar);
        var sf = mf.Estado;
        float q = PlantModel.QuemaduraPuntas(sf);
        Debug.Log($"[Prueba] Sobrefertilizar: N={sf.n:0} EC={sf.ec:0} -> quemadura de puntas {q:0.00}, estado: {new PlantModel().Estado(sf)}");
        if (q < 0.8f) errores.Add($"Tras sobrefertilizar las puntas deberían quemarse (quemadura {q:0.00})");
        var mfOk = new SoilModel(5);
        if (PlantModel.QuemaduraPuntas(mfOk.Estado) > 0f) errores.Add("En suelo sano no debería haber puntas quemadas");

        if (errores.Count == 0)
        {
            Debug.Log("[Prueba] OK: la lógica del simulador y los colores funcionan");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        else
        {
            foreach (var e in errores) Debug.LogError("[Prueba] FALLO: " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
