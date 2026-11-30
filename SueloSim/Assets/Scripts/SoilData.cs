using System;

/// <summary>
/// Lectura del sensor de suelo 7 en 1. Los nombres de los campos coinciden
/// con el JSON que envía el ESP32:
/// {"id":"esp32-01","t":12.0,"humedad":26.1,"n":39.2,"p":21.4,"k":147.6,"ph":6.51,"temp":26.0,"ec":768}
/// </summary>
[Serializable]
public class SoilData
{
    public string id;
    public float t;        // horas simuladas
    public float humedad;  // %
    public float n;        // mg/kg
    public float p;        // mg/kg
    public float k;        // mg/kg
    public float ph;
    public float temp;     // °C
    public float ec;       // uS/cm

    public SoilData Clonar()
    {
        return (SoilData)MemberwiseClone();
    }
}

/// <summary>Mensaje de evento por UDP: {"evento":"regar"}.</summary>
[Serializable]
public class EventoUdp
{
    public string evento;
}
