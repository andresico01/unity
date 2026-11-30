// ESP32 con sensor de suelo 7 en 1 simulado.
// Envía los datos por Serial y por UDP (JSON) y recibe eventos
// desde botones, comandos Serial o mensajes UDP.

#include <Arduino.h>
#include <ArduinoJson.h>
#include <WiFi.h>
#include <WiFiUdp.h>

#include "config.h"
#include "soil_sim.h"

static WiFiUDP udpOut;
static WiFiUDP udpIn;
static bool udpListo = false;
static IPAddress destinoIp;
static bool destinoResuelto = false;

static unsigned long ultimoPaso = 0;
static unsigned long ultimoEnvio = 0;
static String lineaSerial;

// ----- Botones con antirrebote -----
struct Boton {
  uint8_t pin;
  SoilEvent evento;
  bool estadoEstable;   // HIGH = suelto
  bool ultimaLectura;
  unsigned long ultimoCambio;
};

static Boton botones[] = {
  {PIN_BTN_REGAR, SoilEvent::Regar, HIGH, HIGH, 0},
  {PIN_BTN_FERTILIZAR, SoilEvent::Fertilizar, HIGH, HIGH, 0},
  {PIN_BTN_SOBREFERTILIZAR, SoilEvent::Sobrefertilizar, HIGH, HIGH, 0},
  {PIN_BTN_SEQUIA, SoilEvent::Sequia, HIGH, HIGH, 0},
};
static const unsigned long ANTIRREBOTE_MS = 30;

static void aplicarEvento(SoilEvent ev, const char *origen) {
  if (ev == SoilEvent::Ninguno) return;
  soilSimApply(ev);
  Serial.printf("[evento] %s (origen: %s)\n", soilEventName(ev), origen);
}

static void revisarBotones() {
  unsigned long ahora = millis();
  for (auto &b : botones) {
    bool lectura = digitalRead(b.pin);
    if (lectura != b.ultimaLectura) {
      b.ultimaLectura = lectura;
      b.ultimoCambio = ahora;
    }
    if (ahora - b.ultimoCambio > ANTIRREBOTE_MS && lectura != b.estadoEstable) {
      b.estadoEstable = lectura;
      if (lectura == LOW) aplicarEvento(b.evento, "boton");
    }
  }
}

static void revisarSerial() {
  while (Serial.available()) {
    char c = (char)Serial.read();
    if (c == '\n' || c == '\r') {
      lineaSerial.trim();
      if (lineaSerial.length() > 0) {
        SoilEvent ev = soilEventFromString(lineaSerial.c_str());
        if (ev == SoilEvent::Ninguno) {
          Serial.printf("[serial] Comando desconocido: '%s'. Usa: regar, fertilizar, sobrefertilizar, sequia\n",
                        lineaSerial.c_str());
        } else {
          aplicarEvento(ev, "serial");
        }
      }
      lineaSerial = "";
    } else if (lineaSerial.length() < 64) {
      lineaSerial += c;
    }
  }
}

static void revisarWifi() {
  static bool conectadoAntes = false;
  bool conectado = WiFi.status() == WL_CONNECTED;
  if (conectado && !conectadoAntes) {
    Serial.printf("[wifi] Conectado a '%s', IP: %s\n", WIFI_SSID, WiFi.localIP().toString().c_str());
    udpListo = udpIn.begin(UDP_LISTEN_PORT);
    Serial.printf("[udp] Escuchando eventos en el puerto %d: %s\n", UDP_LISTEN_PORT, udpListo ? "ok" : "error");
    destinoResuelto = WiFi.hostByName(UDP_TARGET_HOST, destinoIp) == 1;
    Serial.printf("[udp] Destino %s -> %s:%d\n", UDP_TARGET_HOST,
                  destinoResuelto ? destinoIp.toString().c_str() : "(no resuelto)", UDP_TARGET_PORT);
  } else if (!conectado && conectadoAntes) {
    Serial.println("[wifi] Conexión perdida, reintentando...");
    udpListo = false;
    destinoResuelto = false;
  }
  conectadoAntes = conectado;
}

static void revisarUdp() {
  if (!udpListo) return;
  int tam = udpIn.parsePacket();
  if (tam <= 0) return;
  char buf[256];
  int n = udpIn.read(buf, sizeof(buf) - 1);
  if (n <= 0) return;
  buf[n] = '\0';

  JsonDocument doc;
  DeserializationError err = deserializeJson(doc, buf);
  if (err) {
    Serial.printf("[udp] JSON no válido: %s\n", err.c_str());
    return;
  }
  const char *nombre = doc["evento"];
  SoilEvent ev = soilEventFromString(nombre);
  if (ev == SoilEvent::Ninguno) {
    Serial.printf("[udp] Evento desconocido: %s\n", nombre ? nombre : "(vacío)");
    return;
  }
  aplicarEvento(ev, "udp");
}

static float redondear(float v, float factor) {
  return roundf(v * factor) / factor;
}

static void enviarDatos() {
  SoilReading r = soilSimRead();

  JsonDocument doc;
  doc["id"] = DEVICE_ID;
  doc["t"] = redondear(soilSimHours(), 10.0f);
  doc["humedad"] = redondear(r.humedad, 10.0f);
  doc["n"] = redondear(r.n, 10.0f);
  doc["p"] = redondear(r.p, 10.0f);
  doc["k"] = redondear(r.k, 10.0f);
  doc["ph"] = redondear(r.ph, 100.0f);
  doc["temp"] = redondear(r.temp, 10.0f);
  doc["ec"] = roundf(r.ec);

  char json[256];
  size_t len = serializeJson(doc, json, sizeof(json));

  Serial.println(json);

  if (WiFi.status() == WL_CONNECTED && destinoResuelto) {
    udpOut.beginPacket(destinoIp, UDP_TARGET_PORT);
    udpOut.write((const uint8_t *)json, len);
    udpOut.endPacket();
  }
}

void setup() {
  Serial.begin(115200);
  delay(200);
  Serial.println();
  Serial.println("=== Sensor de suelo 7 en 1 simulado (ESP32) ===");
  Serial.println("Comandos: regar, fertilizar, sobrefertilizar, sequia");

  for (auto &b : botones) pinMode(b.pin, INPUT_PULLUP);

  soilSimBegin();

  WiFi.mode(WIFI_STA);
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  Serial.printf("[wifi] Conectando a '%s'...\n", WIFI_SSID);

  ultimoPaso = millis();
  ultimoEnvio = millis();
}

void loop() {
  unsigned long ahora = millis();

  // Avanza la simulación según el tiempo real transcurrido
  float dtHoras = (ahora - ultimoPaso) / 1000.0f * SIM_HOURS_PER_SECOND;
  ultimoPaso = ahora;
  soilSimStep(dtHoras);

  revisarBotones();
  revisarSerial();
  revisarWifi();
  revisarUdp();

  if (ahora - ultimoEnvio >= SEND_INTERVAL_MS) {
    ultimoEnvio = ahora;
    enviarDatos();
  }

  delay(10);
}
