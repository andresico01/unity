#pragma once

// Módulo de simulación del suelo.
// Representa lo que mediría un sensor 7 en 1 (humedad, N, P, K, pH,
// temperatura y conductividad eléctrica). Para usar un sensor real RS485
// más adelante, basta con sustituir este módulo por otro que rellene
// la misma estructura SoilReading.

struct SoilReading {
  float humedad;  // % de humedad volumétrica
  float n;        // Nitrógeno (mg/kg)
  float p;        // Fósforo (mg/kg)
  float k;        // Potasio (mg/kg)
  float ph;       // pH
  float temp;     // Temperatura del suelo (°C)
  float ec;       // Conductividad eléctrica (uS/cm)
};

enum class SoilEvent {
  Regar,
  Fertilizar,
  Sobrefertilizar,
  Sequia,
  Ninguno
};

// Inicializa el estado con valores dentro del rango ideal
void soilSimBegin();

// Avanza la simulación dtHours horas simuladas
void soilSimStep(float dtHours);

// Aplica un evento (riego, fertilización, etc.)
void soilSimApply(SoilEvent ev);

// Lectura actual (estado + pequeño ruido de medida)
SoilReading soilSimRead();

// Horas simuladas transcurridas desde el arranque
float soilSimHours();

// Convierte un texto ("regar", "fertilizar"...) en evento
SoilEvent soilEventFromString(const char *s);

// Nombre del evento en texto
const char *soilEventName(SoilEvent ev);
