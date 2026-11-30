#include "soil_sim.h"

#include <Arduino.h>
#include <math.h>
#include <string.h>

// Estado "real" del suelo (sin ruido de medida)
static SoilReading state;
static float simHours = 0.0f;

// Límites físicos para que los valores nunca se salgan de rango
static const float HUM_MIN = 0.0f,   HUM_MAX = 60.0f;
static const float NPK_MIN = 0.0f,   NPK_MAX = 1999.0f;  // rango típico de sensores 7 en 1
static const float PH_MIN = 3.0f,    PH_MAX = 9.0f;
static const float TEMP_MIN = -10.0f, TEMP_MAX = 60.0f;
static const float EC_MIN = 0.0f,    EC_MAX = 20000.0f;

// Temperatura: ciclo día/noche entre 14 y 30 °C con periodo de 24 h
static const float TEMP_MEDIA = 22.0f;
static const float TEMP_AMPLITUD = 8.0f;
static float tempFase = 0.0f;  // se ajusta para empezar en 23 °C

static float clampf(float v, float lo, float hi) {
  return v < lo ? lo : (v > hi ? hi : v);
}

// Número aleatorio uniforme en [-1, 1]
static float rnd() {
  return (float)random(-10000, 10001) / 10000.0f;
}

static void clampState() {
  state.humedad = clampf(state.humedad, HUM_MIN, HUM_MAX);
  state.n = clampf(state.n, NPK_MIN, NPK_MAX);
  state.p = clampf(state.p, NPK_MIN, NPK_MAX);
  state.k = clampf(state.k, NPK_MIN, NPK_MAX);
  state.ph = clampf(state.ph, PH_MIN, PH_MAX);
  state.temp = clampf(state.temp, TEMP_MIN, TEMP_MAX);
  state.ec = clampf(state.ec, EC_MIN, EC_MAX);
}

void soilSimBegin() {
  randomSeed(esp_random());
  simHours = 0.0f;
  state.humedad = 32.0f;
  state.n = 41.0f;
  state.p = 22.0f;
  state.k = 150.0f;
  state.ph = 6.5f;
  state.temp = 23.0f;
  state.ec = 780.0f;
  // sin(fase) = (23 - 22) / 8  ->  la curva arranca en 23 °C
  tempFase = asinf((23.0f - TEMP_MEDIA) / TEMP_AMPLITUD);
}

void soilSimStep(float dt) {
  if (dt <= 0.0f) return;
  simHours += dt;

  // Evaporación
  state.humedad -= 0.5f * dt;

  // Absorción de nutrientes por la planta
  state.n -= 0.15f * dt;
  state.p -= 0.05f * dt;
  state.k -= 0.2f * dt;

  // La EC baja un poco a medida que la planta consume sales/nutrientes
  state.ec -= 1.0f * dt;

  // pH casi estable: deriva mínima aleatoria con retorno suave a 6.5
  state.ph += 0.002f * rnd() * dt + (6.5f - state.ph) * 0.001f * dt;

  // Temperatura: ciclo día/noche + pequeña variación
  float ang = 2.0f * (float)M_PI * (simHours / 24.0f) + tempFase;
  state.temp = TEMP_MEDIA + TEMP_AMPLITUD * sinf(ang);

  clampState();
}

void soilSimApply(SoilEvent ev) {
  switch (ev) {
    case SoilEvent::Regar:
      state.humedad += 15.0f;
      state.ec *= 0.9f;  // el agua diluye las sales
      break;
    case SoilEvent::Fertilizar:
      state.n += 20.0f;
      state.p += 10.0f;
      state.k += 60.0f;
      state.ec += 300.0f;
      state.ph -= 0.1f;
      break;
    case SoilEvent::Sobrefertilizar:
      state.n += 60.0f;
      state.p += 30.0f;
      state.k += 150.0f;
      state.ec += 1200.0f;
      state.ph -= 0.3f;
      break;
    case SoilEvent::Sequia:
      state.humedad -= 20.0f;
      break;
    default:
      return;
  }
  clampState();
}

SoilReading soilSimRead() {
  // Lectura con pequeño ruido de medida (no se acumula en el estado)
  SoilReading r = state;
  r.humedad += 0.2f * rnd();
  r.n += 0.5f * rnd();
  r.p += 0.3f * rnd();
  r.k += 1.0f * rnd();
  r.ph += 0.02f * rnd();
  r.temp += 0.1f * rnd();
  r.ec += 5.0f * rnd();
  r.humedad = clampf(r.humedad, HUM_MIN, HUM_MAX);
  r.n = clampf(r.n, NPK_MIN, NPK_MAX);
  r.p = clampf(r.p, NPK_MIN, NPK_MAX);
  r.k = clampf(r.k, NPK_MIN, NPK_MAX);
  r.ph = clampf(r.ph, PH_MIN, PH_MAX);
  r.temp = clampf(r.temp, TEMP_MIN, TEMP_MAX);
  r.ec = clampf(r.ec, EC_MIN, EC_MAX);
  return r;
}

float soilSimHours() {
  return simHours;
}

SoilEvent soilEventFromString(const char *s) {
  if (!s) return SoilEvent::Ninguno;
  if (strcasecmp(s, "regar") == 0) return SoilEvent::Regar;
  if (strcasecmp(s, "fertilizar") == 0) return SoilEvent::Fertilizar;
  if (strcasecmp(s, "sobrefertilizar") == 0) return SoilEvent::Sobrefertilizar;
  if (strcasecmp(s, "sequia") == 0 || strcasecmp(s, "sequía") == 0) return SoilEvent::Sequia;
  return SoilEvent::Ninguno;
}

const char *soilEventName(SoilEvent ev) {
  switch (ev) {
    case SoilEvent::Regar: return "regar";
    case SoilEvent::Fertilizar: return "fertilizar";
    case SoilEvent::Sobrefertilizar: return "sobrefertilizar";
    case SoilEvent::Sequia: return "sequia";
    default: return "ninguno";
  }
}
