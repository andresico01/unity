using System;

/// <summary>Eventos que se pueden aplicar al suelo.</summary>
public enum EventoSuelo { Regar, Fertilizar, Sobrefertilizar, Sequia }

/// <summary>
/// Modelo del suelo en C# puro (sin MonoBehaviour). Sigue las mismas reglas
/// que esp32-sim/src/soil_sim.cpp para que el simulador local y el ESP32
/// se comporten igual.
/// </summary>
public class SoilModel
{
    // Límites físicos
    const float HumMin = 0f, HumMax = 60f;
    const float NpkMin = 0f, NpkMax = 1999f;
    const float PhMin = 3f, PhMax = 9f;
    const float TempMin = -10f, TempMax = 60f;
    const float EcMin = 0f, EcMax = 20000f;

    // Ciclo día/noche de la temperatura (14..30 °C en 24 h)
    const float TempMedia = 22f;
    const float TempAmplitud = 8f;

    readonly Random rng;

    /// <summary>Multiplicadores para que cada planta evolucione un poco distinto (1 = igual que el ESP32).</summary>
    public float factorEvaporacion = 1f, factorConsumo = 1f;
    readonly SoilData estado = new SoilData();
    float tempFase;

    public float Horas => estado.t;

    public SoilModel(int semilla = 0)
    {
        rng = semilla == 0 ? new Random() : new Random(semilla);
        Reiniciar();
    }

    /// <summary>Vuelve a los valores iniciales (rango ideal).</summary>
    public void Reiniciar()
    {
        estado.id = "unity-local";
        estado.t = 0f;
        estado.humedad = 32f;
        estado.n = 41f;
        estado.p = 22f;
        estado.k = 150f;
        estado.ph = 6.5f;
        estado.temp = 23f;
        estado.ec = 780f;
        tempFase = (float)Math.Asin((23f - TempMedia) / TempAmplitud);
    }

    /// <summary>Cambia un poco los valores de partida (±porcentaje) para que cada planta sea algo distinta.</summary>
    public void VariarInicio(float porcentaje)
    {
        float V(float v) => v * (1f + porcentaje * Rnd());
        estado.humedad = V(estado.humedad); estado.n = V(estado.n); estado.p = V(estado.p);
        estado.k = V(estado.k); estado.ec = V(estado.ec);
        estado.ph += 0.1f * Rnd();
        Limitar();
    }

    /// <summary>Copia una lectura (por ejemplo la última del ESP32) para continuar desde ella.</summary>
    public void FijarEstado(SoilData d)
    {
        if (d == null) return;
        estado.t = d.t;
        estado.humedad = d.humedad;
        estado.n = d.n;
        estado.p = d.p;
        estado.k = d.k;
        estado.ph = d.ph;
        estado.ec = d.ec;
        // La temperatura sigue la curva día/noche según la hora simulada
        Avanzar(0f);
        Limitar();
    }

    /// <summary>Avanza dtHoras horas simuladas.</summary>
    public void Avanzar(float dtHoras)
    {
        if (dtHoras < 0f) return;
        estado.t += dtHoras;

        estado.humedad -= 0.5f * factorEvaporacion * dtHoras;   // evaporación
        estado.n -= 0.15f * factorConsumo * dtHoras;            // absorción de la planta
        estado.p -= 0.05f * factorConsumo * dtHoras;
        estado.k -= 0.2f * factorConsumo * dtHoras;
        estado.ec -= 1.0f * dtHoras;        // consumo de sales/nutrientes

        // pH casi estable
        estado.ph += 0.002f * Rnd() * dtHoras + (6.5f - estado.ph) * 0.001f * dtHoras;

        // Temperatura día/noche
        float ang = 2f * (float)Math.PI * (estado.t / 24f) + tempFase;
        estado.temp = TempMedia + TempAmplitud * (float)Math.Sin(ang);

        Limitar();
    }

    public void Aplicar(EventoSuelo ev)
    {
        switch (ev)
        {
            case EventoSuelo.Regar:
                estado.humedad += 15f;
                estado.ec *= 0.9f;
                break;
            case EventoSuelo.Fertilizar:
                estado.n += 20f; estado.p += 10f; estado.k += 60f;
                estado.ec += 300f; estado.ph -= 0.1f;
                break;
            case EventoSuelo.Sobrefertilizar:
                estado.n += 60f; estado.p += 30f; estado.k += 150f;
                estado.ec += 1200f; estado.ph -= 0.3f;
                break;
            case EventoSuelo.Sequia:
                estado.humedad -= 20f;
                break;
        }
        Limitar();
    }

    /// <summary>Lectura actual con un pequeño ruido de medida (no se acumula).</summary>
    public SoilData Leer()
    {
        var r = estado.Clonar();
        r.humedad = Clamp(r.humedad + 0.2f * Rnd(), HumMin, HumMax);
        r.n = Clamp(r.n + 0.5f * Rnd(), NpkMin, NpkMax);
        r.p = Clamp(r.p + 0.3f * Rnd(), NpkMin, NpkMax);
        r.k = Clamp(r.k + 1.0f * Rnd(), NpkMin, NpkMax);
        r.ph = Clamp(r.ph + 0.02f * Rnd(), PhMin, PhMax);
        r.temp = Clamp(r.temp + 0.1f * Rnd(), TempMin, TempMax);
        r.ec = Clamp(r.ec + 5f * Rnd(), EcMin, EcMax);
        return r;
    }

    /// <summary>Estado sin ruido (útil para pruebas).</summary>
    public SoilData Estado => estado.Clonar();

    void Limitar()
    {
        estado.humedad = Clamp(estado.humedad, HumMin, HumMax);
        estado.n = Clamp(estado.n, NpkMin, NpkMax);
        estado.p = Clamp(estado.p, NpkMin, NpkMax);
        estado.k = Clamp(estado.k, NpkMin, NpkMax);
        estado.ph = Clamp(estado.ph, PhMin, PhMax);
        estado.temp = Clamp(estado.temp, TempMin, TempMax);
        estado.ec = Clamp(estado.ec, EcMin, EcMax);
    }

    float Rnd() => (float)(rng.NextDouble() * 2.0 - 1.0);

    static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

    public static string Nombre(EventoSuelo ev)
    {
        switch (ev)
        {
            case EventoSuelo.Regar: return "regar";
            case EventoSuelo.Fertilizar: return "fertilizar";
            case EventoSuelo.Sobrefertilizar: return "sobrefertilizar";
            default: return "sequia";
        }
    }
}
